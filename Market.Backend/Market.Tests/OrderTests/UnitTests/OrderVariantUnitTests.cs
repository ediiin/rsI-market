using Market.Application.Abstractions;
using Market.Application.Common.Exceptions;
using Market.Application.Modules.Catalog.ProductVariants.Commands.Delete;
using Market.Application.Modules.Sales.Orders.Commands.Create;
using Market.Application.Modules.Sales.Orders.Commands.Update;
using Market.Application.Modules.Sales.Orders.Queries.GetById;
using Market.Domain.Entities.Catalog;
using Market.Domain.Entities.Identity;
using Market.Domain.Entities.Sales;
using Market.Infrastructure.Common;
using Microsoft.Extensions.Time.Testing;

namespace Market.Tests.OrderTests.UnitTests;

/// <summary>
/// Options in orders: a product with options needs a chosen one, the price and the stock come from it,
/// and an option that was ordered cannot be deleted.
/// </summary>
public class OrderVariantUnitTests
{
    private const int UserId = 1;

    private static DatabaseContext GetInMemoryDbContext()
    {
        var options = new DbContextOptionsBuilder<DatabaseContext>()
            .UseInMemoryDatabase(Guid.NewGuid().ToString()) // Each test gets a new database
            .Options;

        var context = new DatabaseContext(options, new FakeTimeProvider());
        context.Database.EnsureCreated(); // currencies and the EUR rate from StaticDataSeeder

        return context;
    }

    /// <summary>Product with the price 100 and 10 pieces in stock.</summary>
    private static async Task<ProductEntity> AddProductAsync(DatabaseContext context, string sku = "SKU-1", bool categoryEnabled = true)
    {
        var category = new ProductCategoryEntity { Name = $"Kategorija {sku}", IsEnabled = categoryEnabled };
        var product = new ProductEntity { Name = $"Proizvod {sku}", Sku = sku, Price = 100m, StockQuantity = 10, Category = category, IsEnabled = true };
        context.Products.Add(product);
        await context.SaveChangesAsync();

        return product;
    }

    private static async Task<ProductVariantEntity> AddVariantAsync(
        DatabaseContext context, int productId, string name, decimal price, int stock = 5, bool isEnabled = true)
    {
        var variant = new ProductVariantEntity
        {
            ProductId = productId, Name = name, Sku = $"V-{name}", Price = price, StockQuantity = stock, IsEnabled = isEnabled
        };
        context.ProductVariants.Add(variant);
        await context.SaveChangesAsync();

        return variant;
    }

    private static Task<int> CreateAsync(DatabaseContext context, params CreateOrderCommandItem[] items)
    {
        return new CreateOrderCommandHandler(context, new FakeCurrentUser(), TimeProvider.System, new CurrencyConverter(context, TimeProvider.System))
            .Handle(new CreateOrderCommand { PaymentMethod = PaymentMethodType.Card, CurrencyCode = "BAM", Items = [.. items] }, CancellationToken.None);
    }

    private static Task UpdateAsync(DatabaseContext context, int orderId, params UpdateOrderCommandItem[] items)
    {
        return new UpdateOrderCommandHandler(context, new FakeCurrentUser(), TimeProvider.System, new CurrencyConverter(context, TimeProvider.System))
            .Handle(new UpdateOrderCommand { Id = orderId, Items = [.. items] }, CancellationToken.None);
    }

    /// <summary>Creates and updates an order with the same item: both must be rejected with the same error.</summary>
    private static async Task<(TException Create, TException Update)> AssertBothRejectedAsync<TException>(
        DatabaseContext context, int productId, int? variantId, decimal quantity = 1m)
        where TException : Exception
    {
        var other = await AddProductAsync(context, "OTHER");
        var orderId = await CreateAsync(context, new CreateOrderCommandItem { ProductId = other.Id, Quantity = 1m });

        var create = await Assert.ThrowsAsync<TException>(() =>
            CreateAsync(context, new CreateOrderCommandItem { ProductId = productId, VariantId = variantId, Quantity = quantity }));
        var update = await Assert.ThrowsAsync<TException>(() =>
            UpdateAsync(context, orderId, new UpdateOrderCommandItem { ProductId = productId, VariantId = variantId, Quantity = quantity }));

        return (create, update);
    }

