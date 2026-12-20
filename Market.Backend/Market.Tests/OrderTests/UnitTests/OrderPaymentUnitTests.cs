using Market.Application.Abstractions;
using Market.Application.Common.Exceptions;
using Market.Application.Modules.B2B.B2BQuotes.Commands.Accept;
using Market.Application.Modules.Sales.Orders.Commands.ChangePayment;
using Market.Application.Modules.Sales.Orders.Commands.ConfirmPayment;
using Market.Application.Modules.Sales.Orders.Commands.Create;
using Market.Application.Modules.Sales.Orders.Commands.StartPayment;
using Market.Application.Modules.Sales.Orders.Commands.Status;
using Market.Application.Modules.Sales.Orders.Commands.Update;
using Market.Domain.Entities.Catalog;
using Market.Domain.Entities.Finance;
using Market.Domain.Entities.Identity;
using Market.Domain.Entities.Sales;
using Market.Infrastructure.Common;
using Microsoft.Extensions.Time.Testing;

namespace Market.Tests.OrderTests.UnitTests;

/// <summary>
/// Payment of an order: the amount is converted and saved with its rate, the customer can change it until it is paid,
/// a card is paid before the delivery and cash when the order is completed.
/// </summary>
public class OrderPaymentUnitTests
{
    private const int CustomerId = 1;
    private const int AdminId = 2;
    private const int EurCurrencyId = 2; // see StaticDataSeeder

    private readonly FakeTimeProvider _clock = new(new DateTimeOffset(2026, 12, 19, 12, 0, 0, TimeSpan.Zero));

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

    /// <summary>The customer orders 1 new product for 100 KM (110 KM with a courier).</summary>
    private async Task<int> CreateAsync(PaymentMethodType method, string currencyCode = "BAM", bool courier = false)
    {
        await using var context = NewContext();
        var sku = Guid.NewGuid().ToString("N");
        var product = new ProductEntity
        {
            Name = sku, Sku = sku, Price = 100m, StockQuantity = 10, IsEnabled = true,
            Category = new ProductCategoryEntity { Name = sku, IsEnabled = true }
        };
        var address = new UserAddressEntity
        {
            MarketUserId = CustomerId, Label = "Kuća", RecipientName = "Test Kupac", Street = "Titova 1", City = "Mostar", PostalCode = "88000", Country = "BiH"
        };
        context.AddRange(product, address);
        await context.SaveChangesAsync();

        return await new CreateOrderCommandHandler(context, new FakeUser(CustomerId, false), _clock, new CurrencyConverter(context, _clock)).Handle(new CreateOrderCommand
        {
            DeliveryMethod = courier ? DeliveryMethodType.Courier : DeliveryMethodType.StorePickup,
            AddressId = courier ? address.Id : null,
            PaymentMethod = method,
            CurrencyCode = currencyCode,
            Items = [new CreateOrderCommandItem { ProductId = product.Id, Quantity = 1m }]
        }, CancellationToken.None);
    }

    private async Task ChangePaymentAsync(DatabaseContext context, int orderId, PaymentMethodType method, string currencyCode, int userId = CustomerId)
    {
        await new ChangeOrderPaymentCommandHandler(context, new FakeUser(userId, userId == AdminId), _clock, new CurrencyConverter(context, _clock), _gateway)
            .Handle(new ChangeOrderPaymentCommand { Id = orderId, PaymentMethod = method, CurrencyCode = currencyCode }, CancellationToken.None);
    }

    private async Task ChangePaymentAsync(int orderId, PaymentMethodType method, string currencyCode, int userId = CustomerId)
    {
        await using var context = NewContext();
        await ChangePaymentAsync(context, orderId, method, currencyCode, userId);
    }

    private async Task ChangeStatusAsync(int orderId, params OrderStatusType[] statuses)
    {
        foreach (var status in statuses)
        {
            await using var context = NewContext();
            await new ChangeOrderStatusCommandHandler(context, new FakeUser(AdminId, true), _clock, _gateway)
                .Handle(new ChangeOrderStatusCommand { Id = orderId, NewStatus = status }, CancellationToken.None);
        }
    }

