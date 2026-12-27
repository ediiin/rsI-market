using Market.Application.Abstractions;
using Market.Application.Common.Exceptions;
using Market.Application.Modules.Sales.Orders.Commands.Cancel;
using Market.Application.Modules.Sales.Orders.Commands.StartPayment;
using Market.Application.Modules.Sales.Orders.Commands.Status;
using Market.Domain.Entities.Catalog;
using Market.Domain.Entities.Sales;
using Microsoft.Extensions.Time.Testing;

namespace Market.Tests.OrderTests.UnitTests;

/// <summary>
/// The customer cancels their own order before it is paid or shipped: the stock goes back, the payment is
/// cancelled, the open payment page is closed, and the history shows who cancelled the order and why.
/// </summary>
public class CancelOrderUnitTests
{
    private const int CustomerId = 1;
    private const int AdminId = 2;

    private readonly FakeTimeProvider _clock = new(new DateTimeOffset(2026, 12, 27, 12, 0, 0, TimeSpan.Zero));
    private readonly FakePaymentGateway _gateway = new();

    // One database per test; every context below is a new request to the same database.
    private readonly string _databaseName = Guid.NewGuid().ToString();

    private DatabaseContext NewContext()
    {
        var options = new DbContextOptionsBuilder<DatabaseContext>()
            .UseInMemoryDatabase(_databaseName)
            .Options;

        var context = new DatabaseContext(options, _clock);
        context.Database.EnsureCreated(); // currencies from StaticDataSeeder

        return context;
    }

    /// <summary>
    /// Order for 2 pieces of Miš (10 in stock) and 3 pieces of the black Tastatura (4 of 9 in stock).
    /// </summary>
    private async Task<int> AddOrderAsync(OrderStatusType status = OrderStatusType.Draft, PaymentMethodType? method = PaymentMethodType.Card)
    {
        await using var context = NewContext();
        var category = new ProductCategoryEntity { Name = "Periferija", IsEnabled = true };
        var mouse = new ProductEntity { Name = "Miš", Sku = "A", Price = 10m, StockQuantity = 10, Category = category, IsEnabled = true };
        var keyboard = new ProductEntity { Name = "Tastatura", Sku = "B", Price = 10m, StockQuantity = 9, Category = category, IsEnabled = true };
        var black = new ProductVariantEntity { Product = keyboard, Name = "Crna", Sku = "B-1", Price = 10m, StockQuantity = 4 };

        var order = new OrderEntity
        {
            ReferenceNumber = "ORD-TEST", MarketUserId = CustomerId, OrderedAtUtc = _clock.GetUtcNow().UtcDateTime, Status = status,
            TotalAmount = 50m, DeliveryMethod = DeliveryMethodType.StorePickup,
            Payment = method is null ? null : new PaymentEntity { Method = method.Value, Status = PaymentStatusType.Pending, CurrencyId = 1, Amount = 50m, ExchangeRate = 1m }
        };
        context.OrderItems.AddRange(
            new OrderItemEntity { Order = order, ProductId = 0, Product = mouse, Quantity = 2m, UnitPrice = 10m, Subtotal = 20m, DiscountAmount = null, DiscountPercent = null, Total = 20m },
            new OrderItemEntity { Order = order, ProductId = 0, Product = keyboard, ProductVariant = black, Quantity = 3m, UnitPrice = 10m, Subtotal = 30m, DiscountAmount = null, DiscountPercent = null, Total = 30m });
        await context.SaveChangesAsync();

        return order.Id;
    }

    private async Task ChangeStatusAsync(int orderId, OrderStatusType status)
    {
        await using var context = NewContext();
        await new ChangeOrderStatusCommandHandler(context, new FakeUser(AdminId, true), _clock, _gateway)
            .Handle(new ChangeOrderStatusCommand { Id = orderId, NewStatus = status }, CancellationToken.None);
    }

