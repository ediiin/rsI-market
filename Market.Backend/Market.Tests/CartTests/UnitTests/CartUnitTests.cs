using Market.Application.Abstractions;
using Market.Application.Common.Exceptions;
using Market.Application.Modules.Catalog.Products.Commands.Delete;
using Market.Application.Modules.Catalog.ProductVariants.Commands.Delete;
using Market.Application.Modules.Sales.Carts.Commands.AddItem;
using Market.Application.Modules.Sales.Carts.Commands.RemoveItem;
using Market.Application.Modules.Sales.Carts.Commands.UpdateItem;
using Market.Application.Modules.Sales.Carts.Queries.Get;
using Market.Application.Modules.Sales.Orders.Commands.Create;
using Market.Domain.Entities.Catalog;
using Market.Domain.Entities.Identity;
using Market.Domain.Entities.Sales;
using Market.Infrastructure.Common;
using Microsoft.Extensions.Time.Testing;

namespace Market.Tests.CartTests.UnitTests;

/// <summary>
/// Server cart: the same product and option is one item, prices come from the catalog, saved and unavailable
/// items are not part of the total, and an order takes only the ordered items out of the cart.
/// </summary>
public class CartUnitTests
{
    private readonly FakeTimeProvider _clock = new(new DateTimeOffset(2026, 12, 19, 12, 0, 0, TimeSpan.Zero));

    // One database per test; every context below is a new request to the same database.
    private readonly string _databaseName = Guid.NewGuid().ToString();

    private int _customerId;
    private int _otherCustomerId;
    private int _categoryId;

    private DatabaseContext NewContext()
    {
        var options = new DbContextOptionsBuilder<DatabaseContext>()
            .UseInMemoryDatabase(_databaseName)
            .Options;

        var context = new DatabaseContext(options, _clock);
        context.Database.EnsureCreated(); // currencies and the EUR rate from StaticDataSeeder

        return context;
    }

    private async Task AddUsersAndCategoryAsync()
    {
        await using var context = NewContext();
        var customer = new MarketUserEntity { Firstname = "Nina", Lastname = "Kupac", Email = "nina@test.local", PasswordHash = "x" };
        var other = new MarketUserEntity { Firstname = "Iris", Lastname = "Kupac", Email = "iris@test.local", PasswordHash = "x" };
        var category = new ProductCategoryEntity { Name = "Periferija", IsEnabled = true };
        context.AddRange(customer, other, category);
        await context.SaveChangesAsync();

        (_customerId, _otherCustomerId, _categoryId) = (customer.Id, other.Id, category.Id);
    }

    /// <summary>New product with 10 pieces in stock.</summary>
    private async Task<int> AddProductAsync(decimal price = 100m, bool isEnabled = true)
    {
        await using var context = NewContext();
        var product = new ProductEntity
        {
            Name = $"Proizvod {Guid.NewGuid():N}", Sku = Guid.NewGuid().ToString("N"), Price = price, StockQuantity = 10,
            CategoryId = _categoryId, IsEnabled = isEnabled, Condition = ProductCondition.New
        };
        context.Products.Add(product);
        await context.SaveChangesAsync();

        return product.Id;
    }

    private async Task<int> AddVariantAsync(int productId, decimal price, int stock)
    {
        await using var context = NewContext();
        var variant = new ProductVariantEntity { ProductId = productId, Name = $"Opcija {price}", Sku = Guid.NewGuid().ToString("N"), Price = price, StockQuantity = stock };
        context.ProductVariants.Add(variant);
        await context.SaveChangesAsync();

        return variant.Id;
    }

    private async Task<int> AddItemAsync(int productId, int quantity, int? variantId = null, int? userId = null)
    {
        await using var context = NewContext();
        return await new AddCartItemCommandHandler(context, new FakeUser(userId ?? _customerId))
            .Handle(new AddCartItemCommand { ProductId = productId, VariantId = variantId, Quantity = quantity }, CancellationToken.None);
    }

    private async Task UpdateItemAsync(int id, int quantity, bool saved, int? userId = null)
    {
        await using var context = NewContext();
        await new UpdateCartItemCommandHandler(context, new FakeUser(userId ?? _customerId))
            .Handle(new UpdateCartItemCommand { Id = id, Quantity = quantity, IsSavedForLater = saved }, CancellationToken.None);
    }