    [Fact]
    public async Task Create_TwoOptionsOfOneProduct_EachUsesItsOwnPrice()
    {
        // Arrange
        await using var context = GetInMemoryDbContext();
        context.Users.Add(new MarketUserEntity { Id = UserId, Firstname = "Test", Lastname = "Kupac", Email = "kupac@test.local", PasswordHash = "x" });
        var product = await AddProductAsync(context);
        var small = await AddVariantAsync(context, product.Id, "256 GB", 110m);
        var big = await AddVariantAsync(context, product.Id, "512 GB", 150m);

        // Act
        var orderId = await CreateAsync(context,
            new CreateOrderCommandItem { ProductId = product.Id, VariantId = small.Id, Quantity = 2m },
            new CreateOrderCommandItem { ProductId = product.Id, VariantId = big.Id, Quantity = 1m });
        var order = await new GetOrderByIdQueryHandler(context, new FakeCurrentUser())
            .Handle(new GetOrderByIdQuery { Id = orderId }, CancellationToken.None);

        // Assert
        Assert.Equal(["256 GB", "512 GB"], order.Items.Select(x => x.VariantName).Order());
        Assert.Equal(110m, order.Items.Single(x => x.VariantId == small.Id).UnitPrice);
        Assert.Equal(150m, order.Items.Single(x => x.VariantId == big.Id).UnitPrice);
        Assert.Equal(370m, order.TotalAmount);
    }

    [Fact]
    public async Task Create_DiscountOfTheProduct_AppliesToThePriceOfTheOption()
    {
        // Arrange
        await using var context = GetInMemoryDbContext();
        var product = await AddProductAsync(context);
        var variant = await AddVariantAsync(context, product.Id, "512 GB", 150m);
        context.Discounts.Add(new DiscountEntity { Name = "Akcija", Percent = 10, ProductId = product.Id, StartsAtUtc = DateTime.UtcNow.AddDays(-1), IsActive = true });
        await context.SaveChangesAsync();

        // Act
        await CreateAsync(context, new CreateOrderCommandItem { ProductId = product.Id, VariantId = variant.Id, Quantity = 1m });

        // Assert
        Assert.Equal(135m, (await context.OrderItems.SingleAsync()).Total);
    }

    [Fact]
    public async Task ProductWithOptions_WithoutChosenOption_IsRejected()
    {
        // Arrange
        await using var context = GetInMemoryDbContext();
        var product = await AddProductAsync(context);
        await AddVariantAsync(context, product.Id, "256 GB", 110m);

        // Act
        var (create, update) = await AssertBothRejectedAsync<MarketBusinessRuleException>(context, product.Id, variantId: null);

        // Assert
        Assert.Equal("order.variant.required", create.Code);
        Assert.Equal("order.variant.required", update.Code);
    }

    [Fact]
    public async Task OptionOfAnotherProduct_IsNotFound()
    {
        // Arrange: both products are in the request, so the option of the second one is loaded too
        await using var context = GetInMemoryDbContext();
        var product = await AddProductAsync(context);
        var foreignProduct = await AddProductAsync(context, "SKU-2");
        var foreignVariant = await AddVariantAsync(context, foreignProduct.Id, "256 GB", 110m);
        var orderId = await CreateAsync(context, new CreateOrderCommandItem { ProductId = product.Id, Quantity = 1m });

        // Act + Assert
        await Assert.ThrowsAsync<MarketNotFoundException>(() => CreateAsync(context,
            new CreateOrderCommandItem { ProductId = foreignProduct.Id, VariantId = foreignVariant.Id, Quantity = 1m },
            new CreateOrderCommandItem { ProductId = product.Id, VariantId = foreignVariant.Id, Quantity = 1m }));
        await Assert.ThrowsAsync<MarketNotFoundException>(() => UpdateAsync(context, orderId,
            new UpdateOrderCommandItem { ProductId = foreignProduct.Id, VariantId = foreignVariant.Id, Quantity = 1m },
            new UpdateOrderCommandItem { ProductId = product.Id, VariantId = foreignVariant.Id, Quantity = 1m }));
    }