    /// <summary>The customer opens the payment page, pays, and Stripe sends the webhook.</summary>
    private async Task PayByCardAsync(int orderId)
    {
        await using var context = NewContext();
        await new StartOrderPaymentCommandHandler(context, new FakeUser(CustomerId, false), _gateway)
            .Handle(new StartOrderPaymentCommand { Id = orderId }, CancellationToken.None);

        var sessionId = (await context.Payments.SingleAsync(x => x.OrderId == orderId)).StripeSessionId!;
        _gateway.Pay(sessionId);

        await new ConfirmOrderPaymentCommandHandler(context, _clock, _gateway)
            .Handle(new ConfirmOrderPaymentCommand { Payload = sessionId, Signature = FakePaymentGateway.ValidSignature }, CancellationToken.None);
    }

    private async Task<OrderEntity> GetOrderAsync(int orderId)
    {
        await using var context = NewContext();
        return await context.Orders.Include(x => x.Payment).ThenInclude(x => x!.Currency).SingleAsync(x => x.Id == orderId);
    }

    /// <summary>Makes the order look like one from the time before payments.</summary>
    private async Task RemovePaymentAsync(int orderId)
    {
        await using var context = NewContext();
        context.Payments.Remove(await context.Payments.SingleAsync(x => x.OrderId == orderId));
        await context.SaveChangesAsync();
    }

    /// <summary>New EUR rate that is valid from now.</summary>
    private async Task AddEurRateAsync(decimal rate)
    {
        _clock.Advance(TimeSpan.FromDays(1));
        await using var context = NewContext();
        context.ExchangeRates.Add(new ExchangeRateEntity { CurrencyId = EurCurrencyId, RateToBase = rate, ValidFromUtc = _clock.GetUtcNow().UtcDateTime, Source = "Test" });
        await context.SaveChangesAsync();
    }

    [Theory]
    [InlineData(PaymentMethodType.Card, "EUR", 51.13, 1.95583)] // 100 / 1.95583 = 51.129...
    [InlineData(PaymentMethodType.Card, "BAM", 100, 1)]
    [InlineData(PaymentMethodType.CashOnDelivery, "BAM", 100, 1)]
    public async Task Create_SavesThePaymentWithTheRate_AndTheOrderStaysInKm(PaymentMethodType method, string currency, double amount, double rate)
    {
        // Act
        var order = await GetOrderAsync(await CreateAsync(method, currency));

        // Assert
        Assert.Equal(100m, order.TotalAmount);
        Assert.Equal(method, order.Payment!.Method);
        Assert.Equal(PaymentStatusType.Pending, order.Payment.Status);
        Assert.Equal(currency, order.Payment.Currency.Code);
        Assert.Equal((decimal)amount, order.Payment.Amount);
        Assert.Equal((decimal)rate, order.Payment.ExchangeRate);
        Assert.Null(order.PaidAtUtc);
    }

    [Fact]
    public async Task UpdateOrder_RecalculatesThePayment_WithTheRateValidNow()
    {
        // Arrange
        var orderId = await CreateAsync(PaymentMethodType.Card, "EUR");
        await AddEurRateAsync(2m);

        // Act: 2 pieces instead of 1
        await using (var context = NewContext())
        {
            var productId = (await context.Products.SingleAsync()).Id;
            await new UpdateOrderCommandHandler(context, new FakeUser(CustomerId, false), _clock, new CurrencyConverter(context, _clock)).Handle(new UpdateOrderCommand
            {
                Id = orderId, Items = [new UpdateOrderCommandItem { ProductId = productId, Quantity = 2m }]
            }, CancellationToken.None);
        }

        // Assert
        var order = await GetOrderAsync(orderId);
        Assert.Equal(200m, order.TotalAmount);
        Assert.Equal(100m, order.Payment!.Amount);
        Assert.Equal(2m, order.Payment.ExchangeRate);
    }