    private async Task<GetCartQueryDto> GetCartAsync(int? userId = null)
    {
        await using var context = NewContext();
        return await new GetCartQueryHandler(context, new FakeUser(userId ?? _customerId), _clock).Handle(new GetCartQuery(), CancellationToken.None);
    }

    [Fact]
    public async Task Add_SameProductTwice_IsOneItemWithSummedQuantity()
    {
        // Arrange
        await AddUsersAndCategoryAsync();
        var productId = await AddProductAsync();

        // Act
        var first = await AddItemAsync(productId, 2);
        var second = await AddItemAsync(productId, 3);

        // Assert
        Assert.Equal(first, second);
        Assert.Equal(5, Assert.Single((await GetCartAsync()).Items).Quantity);
        Assert.Empty((await GetCartAsync(_otherCustomerId)).Items);
        await using var context = NewContext();
        Assert.Single(await context.Carts.ToListAsync());
    }

    [Fact]
    public async Task Add_SavedProduct_ComesBackWithTheNewQuantity()
    {
        // Arrange
        await AddUsersAndCategoryAsync();
        var productId = await AddProductAsync();
        var itemId = await AddItemAsync(productId, 4);
        await UpdateItemAsync(itemId, 4, saved: true);

        // Act
        await AddItemAsync(productId, 1);

        // Assert
        var cart = await GetCartAsync();
        Assert.Equal(1, Assert.Single(cart.Items).Quantity);
        Assert.Empty(cart.SavedItems);
    }

    [Fact]
    public async Task Add_MoreThanTheStockTogetherWithTheCart_ThrowsBusinessRule()
    {
        // Arrange: 10 in stock, 8 already in the cart
        await AddUsersAndCategoryAsync();
        var productId = await AddProductAsync();
        await AddItemAsync(productId, 8);

        // Act
        var ex = await Assert.ThrowsAsync<MarketBusinessRuleException>(() => AddItemAsync(productId, 3));

        // Assert
        Assert.Equal("cart.product.insufficientStock", ex.Code);
        Assert.Equal(8, (await GetCartAsync()).Items[0].Quantity);
    }

    [Fact]
    public async Task Add_DisabledProductOrMissingOption_ThrowsBusinessRule()
    {
        // Arrange
        await AddUsersAndCategoryAsync();
        var disabledId = await AddProductAsync(isEnabled: false);
        var withOptionsId = await AddProductAsync();
        await AddVariantAsync(withOptionsId, 120m, stock: 3);
        var otherProductId = await AddProductAsync();
        var foreignVariantId = await AddVariantAsync(otherProductId, 150m, stock: 3);

        // Act
        var disabled = await Assert.ThrowsAsync<MarketBusinessRuleException>(() => AddItemAsync(disabledId, 1));
        var noOption = await Assert.ThrowsAsync<MarketBusinessRuleException>(() => AddItemAsync(withOptionsId, 1));
        await Assert.ThrowsAsync<MarketNotFoundException>(() => AddItemAsync(withOptionsId, 1, foreignVariantId));
        await Assert.ThrowsAsync<MarketNotFoundException>(() => AddItemAsync(99999, 1));

        // Assert
        Assert.Equal("cart.product.disabled", disabled.Code);
        Assert.Equal("cart.variant.required", noOption.Code);
    }

    [Fact]
    public async Task Add_TwoOptionsOfOneProduct_AreTwoItemsWithTheirOwnPriceAndStock()
    {
        // Arrange
        await AddUsersAndCategoryAsync();
        var productId = await AddProductAsync();
        var smallId = await AddVariantAsync(productId, 120m, stock: 3);
        var bigId = await AddVariantAsync(productId, 150m, stock: 5);

        // Act
        var smallItemId = await AddItemAsync(productId, 3, smallId);
        await AddItemAsync(productId, 1, bigId);
        var ex = await Assert.ThrowsAsync<MarketBusinessRuleException>(() => AddItemAsync(productId, 1, smallId));
        var update = await Assert.ThrowsAsync<MarketBusinessRuleException>(() => UpdateItemAsync(smallItemId, 5, saved: false));

        // Assert: 3 × 120 + 150
        var cart = await GetCartAsync();
        Assert.Equal([120m, 150m], cart.Items.Select(x => x.UnitPrice));
        Assert.Equal(510m, cart.TotalAmount);
        Assert.Equal("cart.product.insufficientStock", ex.Code);
        Assert.Contains("(Opcija 120) (dostupno: 3, traženo ukupno: 4)", ex.Message); // which option is missing
        Assert.Contains("(Opcija 120) (dostupno: 3, traženo: 5)", update.Message);
    }