    [Fact]
    public async Task DisabledOption_IsRejected()
    {
        // Arrange
        await using var context = GetInMemoryDbContext();
        var product = await AddProductAsync(context);
        var variant = await AddVariantAsync(context, product.Id, "256 GB", 110m, isEnabled: false);

        // Act
        var (create, update) = await AssertBothRejectedAsync<MarketBusinessRuleException>(context, product.Id, variant.Id);

        // Assert
        Assert.Equal("order.variant.disabled", create.Code);
        Assert.Equal("order.variant.disabled", update.Code);
    }

    [Fact]
    public async Task MoreThanTheStockOfTheOption_IsRejected_EvenIfTheProductHasEnough()
    {
        // Arrange: the product has 10 pieces, but the option only 3
        await using var context = GetInMemoryDbContext();
        var product = await AddProductAsync(context);
        var variant = await AddVariantAsync(context, product.Id, "256 GB", 110m, stock: 3);

        // Act
        var (create, update) = await AssertBothRejectedAsync<MarketBusinessRuleException>(context, product.Id, variant.Id, quantity: 4m);

        // Assert
        Assert.Equal("order.product.insufficientStock", create.Code);
        Assert.Equal("order.product.insufficientStock", update.Code);
        Assert.Equal("Nema dovoljno zaliha za proizvod Proizvod SKU-1 (256 GB) (dostupno: 3, traženo: 4).", create.Message);
        Assert.Equal(create.Message, update.Message);
    }

    [Fact]
    public async Task ProductFromDisabledCategory_IsRejected()
    {
        // Arrange
        await using var context = GetInMemoryDbContext();
        var product = await AddProductAsync(context, categoryEnabled: false);

        // Act
        var (create, update) = await AssertBothRejectedAsync<MarketBusinessRuleException>(context, product.Id, variantId: null);

        // Assert
        Assert.Equal("order.product.categoryDisabled", create.Code);
        Assert.Equal("order.product.categoryDisabled", update.Code);
    }

    [Fact]
    public async Task Update_ExistingItem_GetsAnotherOptionAndItsPrice()
    {
        // Arrange
        await using var context = GetInMemoryDbContext();
        var product = await AddProductAsync(context);
        var small = await AddVariantAsync(context, product.Id, "256 GB", 110m);
        var big = await AddVariantAsync(context, product.Id, "512 GB", 150m);
        var orderId = await CreateAsync(context, new CreateOrderCommandItem { ProductId = product.Id, VariantId = small.Id, Quantity = 1m });
        var itemId = (await context.OrderItems.SingleAsync()).Id;

        // Act: the same item with another option, and a new item with the first option
        await UpdateAsync(context, orderId,
            new UpdateOrderCommandItem { Id = itemId, ProductId = product.Id, VariantId = big.Id, Quantity = 1m },
            new UpdateOrderCommandItem { ProductId = product.Id, VariantId = small.Id, Quantity = 1m });

        // Assert
        var items = await context.OrderItems.AsNoTracking().OrderBy(x => x.Id).ToListAsync();
        Assert.Equal([big.Id, small.Id], items.Select(x => x.ProductVariantId!.Value));
        Assert.Equal([150m, 110m], items.Select(x => x.UnitPrice));
        Assert.Equal(260m, (await context.Orders.AsNoTracking().SingleAsync()).TotalAmount);
    }

