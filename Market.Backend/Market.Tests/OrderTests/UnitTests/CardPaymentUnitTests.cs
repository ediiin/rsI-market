using Market.Application.Abstractions;
using Market.Application.Common.Exceptions;
using Market.Application.Modules.Sales.Orders.Commands.ChangePayment;
using Market.Application.Modules.Sales.Orders.Commands.ConfirmPayment;
using Market.Application.Modules.Sales.Orders.Commands.RefundPayment;
using Market.Application.Modules.Sales.Orders.Commands.StartPayment;
using Market.Application.Modules.Sales.Orders.Commands.Status;
using Market.Domain.Entities.Sales;
using Market.Infrastructure.Common;
using Microsoft.Extensions.Time.Testing;

namespace Market.Tests.OrderTests.UnitTests;

/// <summary>
/// Card payment: the customer gets the address of a payment page, only the webhook marks the order as paid,
/// an open page is closed when the payment is changed or the order is cancelled,
/// and the admin refunds a cancelled paid order.
/// </summary>
public class CardPaymentUnitTests
{
    private const int CustomerId = 1;
    private const int AdminId = 2;

    private readonly FakeTimeProvider _clock = new(new DateTimeOffset(2026, 12, 20, 12, 0, 0, TimeSpan.Zero));
    private readonly FakePaymentGateway _gateway = new();

    // One database per test; every context below is a new request to the same database.
    private readonly string _databaseName = Guid.NewGuid().ToString();

    private DatabaseContext NewContext()
    {
        var options = new DbContextOptionsBuilder<DatabaseContext>()
            .UseInMemoryDatabase(_databaseName)
            .Options;

        var context = new DatabaseContext(options, _clock);
        context.Database.EnsureCreated(); // currencies and the EUR rate from StaticDataSeeder

        return context;
    }

    /// <summary>Order for 100 KM with a payment of 51.13 EUR. The items are not needed here.</summary>
    private async Task<int> AddOrderAsync(OrderStatusType status = OrderStatusType.Confirmed, PaymentMethodType method = PaymentMethodType.Card)
    {
        await using var context = NewContext();
        var order = new OrderEntity
        {
            ReferenceNumber = "ORD-TEST", MarketUserId = CustomerId, OrderedAtUtc = _clock.GetUtcNow().UtcDateTime, Status = status,
            TotalAmount = 100m, DeliveryMethod = DeliveryMethodType.StorePickup,
            Payment = new PaymentEntity { Method = method, Status = PaymentStatusType.Pending, CurrencyId = 2, Amount = 51.13m, ExchangeRate = 1.95583m }
        };
        context.Orders.Add(order);
        await context.SaveChangesAsync();

        return order.Id;
    }

    private async Task<string> StartAsync(int orderId, int userId = CustomerId)
    {
        await using var context = NewContext();
        return (await new StartOrderPaymentCommandHandler(context, new FakeUser(userId, userId == AdminId), _gateway)
            .Handle(new StartOrderPaymentCommand { Id = orderId }, CancellationToken.None)).Url;
    }

    private async Task SendWebhookAsync(string payload, string signature = FakePaymentGateway.ValidSignature)
    {
        await using var context = NewContext();
        await new ConfirmOrderPaymentCommandHandler(context, _clock, _gateway)
            .Handle(new ConfirmOrderPaymentCommand { Payload = payload, Signature = signature }, CancellationToken.None);
    }

    private async Task ChangePaymentAsync(DatabaseContext context, int orderId)
    {
        await new ChangeOrderPaymentCommandHandler(context, new FakeUser(CustomerId, false), _clock, new CurrencyConverter(context, _clock), _gateway)
            .Handle(new ChangeOrderPaymentCommand { Id = orderId, PaymentMethod = PaymentMethodType.Card, CurrencyCode = "BAM" }, CancellationToken.None);
    }

    private async Task CancelAsync(int orderId)
    {
        await using var context = NewContext();
        await new ChangeOrderStatusCommandHandler(context, new FakeUser(AdminId, true), _clock, _gateway)
            .Handle(new ChangeOrderStatusCommand { Id = orderId, NewStatus = OrderStatusType.Cancelled }, CancellationToken.None);
    }

    /// <summary>The order was paid by card and then cancelled; the money is still with the shop.</summary>
    private async Task<int> AddPaidAndCancelledOrderAsync(PaymentMethodType method = PaymentMethodType.Card, PaymentStatusType paymentStatus = PaymentStatusType.Paid)
    {
        var orderId = await AddOrderAsync(OrderStatusType.Cancelled, method);

        await using var context = NewContext();
        var payment = await context.Payments.SingleAsync(x => x.OrderId == orderId);
        payment.Status = paymentStatus;
        payment.StripePaymentIntentId = method == PaymentMethodType.Card ? $"pi_{orderId}" : null;
        await context.SaveChangesAsync();

        return orderId;
    }

