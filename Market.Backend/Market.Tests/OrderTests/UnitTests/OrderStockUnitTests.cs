using Market.Application.Abstractions;
using Market.Application.Common.Exceptions;
using Market.Application.Modules.Sales.Orders.Commands.Status;
using Market.Application.Modules.Sales.Orders.Commands.Update;
using Market.Domain.Entities.Catalog;
using Market.Domain.Entities.Sales;
using Market.Infrastructure.Common;
using Microsoft.Extensions.Time.Testing;

namespace Market.Tests.OrderTests.UnitTests;

/// <summary>
/// Stock and order status: confirming an order takes the stock, cancelling returns exactly what was taken,
/// and every change has a stock movement.
/// </summary>
public class OrderStockUnitTests
{
    // One database per test; every context below is a new request to the same database.
    private readonly string _databaseName = Guid.NewGuid().ToString();

    private DatabaseContext NewContext()
    {
        var options = new DbContextOptionsBuilder<DatabaseContext>()
            .UseInMemoryDatabase(_databaseName)
            .Options;

        return new DatabaseContext(options, new FakeTimeProvider());
    }

    /// <summary>Product with the given stock; with options the whole stock is divided between them.</summary>
    private async Task<ProductEntity> AddProductAsync(int stock, params int[] variantStocks)
    {
        await using var context = NewContext();
        var sku = Guid.NewGuid().ToString("N");
        var product = new ProductEntity
        {
            Name = sku, Sku = sku, Price = 10m, StockQuantity = stock, IsEnabled = true,
            Category = new ProductCategoryEntity { Name = sku, IsEnabled = true }
        };
        context.Products.Add(product);
        await context.SaveChangesAsync();

        foreach (var variantStock in variantStocks)
        {
            context.ProductVariants.Add(new ProductVariantEntity
            {
                ProductId = product.Id, Name = $"Opcija {variantStock}", Sku = $"{sku}-{variantStock}", Price = 10m, StockQuantity = variantStock
            });
        }
        await context.SaveChangesAsync();

        return product;
    }

    private async Task<int> AddOrderAsync(OrderStatusType status, params (int ProductId, int? VariantId, decimal Quantity)[] items)
    {
        await using var context = NewContext();
        var order = new OrderEntity
        {
            ReferenceNumber = "ORD-TEST", MarketUserId = 1, OrderedAtUtc = DateTime.UtcNow, Status = status, TotalAmount = 10m * items.Length,
            DeliveryMethod = DeliveryMethodType.StorePickup,
            Payment = new PaymentEntity { Method = PaymentMethodType.CashOnDelivery, Status = PaymentStatusType.Pending, CurrencyId = 1, Amount = 10m * items.Length, ExchangeRate = 1m }
        };
        context.Orders.Add(order);

        foreach (var item in items)
        {
            context.OrderItems.Add(new OrderItemEntity
            {
                Order = order, ProductId = item.ProductId, ProductVariantId = item.VariantId, Quantity = item.Quantity,
                UnitPrice = 10m, Subtotal = 10m, DiscountAmount = null, DiscountPercent = null, Total = 10m
            });
        }
        await context.SaveChangesAsync();

        return order.Id;
    }

    private static Task ChangeStatusAsync(DatabaseContext context, int orderId, OrderStatusType status)
    {
        return new ChangeOrderStatusCommandHandler(context, new FakeAdmin(), new FakeTimeProvider(), new FakePaymentGateway())
            .Handle(new ChangeOrderStatusCommand { Id = orderId, NewStatus = status }, CancellationToken.None);
    }

    private async Task ChangeStatusAsync(int orderId, OrderStatusType status)
    {
        await using var context = NewContext();
        await ChangeStatusAsync(context, orderId, status);
    }

    /// <summary>Replaces the item of the order with one piece of the given product.</summary>
    private static Task ReplaceItemAsync(DatabaseContext context, int orderId, int productId)
    {
        return new UpdateOrderCommandHandler(context, new FakeAdmin(), new FakeTimeProvider(), new CurrencyConverter(context, new FakeTimeProvider()))
            .Handle(new UpdateOrderCommand { Id = orderId, Items = [new UpdateOrderCommandItem { ProductId = productId, Quantity = 1m }] }, CancellationToken.None);
    }