    /// <summary>The customer opens the payment page; returns its id.</summary>
    private async Task<string> OpenPaymentPageAsync(int orderId)
    {
        await using var context = NewContext();
        await new StartOrderPaymentCommandHandler(context, new FakeUser(CustomerId, false), _gateway)
            .Handle(new StartOrderPaymentCommand { Id = orderId }, CancellationToken.None);

        return (await context.Payments.SingleAsync(x => x.OrderId == orderId)).StripeSessionId!;
    }

    private Task CancelAsync(DatabaseContext context, int orderId, int userId = CustomerId)
    {
        return new CancelOrderCommandHandler(context, new FakeUser(userId, userId == AdminId), _clock, _gateway)
            .Handle(new CancelOrderCommand { Id = orderId, Note = " Predomislio sam se " }, CancellationToken.None);
    }

    private async Task CancelAsync(int orderId, int userId = CustomerId)
    {
        await using var context = NewContext();
        await CancelAsync(context, orderId, userId);
    }

    private async Task<OrderEntity> GetOrderAsync(int orderId)
    {
        await using var context = NewContext();
        return await context.Orders
            .Include(x => x.Payment)
            .Include(x => x.StatusHistory)
            .SingleAsync(x => x.Id == orderId);
    }

    /// <summary>Stock of Miš, Tastatura and the black Tastatura.</summary>
    private async Task<List<int>> GetStockAsync()
    {
        await using var context = NewContext();
        var stock = await context.Products.OrderBy(x => x.Sku).Select(x => x.StockQuantity).ToListAsync();
        stock.Add((await context.ProductVariants.SingleAsync()).StockQuantity);
        return stock;
    }

    [Fact]
    public async Task Cancel_ConfirmedOrder_ReturnsTheStock_AndSavesWhoAndWhy()
    {
        // Arrange
        var orderId = await AddOrderAsync();
        await ChangeStatusAsync(orderId, OrderStatusType.Confirmed);
        var stockAfterConfirm = await GetStockAsync();

        // Act
        await CancelAsync(orderId);

        // Assert
        Assert.Equal([8, 6, 1], stockAfterConfirm);
        Assert.Equal([10, 9, 4], await GetStockAsync());

        var order = await GetOrderAsync(orderId);
        Assert.Equal((OrderStatusType.Cancelled, PaymentStatusType.Cancelled), (order.Status, order.Payment!.Status));
        var history = order.StatusHistory.Single(x => x.Status == OrderStatusType.Cancelled);
        Assert.Equal((CustomerId, "Predomislio sam se"), (history.ChangedByUserId!.Value, history.Note));

        await using var context = NewContext();
        var returned = await context.StockMovements.Where(x => x.Type == StockMovementType.SaleCancelled).OrderBy(x => x.ProductId).ToListAsync();
        Assert.Equal([(2, 10), (3, 9)], returned.Select(x => (x.Quantity, x.StockAfter)));
        Assert.All(returned, x => Assert.Equal((orderId, CustomerId), (x.OrderId!.Value, x.CreatedByUserId!.Value)));
    }

    [Theory]
    [InlineData(PaymentMethodType.Card)]
    [InlineData(PaymentMethodType.CashOnDelivery)]
    [InlineData(null)] // an old order without a payment
    public async Task Cancel_Draft_DoesNotChangeTheStock(PaymentMethodType? method)
    {
        // Arrange
        var orderId = await AddOrderAsync(method: method);

        // Act
        await CancelAsync(orderId);

        // Assert
        var order = await GetOrderAsync(orderId);
        Assert.Equal(OrderStatusType.Cancelled, order.Status);
        Assert.Equal(method is null ? null : PaymentStatusType.Cancelled, order.Payment?.Status);
        Assert.Equal([10, 9, 4], await GetStockAsync());
        await using var context = NewContext();
        Assert.Empty(context.StockMovements);
    }