    private async Task RefundAsync(int orderId)
    {
        await using var context = NewContext();
        await new RefundOrderPaymentCommandHandler(context, _clock, _gateway)
            .Handle(new RefundOrderPaymentCommand { Id = orderId }, CancellationToken.None);
    }

    private async Task<OrderEntity> GetOrderAsync(int orderId)
    {
        await using var context = NewContext();
        return await context.Orders
            .Include(x => x.Payment).ThenInclude(x => x!.Currency)
            .Include(x => x.StatusHistory)
            .SingleAsync(x => x.Id == orderId);
    }

    [Fact]
    public async Task Start_UsesTheSamePageWhileItIsOpen_AndANewOneAfterItExpires()
    {
        // Arrange
        var orderId = await AddOrderAsync();

        // Act
        var first = await StartAsync(orderId);
        var second = await StartAsync(orderId);
        var firstSessionId = (await GetOrderAsync(orderId)).Payment!.StripeSessionId!;
        _gateway.Expire(firstSessionId);
        var third = await StartAsync(orderId);

        // Assert: starting does not pay anything
        Assert.Equal(FakePaymentGateway.UrlOf(firstSessionId), first);
        Assert.Equal(first, second);
        Assert.NotEqual(first, third);
        Assert.Equal(2, _gateway.PageCount);
        var order = await GetOrderAsync(orderId);
        Assert.Equal(FakePaymentGateway.UrlOf(order.Payment!.StripeSessionId!), third);
        Assert.Equal(OrderStatusType.Confirmed, order.Status);
        Assert.Equal(PaymentStatusType.Pending, order.Payment.Status);
    }

    [Theory]
    [InlineData(OrderStatusType.Draft, PaymentMethodType.Card, "order.payment.notConfirmed")]
    [InlineData(OrderStatusType.Cancelled, PaymentMethodType.Card, "order.payment.notConfirmed")]
    [InlineData(OrderStatusType.Confirmed, PaymentMethodType.CashOnDelivery, "order.payment.notCard")]
    public async Task Start_WrongStatusOrMethod_ThrowsBusinessRule(OrderStatusType status, PaymentMethodType method, string code)
    {
        // Arrange
        var orderId = await AddOrderAsync(status, method);

        // Act
        var ex = await Assert.ThrowsAsync<MarketBusinessRuleException>(() => StartAsync(orderId));

        // Assert
        Assert.Equal(code, ex.Code);
        Assert.Equal(0, _gateway.PageCount);
    }

    [Theory]
    [InlineData(3)] // another customer
    [InlineData(AdminId)]
    public async Task Start_OrderOfAnotherCustomer_IsNotFound(int userId)
    {
        // Arrange
        var orderId = await AddOrderAsync();

        // Act & Assert
        await Assert.ThrowsAsync<MarketNotFoundException>(() => StartAsync(orderId, userId));
    }

    [Fact]
    public async Task Webhook_MarksTheOrderAsPaid_OnlyOnce()
    {
        // Arrange
        var orderId = await AddOrderAsync();
        await StartAsync(orderId);
        var sessionId = (await GetOrderAsync(orderId)).Payment!.StripeSessionId!;
        _gateway.Pay(sessionId);
        var paidAt = _clock.GetUtcNow().UtcDateTime;

        // Act: the same message comes again one hour later
        await SendWebhookAsync(sessionId);
        _clock.Advance(TimeSpan.FromHours(1));
        await SendWebhookAsync(sessionId);

        // Assert
        var order = await GetOrderAsync(orderId);
        Assert.Equal(OrderStatusType.Paid, order.Status);
        Assert.Equal(paidAt, order.PaidAtUtc);
        Assert.Equal(PaymentStatusType.Paid, order.Payment!.Status);
        Assert.Equal("pi_" + sessionId, order.Payment.StripePaymentIntentId);
        var history = Assert.Single(order.StatusHistory);
        Assert.Equal(OrderStatusType.Paid, history.Status);
        Assert.Null(history.ChangedByUserId);
    }