    private async Task<int> GetStockAsync(int productId)
    {
        await using var context = NewContext();
        return (await context.Products.SingleAsync(x => x.Id == productId)).StockQuantity;
    }

    private async Task<List<StockMovementEntity>> GetMovementsAsync()
    {
        await using var context = NewContext();
        return await context.StockMovements.OrderBy(x => x.Id).ToListAsync();
    }

    [Fact]
    public async Task OnlyConfirm_TakesTheStock_AndWritesASale()
    {
        // Arrange
        var product = await AddProductAsync(stock: 10);
        var orderId = await AddOrderAsync(OrderStatusType.Draft, (product.Id, null, 3m));

        // Act
        await ChangeStatusAsync(orderId, OrderStatusType.Confirmed);
        await ChangeStatusAsync(orderId, OrderStatusType.Completed);

        // Assert
        Assert.Equal(7, await GetStockAsync(product.Id));
        var sale = Assert.Single(await GetMovementsAsync());
        Assert.Equal(StockMovementType.Sale, sale.Type);
        Assert.Equal(-3, sale.Quantity);
        Assert.Equal(7, sale.StockAfter);
        Assert.Equal(orderId, sale.OrderId);
    }

    [Fact]
    public async Task Confirm_TwoOptionsOfOneProduct_TakesFromEachOptionAndFromTheTotal()
    {
        // Arrange
        var product = await AddProductAsync(stock: 10, 4, 6);
        await using var context = NewContext();
        var variants = await context.ProductVariants.AsNoTracking().OrderBy(x => x.StockQuantity).ToListAsync();
        var orderId = await AddOrderAsync(OrderStatusType.Draft, (product.Id, variants[0].Id, 1m), (product.Id, variants[1].Id, 2m));

        // Act
        await ChangeStatusAsync(orderId, OrderStatusType.Confirmed);

        // Assert
        Assert.Equal([3, 4], await context.ProductVariants.AsNoTracking().OrderBy(x => x.Id).Select(x => x.StockQuantity).ToListAsync());
        Assert.Equal(7, await GetStockAsync(product.Id));
        Assert.Equal([9, 7], (await GetMovementsAsync()).Select(x => x.StockAfter));
    }

    [Fact]
    public async Task Confirm_OneItemWithoutEnoughStock_ChangesNothing()
    {
        // Arrange: the first item has enough stock, the second one does not
        var enough = await AddProductAsync(stock: 10);
        var notEnough = await AddProductAsync(stock: 1);
        var orderId = await AddOrderAsync(OrderStatusType.Draft, (enough.Id, null, 2m), (notEnough.Id, null, 2m));

        // Act
        var ex = await Assert.ThrowsAsync<MarketBusinessRuleException>(() => ChangeStatusAsync(orderId, OrderStatusType.Confirmed));

        // Assert
        Assert.Equal("order.product.insufficientStock", ex.Code);
        Assert.Contains($"{notEnough.Name} (dostupno: 1, traženo: 2)", ex.Message); // no option, so only the product
        Assert.Equal(10, await GetStockAsync(enough.Id));
        Assert.Empty(await GetMovementsAsync());
        await using var context = NewContext();
        Assert.Equal(OrderStatusType.Draft, (await context.Orders.SingleAsync()).Status);
    }

    [Fact]
    public async Task Confirm_OptionWithoutEnoughStock_IsRejected_EvenIfTheProductHasEnough()
    {
        // Arrange
        var product = await AddProductAsync(stock: 10, 1);
        await using var context = NewContext();
        var variantId = (await context.ProductVariants.SingleAsync()).Id;
        var orderId = await AddOrderAsync(OrderStatusType.Draft, (product.Id, variantId, 2m));

        // Act
        var ex = await Assert.ThrowsAsync<MarketBusinessRuleException>(() => ChangeStatusAsync(orderId, OrderStatusType.Confirmed));

        // Assert
        Assert.Equal("order.product.insufficientStock", ex.Code);
        Assert.Contains($"{product.Name} (Opcija 1) (dostupno: 1, traženo: 2)", ex.Message);
    }