    [Fact]
    public async Task ChangePayment_ConfirmedOrder_ChangesMethodAndCurrencyOfTheSamePayment()
    {
        // Arrange
        var orderId = await CreateAsync(PaymentMethodType.CashOnDelivery);
        await ChangeStatusAsync(orderId, OrderStatusType.Confirmed);

        // Act
        await ChangePaymentAsync(orderId, PaymentMethodType.Card, "EUR");

        // Assert
        await using var context = NewContext();
        var payment = await context.Payments.Include(x => x.Currency).SingleAsync();
        Assert.Equal(PaymentMethodType.Card, payment.Method);
        Assert.Equal("EUR", payment.Currency.Code);
        Assert.Equal(51.13m, payment.Amount);
        Assert.Equal(1.95583m, payment.ExchangeRate);
    }

    [Fact]
    public async Task ChangePayment_OfAnotherCustomer_IsNotFound_AlsoForTheAdmin()
    {
        // Arrange
        var orderId = await CreateAsync(PaymentMethodType.CashOnDelivery);

        // Act & Assert
        await Assert.ThrowsAsync<MarketNotFoundException>(() => ChangePaymentAsync(orderId, PaymentMethodType.Card, "EUR", userId: 3));
        await Assert.ThrowsAsync<MarketNotFoundException>(() => ChangePaymentAsync(orderId, PaymentMethodType.Card, "EUR", userId: AdminId));
        Assert.Equal(PaymentMethodType.CashOnDelivery, (await GetOrderAsync(orderId)).Payment!.Method);
    }

    [Theory]
    [InlineData(PaymentMethodType.Card, OrderStatusType.Paid)]
    [InlineData(PaymentMethodType.CashOnDelivery, OrderStatusType.Shipped)]
    [InlineData(PaymentMethodType.Card, OrderStatusType.Cancelled)]
    public async Task ChangePayment_TooLate_ThrowsBusinessRule_AndTheRateStays(PaymentMethodType method, OrderStatusType status)
    {
        // Arrange
        var orderId = await CreateAsync(method, courier: true);
        await ChangeStatusAsync(orderId, OrderStatusType.Confirmed);
        if (status == OrderStatusType.Paid)
            await PayByCardAsync(orderId);
        else
            await ChangeStatusAsync(orderId, status);
        await AddEurRateAsync(2m);

        // Act
        var ex = await Assert.ThrowsAsync<MarketBusinessRuleException>(() => ChangePaymentAsync(orderId, PaymentMethodType.Card, "EUR"));

        // Assert
        Assert.Equal("order.payment.notAllowed", ex.Code);
        var payment = (await GetOrderAsync(orderId)).Payment!;
        Assert.Equal("BAM", payment.Currency.Code);
        Assert.Equal(110m, payment.Amount);
    }