    [Fact]
    public async Task Webhook_InvalidMessages_ChangeNothing()
    {
        // Arrange
        var orderId = await AddOrderAsync();
        await StartAsync(orderId);
        var sessionId = (await GetOrderAsync(orderId)).Payment!.StripeSessionId!;

        // Act & Assert
        await Assert.ThrowsAsync<MarketUnauthorizedException>(() => SendWebhookAsync(sessionId, "wrong"));
        await Assert.ThrowsAsync<MarketNotFoundException>(() => SendWebhookAsync("cs_test_unknown"));
        await SendWebhookAsync("another message");

        _gateway.SetAmount(sessionId, 51.12m);
        var ex = await Assert.ThrowsAsync<MarketBusinessRuleException>(() => SendWebhookAsync(sessionId));
        Assert.Equal("order.payment.mismatch", ex.Code);

        var order = await GetOrderAsync(orderId);
        Assert.Equal(OrderStatusType.Confirmed, order.Status);
        Assert.Equal(PaymentStatusType.Pending, order.Payment!.Status);
    }

    [Fact]
    public async Task ChangePaymentOrCancel_ClosesTheOpenPage()
    {
        // Arrange
        var changedId = await AddOrderAsync();
        var cancelledId = await AddOrderAsync();
        await StartAsync(changedId);
        await StartAsync(cancelledId);

        // Act
        await using (var context = NewContext())
            await ChangePaymentAsync(context, changedId);
        await CancelAsync(cancelledId);

        // Assert
        var changed = (await GetOrderAsync(changedId)).Payment!;
        var cancelled = (await GetOrderAsync(cancelledId)).Payment!;
        Assert.Null((await _gateway.GetPageAsync(changed.StripeSessionId!)).Url);
        Assert.Null((await _gateway.GetPageAsync(cancelled.StripeSessionId!)).Url);
        Assert.Equal(100m, changed.Amount);
        Assert.Equal("BAM", changed.Currency.Code);
        Assert.Equal(PaymentStatusType.Cancelled, cancelled.Status);
    }

    [Fact]
    public async Task PaidButWebhookNotArrivedYet_NothingCanBeChanged_UntilItArrives()
    {
        // Arrange
        var orderId = await AddOrderAsync();
        await StartAsync(orderId);
        var sessionId = (await GetOrderAsync(orderId)).Payment!.StripeSessionId!;
        _gateway.Pay(sessionId);

        // Act
        var start = await Assert.ThrowsAsync<MarketBusinessRuleException>(() => StartAsync(orderId));
        var cancel = await Assert.ThrowsAsync<MarketBusinessRuleException>(() => CancelAsync(orderId));
        await using var context = NewContext();
        var change = await Assert.ThrowsAsync<MarketBusinessRuleException>(() => ChangePaymentAsync(context, orderId));
        await SendWebhookAsync(sessionId);

        // Assert
        Assert.All([start, cancel, change], x => Assert.Equal("order.payment.processing", x.Code));
        Assert.Equal(OrderStatusType.Paid, (await GetOrderAsync(orderId)).Status);
    }

    [Fact]
    public async Task ChangePayment_WhenAPageWasOpenedInTheMeantime_ThrowsConcurrencyException()
    {
        // Arrange: this request has read the payment before the page was opened, so it does not know about it
        var orderId = await AddOrderAsync();
        await using var context = NewContext();
        await context.Orders.Include(x => x.Payment).SingleAsync();

        // Act
        await StartAsync(orderId);

        // Assert: the page for 51.13 EUR stays valid
        await Assert.ThrowsAsync<DbUpdateConcurrencyException>(() => ChangePaymentAsync(context, orderId));
        Assert.Equal(51.13m, (await GetOrderAsync(orderId)).Payment!.Amount);
    }

    [Fact]
    public async Task Refund_CancelledPaidOrder_SendsTheWholeAmountBack()
    {
        // Arrange
        var orderId = await AddPaidAndCancelledOrderAsync();

        // Act
        await RefundAsync(orderId);

        // Assert
        var order = await GetOrderAsync(orderId);
        Assert.Equal(PaymentStatusType.Refunded, order.Payment!.Status);
        Assert.Equal(_clock.GetUtcNow().UtcDateTime, order.Payment.RefundedAtUtc);
        Assert.StartsWith("re_", order.Payment.StripeRefundId);
        Assert.Equal(51.13m, _gateway.LastRefundAmount);
        Assert.Equal(1, _gateway.RefundCount);
        Assert.Equal(OrderStatusType.Cancelled, order.Status);
    }