    [Theory]
    [InlineData("product", "order.product.disabled")]
    [InlineData("category", "order.product.categoryDisabled")]
    [InlineData("option", "order.variant.disabled")]
    public async Task DisabledAfterTheOrder_CannotBeConfirmed_ButAConfirmedOrderCanBeFinished(string disabled, string expectedCode)
    {
        // Arrange: the first order is confirmed before the shop disables the product, the second one is still a draft
        var product = await AddProductAsync(stock: 10, 4);
        int variantId;
        await using (var readContext = NewContext())
        {
            variantId = (await readContext.ProductVariants.SingleAsync()).Id;
        }
        var confirmedId = await AddOrderAsync(OrderStatusType.Draft, (product.Id, variantId, 1m));
        var draftId = await AddOrderAsync(OrderStatusType.Draft, (product.Id, variantId, 1m));
        await ChangeStatusAsync(confirmedId, OrderStatusType.Confirmed);

        await using var context = NewContext();
        var variant = await context.ProductVariants.Include(x => x.Product.Category).SingleAsync();
        if (disabled == "product")
            variant.Product.IsEnabled = false;
        else if (disabled == "category")
            variant.Product.Category!.IsEnabled = false;
        else
            variant.IsEnabled = false;
        await context.SaveChangesAsync();

        // Act
        var ex = await Assert.ThrowsAsync<MarketBusinessRuleException>(() => ChangeStatusAsync(draftId, OrderStatusType.Confirmed));
        await ChangeStatusAsync(confirmedId, OrderStatusType.Completed);
        await ChangeStatusAsync(draftId, OrderStatusType.Cancelled);

        // Assert: only the first order took a piece
        Assert.Equal(expectedCode, ex.Code);
        Assert.Contains(product.Name, ex.Message);
        Assert.Equal(9, await GetStockAsync(product.Id));
    }

    [Fact]
    public async Task Confirm_OldDraftWithoutChosenOption_IsRejected()
    {
        // Arrange
        var product = await AddProductAsync(stock: 10, 5);
        var orderId = await AddOrderAsync(OrderStatusType.Draft, (product.Id, null, 1m));

        // Act
        var ex = await Assert.ThrowsAsync<MarketBusinessRuleException>(() => ChangeStatusAsync(orderId, OrderStatusType.Confirmed));

        // Assert
        Assert.Equal("order.variant.required", ex.Code);
    }

    [Theory]
    [InlineData(false)] // cancelled while confirmed
    [InlineData(true)]  // cancelled after it was paid
    public async Task Cancel_ReturnsWhatTheOrderTook(bool paid)
    {
        // Arrange
        var product = await AddProductAsync(stock: 10, 4);
        await using var context = NewContext();
        var variantId = (await context.ProductVariants.SingleAsync()).Id;
        var orderId = await AddOrderAsync(OrderStatusType.Draft, (product.Id, variantId, 3m));
        await ChangeStatusAsync(orderId, OrderStatusType.Confirmed);
        if (paid)
        {
            await using var paidContext = NewContext();
            (await paidContext.Orders.SingleAsync()).Status = OrderStatusType.Paid;
            await paidContext.SaveChangesAsync();
        }

        // Act
        await ChangeStatusAsync(orderId, OrderStatusType.Cancelled);

        // Assert
        Assert.Equal(10, await GetStockAsync(product.Id));
        Assert.Equal(4, (await context.ProductVariants.AsNoTracking().SingleAsync()).StockQuantity);
        var movements = await GetMovementsAsync();
        Assert.Equal([StockMovementType.Sale, StockMovementType.SaleCancelled], movements.Select(x => x.Type));
        Assert.Equal([-3, 3], movements.Select(x => x.Quantity));
        Assert.Equal(orderId, movements[1].OrderId);
    }