    [Fact]
    public async Task DeleteVariant_UsedInOrder_IsRejected_UntilItIsRemovedFromTheDraft()
    {
        // Arrange: the option was ordered and then its stock became 0
        await using var context = GetInMemoryDbContext();
        var product = await AddProductAsync(context);
        var ordered = await AddVariantAsync(context, product.Id, "256 GB", 110m);
        var other = await AddVariantAsync(context, product.Id, "512 GB", 150m);
        var orderId = await CreateAsync(context, new CreateOrderCommandItem { ProductId = product.Id, VariantId = ordered.Id, Quantity = 1m });
        ordered.StockQuantity = 0;
        await context.SaveChangesAsync();
        var handler = new DeleteProductVariantCommandHandler(context);
        var command = new DeleteProductVariantCommand { ProductId = product.Id, Id = ordered.Id };

        // Act
        var ex = await Assert.ThrowsAsync<MarketBusinessRuleException>(() => handler.Handle(command, CancellationToken.None));
        await UpdateAsync(context, orderId, new UpdateOrderCommandItem { ProductId = product.Id, VariantId = other.Id, Quantity = 1m });
        await handler.Handle(command, CancellationToken.None);

        // Assert
        Assert.Equal("product.variant.usedInOrders", ex.Code);
        Assert.Equal(other.Id, (await context.ProductVariants.SingleAsync()).Id);
    }

    [Theory]
    [InlineData(1, 2, true)]        // two different options
    [InlineData(1, 1, false)]       // the same option twice
    [InlineData(null, null, false)] // the same product without options twice
    [InlineData(0, 1, false)]       // 0 is not an id
    public void Validator_SameProductTwice_IsValidOnlyWithDifferentOptions(int? firstVariantId, int? secondVariantId, bool expected)
    {
        // Act
        var create = new CreateOrderCommandValidator().Validate(new CreateOrderCommand
        {
            DeliveryMethod = DeliveryMethodType.StorePickup,
            PaymentMethod = PaymentMethodType.Card, CurrencyCode = "BAM",
            Items =
            [
                new CreateOrderCommandItem { ProductId = 1, VariantId = firstVariantId, Quantity = 1m },
                new CreateOrderCommandItem { ProductId = 1, VariantId = secondVariantId, Quantity = 1m }
            ]
        });
        var update = new UpdateOrderCommandValidator().Validate(new UpdateOrderCommand
        {
            Id = 1,
            Items =
            [
                new UpdateOrderCommandItem { ProductId = 1, VariantId = firstVariantId, Quantity = 1m },
                new UpdateOrderCommandItem { ProductId = 1, VariantId = secondVariantId, Quantity = 1m }
            ]
        });

        // Assert
        Assert.Equal(expected, create.IsValid);
        Assert.Equal(expected, update.IsValid);
    }

    [Theory]
    [InlineData(5, 6, true)]  // two existing items
    [InlineData(0, 0, true)]  // two new items
    [InlineData(5, 5, false)] // the same existing item twice
    public void UpdateValidator_SameItemTwice_IsNotValid(int firstId, int secondId, bool expected)
    {
        // Act
        var result = new UpdateOrderCommandValidator().Validate(new UpdateOrderCommand
        {
            Id = 1,
            Items =
            [
                new UpdateOrderCommandItem { Id = firstId, ProductId = 1, Quantity = 1m },
                new UpdateOrderCommandItem { Id = secondId, ProductId = 2, Quantity = 1m }
            ]
        });

        // Assert
        Assert.Equal(expected, result.IsValid);
    }

    private sealed class FakeCurrentUser : IAppCurrentUser
    {
        public int? UserId => OrderVariantUnitTests.UserId;
        public string? Email => null;
        public bool IsAuthenticated => true;
        public bool IsAdmin => false;
        public bool IsManager => false;
        public bool IsEmployee => false;
    }
}