    [Theory]
    [InlineData(OrderStatusType.Paid)]
    [InlineData(OrderStatusType.Shipped)]
    [InlineData(OrderStatusType.Completed)]
    [InlineData(OrderStatusType.Cancelled)]
    public async Task Cancel_PaidShippedOrFinishedOrder_ThrowsBusinessRule(OrderStatusType status)
    {
        // Arrange
        var orderId = await AddOrderAsync(status);

        // Act
        var ex = await Assert.ThrowsAsync<MarketBusinessRuleException>(() => CancelAsync(orderId));

        // Assert
        Assert.Equal("order.cancel.notAllowed", ex.Code);
        var order = await GetOrderAsync(orderId);
        Assert.Equal((status, PaymentStatusType.Pending), (order.Status, order.Payment!.Status));
        Assert.Empty(order.StatusHistory);
    }

    [Theory]
    [InlineData(3)] // another customer
    [InlineData(AdminId)]
    public async Task Cancel_OrderOfAnotherCustomer_IsNotFound(int userId)
    {
        // Arrange
        var orderId = await AddOrderAsync();

        // Act & Assert
        await Assert.ThrowsAsync<MarketNotFoundException>(() => CancelAsync(orderId, userId));
        Assert.Equal(OrderStatusType.Draft, (await GetOrderAsync(orderId)).Status);
    }

    [Fact]
    public async Task Cancel_ClosesTheOpenPaymentPage()
    {
        // Arrange
        var orderId = await AddOrderAsync();
        await ChangeStatusAsync(orderId, OrderStatusType.Confirmed);
        var sessionId = await OpenPaymentPageAsync(orderId);

        // Act
        await CancelAsync(orderId);

        // Assert: a page without an address cannot be paid
        Assert.Null((await _gateway.GetPageAsync(sessionId)).Url);
        Assert.Equal(PaymentStatusType.Cancelled, (await GetOrderAsync(orderId)).Payment!.Status);
    }

    [Fact]
    public async Task Cancel_WhenTheCustomerHasJustPaid_ThrowsBusinessRule_AndSavesNothing()
    {
        // Arrange: paid at Stripe, but the webhook has not arrived yet
        var orderId = await AddOrderAsync();
        await ChangeStatusAsync(orderId, OrderStatusType.Confirmed);
        _gateway.Pay(await OpenPaymentPageAsync(orderId));

        // Act
        var ex = await Assert.ThrowsAsync<MarketBusinessRuleException>(() => CancelAsync(orderId));

        // Assert
        Assert.Equal("order.payment.processing", ex.Code);
        var order = await GetOrderAsync(orderId);
        Assert.Equal((OrderStatusType.Confirmed, PaymentStatusType.Pending), (order.Status, order.Payment!.Status));
        Assert.Equal([8, 6, 1], await GetStockAsync());
    }

    [Theory]
    [InlineData(true)]  // the staff completes the order
    [InlineData(false)] // the customer opens the payment page in another tab
    public async Task Cancel_WhenTheOrderChangedInTheMeantime_ThrowsConcurrencyException(bool isCompleted)
    {
        // Arrange: this request has already read the order as confirmed
        var orderId = await AddOrderAsync(method: isCompleted ? PaymentMethodType.CashOnDelivery : PaymentMethodType.Card);
        await ChangeStatusAsync(orderId, OrderStatusType.Confirmed);
        await using var late = NewContext();
        await late.Orders.Include(x => x.Payment).LoadAsync();

        // Act
        if (isCompleted)
            await ChangeStatusAsync(orderId, OrderStatusType.Completed);
        else
            await OpenPaymentPageAsync(orderId);

        // Assert
        await Assert.ThrowsAsync<DbUpdateConcurrencyException>(() => CancelAsync(late, orderId));
    }

    [Theory]
    [InlineData(null, true)]
    [InlineData(500, true)]
    [InlineData(501, false)]
    public void Validator_ChecksTheLengthOfTheNote(int? length, bool isValid)
    {
        // Arrange
        var command = new CancelOrderCommand { Id = 1, Note = length is null ? null : new string('a', length.Value) };

        // Act
        var result = new CancelOrderCommandValidator().Validate(command);

        // Assert
        Assert.Equal(isValid, result.IsValid);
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