    [Theory]
    [InlineData(OrderStatusType.Draft)]
    [InlineData(OrderStatusType.Confirmed)] // confirmed before orders changed the stock, so it has no sale
    public async Task Cancel_OrderThatTookNothing_ReturnsNothing(OrderStatusType status)
    {
        // Arrange: another order of the same product did take stock
        var product = await AddProductAsync(stock: 10);
        var otherOrderId = await AddOrderAsync(OrderStatusType.Draft, (product.Id, null, 2m));
        await ChangeStatusAsync(otherOrderId, OrderStatusType.Confirmed);
        var orderId = await AddOrderAsync(status, (product.Id, null, 5m));

        // Act
        await ChangeStatusAsync(orderId, OrderStatusType.Cancelled);

        // Assert
        Assert.Equal(8, await GetStockAsync(product.Id));
        Assert.Single(await GetMovementsAsync());
    }

    [Fact]
    public async Task TwoOrdersForTheLastPiece_AtTheSameTime_OnlyTheFirstIsConfirmed()
    {
        // Arrange: the second administrator has already read the stock (1) when the first one confirms
        var product = await AddProductAsync(stock: 1);
        var firstId = await AddOrderAsync(OrderStatusType.Draft, (product.Id, null, 1m));
        var secondId = await AddOrderAsync(OrderStatusType.Draft, (product.Id, null, 1m));
        await using var second = NewContext();
        await second.Products.LoadAsync();

        // Act
        await ChangeStatusAsync(firstId, OrderStatusType.Confirmed);

        // Assert
        await Assert.ThrowsAsync<DbUpdateConcurrencyException>(() => ChangeStatusAsync(second, secondId, OrderStatusType.Confirmed));
        Assert.Equal(0, await GetStockAsync(product.Id));
    }

    [Fact]
    public async Task OneOrder_CompletedAndCancelled_AtTheSameTime_OnlyTheFirstSucceeds()
    {
        // Arrange: the second administrator still sees the order as confirmed
        var product = await AddProductAsync(stock: 5);
        var orderId = await AddOrderAsync(OrderStatusType.Draft, (product.Id, null, 1m));
        await ChangeStatusAsync(orderId, OrderStatusType.Confirmed);
        await using var second = NewContext();
        await second.Orders.LoadAsync();

        // Act
        await ChangeStatusAsync(orderId, OrderStatusType.Cancelled);

        // Assert
        await Assert.ThrowsAsync<DbUpdateConcurrencyException>(() => ChangeStatusAsync(second, orderId, OrderStatusType.Completed));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task OneDraft_ChangedAndConfirmed_AtTheSameTime_OnlyTheFirstSucceeds(bool isChangedFirst)
    {
        // Arrange: both products cost the same, so the total of the order and the payment do not change
        await using var second = NewContext();
        await second.Database.EnsureCreatedAsync(); // currencies from StaticDataSeeder
        var oldProduct = await AddProductAsync(stock: 5);
        var newProduct = await AddProductAsync(stock: 5);
        var orderId = await AddOrderAsync(OrderStatusType.Draft, (oldProduct.Id, null, 1m));

        // The second user has already read the order and its items.
        await second.Orders.Include(x => x.Payment).LoadAsync();
        await second.OrderItems.LoadAsync();

        // Act & Assert: the later save fails, so the stock cannot be taken from a product that is not in the order any more
        await using var first = NewContext();
        if (isChangedFirst)
        {
            await ReplaceItemAsync(first, orderId, newProduct.Id);
            await Assert.ThrowsAsync<DbUpdateConcurrencyException>(() => ChangeStatusAsync(second, orderId, OrderStatusType.Confirmed));
        }
        else
        {
            await ChangeStatusAsync(first, orderId, OrderStatusType.Confirmed);
            await Assert.ThrowsAsync<DbUpdateConcurrencyException>(() => ReplaceItemAsync(second, orderId, newProduct.Id));
        }
    }

    private sealed class FakeAdmin : IAppCurrentUser
    {
        public int? UserId => 1;
        public string? Email => null;
        public bool IsAuthenticated => true;
        public bool IsAdmin => true;
        public bool IsManager => false;
        public bool IsEmployee => false;
    }
}