    [Fact]
    public async Task ChangePayment_WhenPaidInTheMeantime_ThrowsConcurrencyException()
    {
        // Arrange: the customer's request has already read the payment as Pending
        var orderId = await CreateAsync(PaymentMethodType.Card);
        await ChangeStatusAsync(orderId, OrderStatusType.Confirmed);
        await using var customerContext = NewContext();
        await customerContext.Orders.Include(x => x.Payment).SingleAsync(x => x.Id == orderId);

        // Act: the card payment is confirmed first
        await PayByCardAsync(orderId);

        // Assert
        await Assert.ThrowsAsync<DbUpdateConcurrencyException>(() => ChangePaymentAsync(customerContext, orderId, PaymentMethodType.Card, "EUR"));
        Assert.Equal("BAM", (await GetOrderAsync(orderId)).Payment!.Currency.Code);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task ShipCashOrder_WhileTheCustomerChoosesACard_OnlyTheFirstOneSucceeds(bool shippedFirst)
    {
        // Arrange: the second request has already read the order and its payment
        var orderId = await CreateAsync(PaymentMethodType.CashOnDelivery, courier: true);
        await ChangeStatusAsync(orderId, OrderStatusType.Confirmed);
        await using var second = NewContext();
        await second.Orders.Include(x => x.Payment).SingleAsync(x => x.Id == orderId);
        _clock.Advance(TimeSpan.FromMinutes(1));

        // Act
        if (shippedFirst)
        {
            await ChangeStatusAsync(orderId, OrderStatusType.Shipped);
            await Assert.ThrowsAsync<DbUpdateConcurrencyException>(() => ChangePaymentAsync(second, orderId, PaymentMethodType.Card, "BAM"));
        }
        else
        {
            await ChangePaymentAsync(orderId, PaymentMethodType.Card, "BAM");
            await Assert.ThrowsAsync<DbUpdateConcurrencyException>(() => new ChangeOrderStatusCommandHandler(second, new FakeUser(AdminId, true), _clock, _gateway)
                .Handle(new ChangeOrderStatusCommand { Id = orderId, NewStatus = OrderStatusType.Shipped }, CancellationToken.None));
        }

        // Assert: the first choice stays. The order status is not checked, because the InMemory database has no transactions
        // (SQL Server undoes the whole second save).
        Assert.Equal(shippedFirst ? PaymentMethodType.CashOnDelivery : PaymentMethodType.Card, (await GetOrderAsync(orderId)).Payment!.Method);
    }

    [Fact]
    public async Task Card_MustBePaidBeforeShippedOrCompleted()
    {
        // Arrange
        var orderId = await CreateAsync(PaymentMethodType.Card, courier: true);
        await ChangeStatusAsync(orderId, OrderStatusType.Confirmed);

        // Act
        var shipped = await Assert.ThrowsAsync<MarketBusinessRuleException>(() => ChangeStatusAsync(orderId, OrderStatusType.Shipped));
        var completed = await Assert.ThrowsAsync<MarketBusinessRuleException>(() => ChangeStatusAsync(orderId, OrderStatusType.Completed));
        var byHand = await Assert.ThrowsAsync<MarketBusinessRuleException>(() => ChangeStatusAsync(orderId, OrderStatusType.Paid));
        await PayByCardAsync(orderId);
        var paid = await GetOrderAsync(orderId);
        _clock.Advance(TimeSpan.FromDays(2));
        await ChangeStatusAsync(orderId, OrderStatusType.Shipped, OrderStatusType.Completed);

        // Assert: the payment time is from the status Paid, not from the end of the order
        Assert.Equal("order.status.notPaid", shipped.Code);
        Assert.Equal("order.status.notPaid", completed.Code);
        Assert.Equal("order.status.cardPayment", byHand.Code);
        Assert.Equal(PaymentStatusType.Paid, paid.Payment!.Status);
        Assert.NotNull(paid.PaidAtUtc);
        Assert.Equal(paid.PaidAtUtc, (await GetOrderAsync(orderId)).PaidAtUtc);
    }

    [Theory]
    [InlineData(true)]  // Confirmed -> Shipped -> Completed
    [InlineData(false)] // Confirmed -> Completed
    public async Task Cash_IsPaidWhenTheOrderIsCompleted(bool courier)
    {
        // Arrange
        var orderId = await CreateAsync(PaymentMethodType.CashOnDelivery, courier: courier);
        await ChangeStatusAsync(orderId, OrderStatusType.Confirmed);

        // Act
        var markedAsPaid = await Assert.ThrowsAsync<MarketBusinessRuleException>(() => ChangeStatusAsync(orderId, OrderStatusType.Paid));
        if (courier)
        {
            var notShipped = await Assert.ThrowsAsync<MarketBusinessRuleException>(() => ChangeStatusAsync(orderId, OrderStatusType.Completed));
            Assert.Equal("order.status.notShipped", notShipped.Code);
            await ChangeStatusAsync(orderId, OrderStatusType.Shipped);
        }
        var before = await GetOrderAsync(orderId);
        await ChangeStatusAsync(orderId, OrderStatusType.Completed);
        var after = await GetOrderAsync(orderId);

        // Assert
        Assert.Equal("order.status.cashOnDelivery", markedAsPaid.Code);
        Assert.Equal(PaymentStatusType.Pending, before.Payment!.Status);
        Assert.Null(before.PaidAtUtc);
        Assert.Equal(PaymentStatusType.Paid, after.Payment!.Status);
        Assert.Equal(_clock.GetUtcNow().UtcDateTime, after.PaidAtUtc);
    }

    [Theory]
    [InlineData(false, PaymentStatusType.Cancelled)]
    [InlineData(true, PaymentStatusType.Paid)] // waits for a refund
    public async Task CancelOrder_CancelsOnlyAnUnpaidPayment(bool paid, PaymentStatusType expected)
    {
        // Arrange
        var orderId = await CreateAsync(PaymentMethodType.Card);
        await ChangeStatusAsync(orderId, OrderStatusType.Confirmed);
        if (paid)
            await PayByCardAsync(orderId);

        // Act
        await ChangeStatusAsync(orderId, OrderStatusType.Cancelled);

        // Assert
        Assert.Equal(expected, (await GetOrderAsync(orderId)).Payment!.Status);
    }

    [Fact]
    public async Task OldDraftWithoutPayment_CannotBeConfirmed_UntilTheCustomerChoosesIt()
    {
        // Arrange
        var orderId = await CreateAsync(PaymentMethodType.Card);
        await RemovePaymentAsync(orderId);

        // Act
        var ex = await Assert.ThrowsAsync<MarketBusinessRuleException>(() => ChangeStatusAsync(orderId, OrderStatusType.Confirmed));
        await ChangePaymentAsync(orderId, PaymentMethodType.CashOnDelivery, "BAM");
        await ChangeStatusAsync(orderId, OrderStatusType.Confirmed);

        // Assert
        Assert.Equal("order.payment.required", ex.Code);
        var order = await GetOrderAsync(orderId);
        Assert.Equal(OrderStatusType.Confirmed, order.Status);
        Assert.Equal(100m, order.Payment!.Amount);
    }

    [Fact]
    public async Task OldConfirmedOrderWithoutPayment_CanStillBeFinished()
    {
        // Arrange
        var orderId = await CreateAsync(PaymentMethodType.Card);
        await ChangeStatusAsync(orderId, OrderStatusType.Confirmed);
        await RemovePaymentAsync(orderId);

        // Act
        await ChangeStatusAsync(orderId, OrderStatusType.Paid, OrderStatusType.Completed);

        // Assert
        var order = await GetOrderAsync(orderId);
        Assert.Null(order.Payment);
        Assert.NotNull(order.PaidAtUtc);
        Assert.Equal(OrderStatusType.Completed, order.Status);
    }

    [Theory]
    [InlineData(1, "BAM", true)]
    [InlineData(2, "BAM", true)]
    [InlineData(2, "EUR", true)]
    [InlineData(1, "EUR", false)]  // cash only in KM
    [InlineData(2, "USD", false)]  // exists in the database, but not for payments
    [InlineData(2, null, false)]
    [InlineData(null, "BAM", false)]
    [InlineData(9, "BAM", false)]  // unknown method
    public void Validators_PaymentMethodAndCurrency(int? method, string? currency, bool expected)
    {
        // Act
        var create = new CreateOrderCommandValidator().Validate(new CreateOrderCommand
        {
            DeliveryMethod = DeliveryMethodType.StorePickup, PaymentMethod = (PaymentMethodType?)method, CurrencyCode = currency,
            Items = [new CreateOrderCommandItem { ProductId = 1, Quantity = 1m }]
        });
        var accept = new AcceptB2BQuoteCommandValidator().Validate(new AcceptB2BQuoteCommand
        {
            Id = 1, DeliveryMethod = DeliveryMethodType.StorePickup, PaymentMethod = (PaymentMethodType?)method, CurrencyCode = currency
        });
        var change = new ChangeOrderPaymentCommandValidator().Validate(new ChangeOrderPaymentCommand
        {
            Id = 1, PaymentMethod = (PaymentMethodType?)method, CurrencyCode = currency
        });

        // Assert
        Assert.Equal(expected, create.IsValid);
        Assert.Equal(expected, accept.IsValid);
        Assert.Equal(expected, change.IsValid);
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