    [Fact]
    public async Task Add_MoreThanMaxItems_ThrowsBusinessRule()
    {
        // Arrange: a full cart
        await AddUsersAndCategoryAsync();
        for (var i = 0; i < CartEntity.Constraints.MaxItems; i++)
            await AddItemAsync(await AddProductAsync(), 1);
        var oneMoreId = await AddProductAsync();

        // Act
        var ex = await Assert.ThrowsAsync<MarketBusinessRuleException>(() => AddItemAsync(oneMoreId, 1));

        // Assert
        Assert.Equal("cart.maxItems", ex.Code);
    }

    [Fact]
    public async Task Get_TotalUsesDiscount_AndSkipsSavedAndUnavailableItems()
    {
        // Arrange: 3 × 99.99 with 15 %, one saved item and two items that became unavailable
        await AddUsersAndCategoryAsync();
        var productId = await AddProductAsync(99.99m);
        var savedId = await AddProductAsync();
        var disabledLaterId = await AddProductAsync();
        var lowStockLaterId = await AddProductAsync();
        await AddItemAsync(productId, 3);
        await UpdateItemAsync(await AddItemAsync(savedId, 1), 1, saved: true);
        await AddItemAsync(disabledLaterId, 1);
        await AddItemAsync(lowStockLaterId, 5);
        await using (var context = NewContext())
        {
            context.Discounts.Add(new DiscountEntity { Name = "Akcija", Percent = 15, ProductId = productId, IsActive = true, StartsAtUtc = _clock.GetUtcNow().UtcDateTime.AddDays(-1) });
            (await context.Products.SingleAsync(x => x.Id == disabledLaterId)).IsEnabled = false;
            (await context.Products.SingleAsync(x => x.Id == lowStockLaterId)).StockQuantity = 2;
            await context.SaveChangesAsync();
        }

        // Act
        var cart = await GetCartAsync();

        // Assert: 299.97 − 45.00 = 254.97
        Assert.Equal([true, false, false], cart.Items.Select(x => x.IsAvailable));
        Assert.Equal(0.15m, cart.Items[0].DiscountPercent);
        Assert.Equal(254.97m, cart.Items[0].Total);
        Assert.Equal(254.97m, cart.TotalAmount);
        Assert.Equal(2, cart.Items[2].AvailableStock);
        Assert.Equal(savedId, Assert.Single(cart.SavedItems).ProductId);
    }

    [Fact]
    public async Task Update_SavingIsAlwaysAllowed_ButReturningChecksTheProduct()
    {
        // Arrange: the product is disabled after it was added
        await AddUsersAndCategoryAsync();
        var productId = await AddProductAsync();
        var itemId = await AddItemAsync(productId, 2);
        var tooMany = await Assert.ThrowsAsync<MarketBusinessRuleException>(() => UpdateItemAsync(itemId, 11, saved: false));
        await using (var context = NewContext())
        {
            (await context.Products.SingleAsync(x => x.Id == productId)).IsEnabled = false;
            await context.SaveChangesAsync();
        }

        // Act
        await UpdateItemAsync(itemId, 2, saved: true);
        var comeBack = await Assert.ThrowsAsync<MarketBusinessRuleException>(() => UpdateItemAsync(itemId, 2, saved: false));

        // Assert
        Assert.Equal("cart.product.insufficientStock", tooMany.Code);
        Assert.Equal("cart.product.disabled", comeBack.Code);
        Assert.Single((await GetCartAsync()).SavedItems);
    }

    [Fact]
    public async Task UpdateAndRemove_ItemOfAnotherUser_IsNotFound()
    {
        // Arrange
        await AddUsersAndCategoryAsync();
        var itemId = await AddItemAsync(await AddProductAsync(), 2);
        await using var context = NewContext();
        var remove = new RemoveCartItemCommand { Id = itemId };

        // Act + Assert
        await Assert.ThrowsAsync<MarketNotFoundException>(() => UpdateItemAsync(itemId, 1, saved: false, _otherCustomerId));
        await Assert.ThrowsAsync<MarketNotFoundException>(() =>
            new RemoveCartItemCommandHandler(context, new FakeUser(_otherCustomerId)).Handle(remove, CancellationToken.None));
        await new RemoveCartItemCommandHandler(context, new FakeUser(_customerId)).Handle(remove, CancellationToken.None);
        Assert.Empty((await GetCartAsync()).Items);
    }