    [Theory]
    [InlineData(OrderStatusType.Confirmed, PaymentMethodType.Card, PaymentStatusType.Pending, "order.refund.notCancelled")]
    [InlineData(OrderStatusType.Cancelled, PaymentMethodType.Card, PaymentStatusType.Cancelled, "order.refund.notPaidByCard")]
    [InlineData(OrderStatusType.Cancelled, PaymentMethodType.CashOnDelivery, PaymentStatusType.Cancelled, "order.refund.notPaidByCard")]
    public async Task Refund_OrderThatIsNotACancelledCardPayment_ThrowsBusinessRule(
        OrderStatusType status, PaymentMethodType method, PaymentStatusType paymentStatus, string code)
    {
        // Arrange
        var orderId = status == OrderStatusType.Cancelled
            ? await AddPaidAndCancelledOrderAsync(method, paymentStatus)
            : await AddOrderAsync(status, method);

        // Act
        var ex = await Assert.ThrowsAsync<MarketBusinessRuleException>(() => RefundAsync(orderId));

        // Assert
        Assert.Equal(code, ex.Code);
        Assert.Equal(0, _gateway.RefundCount);
    }

    [Fact]
    public async Task Refund_Twice_SendsTheMoneyBackOnlyOnce()
    {
        // Arrange
        var orderId = await AddPaidAndCancelledOrderAsync();
        await RefundAsync(orderId);

        // Act
        var ex = await Assert.ThrowsAsync<MarketBusinessRuleException>(() => RefundAsync(orderId));

        // Assert
        Assert.Equal("order.refund.alreadyRefunded", ex.Code);
        Assert.Equal(1, _gateway.RefundCount);
    }

    [Fact]
    public async Task Refund_StripeRefuses_PaymentStaysPaid()
    {
        // Arrange
        var orderId = await AddPaidAndCancelledOrderAsync();
        _gateway.RefuseRefunds = true;

        // Act
        var ex = await Assert.ThrowsAsync<MarketBusinessRuleException>(() => RefundAsync(orderId));

        // Assert
        Assert.Equal("payment.refund.failed", ex.Code);
        var payment = (await GetOrderAsync(orderId)).Payment!;
        Assert.Equal(PaymentStatusType.Paid, payment.Status);
        Assert.Null(payment.RefundedAtUtc);
    }

    [Fact]
    public async Task Refund_ThenTheWebhookComesAgain_ChangesNothing()
    {
        // Arrange
        var orderId = await AddOrderAsync();
        await StartAsync(orderId);
        var sessionId = (await GetOrderAsync(orderId)).Payment!.StripeSessionId!;
        _gateway.Pay(sessionId);
        await SendWebhookAsync(sessionId);
        await CancelAsync(orderId);
        await RefundAsync(orderId);

        // Act: no exception, so Stripe gets 200 and stops sending the message
        await SendWebhookAsync(sessionId);

        // Assert
        var order = await GetOrderAsync(orderId);
        Assert.Equal(OrderStatusType.Cancelled, order.Status);
        Assert.Equal(PaymentStatusType.Refunded, order.Payment!.Status);
        Assert.Equal([OrderStatusType.Paid, OrderStatusType.Cancelled], order.StatusHistory.OrderBy(x => x.Id).Select(x => x.Status));
    }

    [Fact]
    public async Task Refund_TwoClicksAtTheSameTime_SecondIsNotSaved_AndStripeRefundsOnce()
    {
        // Arrange: both requests have read the payment as Paid
        var orderId = await AddPaidAndCancelledOrderAsync();
        await using var first = NewContext();
        await using var second = NewContext();
        await first.Orders.Include(x => x.Payment).SingleAsync();
        await second.Orders.Include(x => x.Payment).SingleAsync();

        // Act
        await new RefundOrderPaymentCommandHandler(first, _clock, _gateway)
            .Handle(new RefundOrderPaymentCommand { Id = orderId }, CancellationToken.None);

        // Assert
        await Assert.ThrowsAsync<DbUpdateConcurrencyException>(() => new RefundOrderPaymentCommandHandler(second, _clock, _gateway)
            .Handle(new RefundOrderPaymentCommand { Id = orderId }, CancellationToken.None));
        Assert.Equal(1, _gateway.RefundCount);
    }

    [Fact]
    public async Task Refund_UnknownOrder_IsNotFound()
    {
        // Act & Assert
        await Assert.ThrowsAsync<MarketNotFoundException>(() => RefundAsync(999));
    }

    private sealed class FakeUser(int userId, bool isAdmin) : IAppCurrentUser
    {
        public int? UserId => userId;
        public string? Email => null;
        public bool IsAuthenticated => true;
        public bool IsAdmin => isAdmin;
        public bool IsManager => false;
        public bool IsEmployee => false;
    }
}