    [Fact]
    public async Task CreateOrder_RemovesOnlyTheOrderedItemsOfThatCustomer()
    {
        // Arrange
        await AddUsersAndCategoryAsync();
        var orderedId = await AddProductAsync();
        var notOrderedId = await AddProductAsync();
        var savedId = await AddProductAsync();
        await AddItemAsync(orderedId, 2);
        await AddItemAsync(notOrderedId, 1);
        await UpdateItemAsync(await AddItemAsync(savedId, 1), 1, saved: true);
        await AddItemAsync(orderedId, 1, userId: _otherCustomerId);

        // Act: the saved product is ordered too, but it was not ordered from the cart
        await using (var context = NewContext())
        {
            await new CreateOrderCommandHandler(context, new FakeUser(_customerId), _clock, new CurrencyConverter(context, _clock)).Handle(new CreateOrderCommand
            {
                DeliveryMethod = DeliveryMethodType.StorePickup,
                PaymentMethod = PaymentMethodType.Card, CurrencyCode = "BAM",
                Items =
                [
                    new CreateOrderCommandItem { ProductId = orderedId, Quantity = 2 },
                    new CreateOrderCommandItem { ProductId = savedId, Quantity = 1 }
                ]
            }, CancellationToken.None);
        }

        // Assert
        var cart = await GetCartAsync();
        Assert.Equal(notOrderedId, Assert.Single(cart.Items).ProductId);
        Assert.Equal(savedId, Assert.Single(cart.SavedItems).ProductId);
        Assert.Single((await GetCartAsync(_otherCustomerId)).Items);
    }

    [Fact]
    public async Task DeleteProductOrOption_RemovesItFromAllCarts()
    {
        // Arrange
        await AddUsersAndCategoryAsync();
        var productId = await AddProductAsync();
        var withOptionsId = await AddProductAsync();
        var variantId = await AddVariantAsync(withOptionsId, 120m, stock: 3);
        await AddItemAsync(productId, 1);
        await AddItemAsync(withOptionsId, 1, variantId);
        await AddItemAsync(productId, 1, userId: _otherCustomerId);
        await using var context = NewContext();
        (await context.ProductVariants.SingleAsync()).StockQuantity = 0; // an option with stock cannot be deleted
        await context.SaveChangesAsync();

        // Act
        await new DeleteProductCommandHandler(context, new FakeUser(_customerId, isAdmin: true))
            .Handle(new DeleteProductCommand { Id = productId }, CancellationToken.None);
        await new DeleteProductVariantCommandHandler(context)
            .Handle(new DeleteProductVariantCommand { ProductId = withOptionsId, Id = variantId }, CancellationToken.None);

        // Assert
        await using var assertContext = NewContext();
        Assert.Empty(await assertContext.CartItems.ToListAsync());
    }

    [Theory]
    [InlineData(0, false)]
    [InlineData(1, true)]
    [InlineData(999, true)]
    [InlineData(1000, false)]
    public void Validators_Quantity(int quantity, bool isValid)
    {
        // Act
        var add = new AddCartItemCommandValidator().Validate(new AddCartItemCommand { ProductId = 1, Quantity = quantity });
        var update = new UpdateCartItemCommandValidator().Validate(new UpdateCartItemCommand { Id = 1, Quantity = quantity, IsSavedForLater = false });
        var withoutSaved = new UpdateCartItemCommandValidator().Validate(new UpdateCartItemCommand { Id = 1, Quantity = quantity });

        // Assert
        Assert.Equal(isValid, add.IsValid);
        Assert.Equal(isValid, update.IsValid);
        Assert.False(withoutSaved.IsValid);
    }

    private sealed class FakeUser(int userId, bool isAdmin = false) : IAppCurrentUser
    {
        public int? UserId => userId;
        public string? Email => null;
        public bool IsAuthenticated => true;
        public bool IsAdmin => isAdmin;
        public bool IsManager => false;
        public bool IsEmployee => false;
    }
}
