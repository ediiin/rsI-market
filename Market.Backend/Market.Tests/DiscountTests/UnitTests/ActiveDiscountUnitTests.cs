using Market.Application.Abstractions;
using Market.Application.Modules.Catalog.CatalogHome.Queries.GetCatalogHome;
using Market.Application.Modules.Catalog.Favorites.Queries.List;
using Market.Application.Modules.Catalog.Products.Queries.GetById;
using Market.Application.Modules.Catalog.Products.Queries.List;
using Market.Application.Modules.Sales.Orders.Commands.Create;
using Market.Application.Modules.Sales.Orders.Commands.Update;
using Market.Domain.Entities.Catalog;
using Market.Domain.Entities.Sales;
using Market.Infrastructure.Common;
using Microsoft.Extensions.Time.Testing;

namespace Market.Tests.DiscountTests.UnitTests;

/// <summary>
/// Which discount applies to a product. The product list, the product details, the home page, the
/// favorites and a new order must always give the same answer, so every rule is checked on all of them.
/// </summary>
public class ActiveDiscountUnitTests
{
    private static readonly DateTime Now = new(2026, 12, 15, 12, 0, 0, DateTimeKind.Utc);

    private readonly FakeTimeProvider _clock = new(new DateTimeOffset(Now));

    private DatabaseContext GetInMemoryDbContext()
    {
        var options = new DbContextOptionsBuilder<DatabaseContext>()
            .UseInMemoryDatabase(Guid.NewGuid().ToString()) // Each test gets a new database
            .Options;

        var context = new DatabaseContext(options, _clock);
        context.Database.EnsureCreated(); // currencies and the EUR rate from StaticDataSeeder

        return context;
    }

    private static async Task<ProductEntity> AddProductAsync(DatabaseContext context, ProductCategoryEntity category, string sku = "SKU-1")
    {
        var product = new ProductEntity { Name = sku, Sku = sku, Price = 100m, StockQuantity = 50, Category = category, IsEnabled = true };
        context.Products.Add(product);
        context.UserProductFavorites.Add(new UserProductFavoriteEntity { UserId = 1, Product = product, FavoritedAt = Now });
        await context.SaveChangesAsync();

        return product;
    }

    private static async Task<DiscountEntity> AddDiscountAsync(
        DatabaseContext context, int percent, int? productId = null, int? categoryId = null,
        DateTime? startsAtUtc = null, DateTime? endsAtUtc = null, bool isActive = true)
    {
        var discount = new DiscountEntity
        {
            Name = "Akcija", Percent = percent, ProductId = productId, CategoryId = categoryId,
            StartsAtUtc = startsAtUtc ?? Now.AddDays(-1), EndsAtUtc = endsAtUtc, IsActive = isActive
        };
        context.Discounts.Add(discount);
        await context.SaveChangesAsync();

        return discount;
    }

    private Task<int> CreateOrderAsync(DatabaseContext context, int productId, decimal quantity = 1m)
    {
        return new CreateOrderCommandHandler(context, new FakeCurrentUser(), _clock, new CurrencyConverter(context, _clock)).Handle(new CreateOrderCommand
        {
            PaymentMethod = PaymentMethodType.Card, CurrencyCode = "BAM",
            Items = [new CreateOrderCommandItem { ProductId = productId, Quantity = quantity }]
        }, CancellationToken.None);
    }

    private async Task AssertDiscountAsync(DatabaseContext context, int productId, decimal? expectedPercent)
    {
        var expectedPrice = 100m * (1 - (expectedPercent ?? 0m));

        var list = await new ListProductsQueryHandler(context, new FakeCurrentUser(), _clock)
            .Handle(new ListProductsQuery(), CancellationToken.None);
        var inList = list.Items.Single(x => x.Id == productId);
        Assert.Equal(expectedPercent, inList.DiscountPercent);
        Assert.Equal(expectedPrice, inList.FinalPrice);

        var details = await new GetProductByIdQueryHandler(context, new FakeCurrentUser(), _clock)
            .Handle(new GetProductByIdQuery { Id = productId }, CancellationToken.None);
        Assert.Equal(expectedPercent, details.DiscountPercent);
        Assert.Equal(expectedPrice, details.FinalPrice);

        var home = await new GetCatalogHomeQueryHandler(context, _clock)
            .Handle(new GetCatalogHomeQuery(), CancellationToken.None);
        var onHomePage = home.NewestProducts.Single(x => x.Id == productId);
        Assert.Equal(expectedPercent, onHomePage.DiscountPercent);
        Assert.Equal(expectedPrice, onHomePage.FinalPrice);

        var favorites = await new ListFavoritesQueryHandler(context, new FakeCurrentUser(), _clock)
            .Handle(new ListFavoritesQuery(), CancellationToken.None);
        var inFavorites = favorites.Items.Single(x => x.ProductId == productId);
        Assert.Equal(expectedPercent, inFavorites.DiscountPercent);
        Assert.Equal(expectedPrice, inFavorites.FinalPrice);

        var orderId = await CreateOrderAsync(context, productId);
        var item = await context.OrderItems.AsNoTracking().SingleAsync(x => x.OrderId == orderId);
        Assert.Equal(expectedPercent, item.DiscountPercent);
        Assert.Equal(expectedPrice, item.Total);
    }

    [Fact]
    public async Task WithoutDiscount_PercentIsNull()
    {
        await using var context = GetInMemoryDbContext();
        var product = await AddProductAsync(context, new ProductCategoryEntity { Name = "Glavna", IsEnabled = true });

        await AssertDiscountAsync(context, product.Id, null);
    }

    [Fact]
    public async Task DiscountsOfTheProductItsCategoriesAndTheShop_BiggestWins()
    {
        // Arrange
        await using var context = GetInMemoryDbContext();
        var main = new ProductCategoryEntity { Name = "Glavna", IsEnabled = true };
        var sub = new ProductCategoryEntity { Name = "Podkategorija", IsEnabled = true, ParentCategory = main };
        var product = await AddProductAsync(context, sub);

        // Act + Assert: every next discount is bigger, so it must replace the previous one
        await AddDiscountAsync(context, 5); // whole shop
        await AssertDiscountAsync(context, product.Id, 0.05m);

        await AddDiscountAsync(context, 10, categoryId: main.Id);
        await AssertDiscountAsync(context, product.Id, 0.10m);

        await AddDiscountAsync(context, 15, categoryId: sub.Id);
        await AssertDiscountAsync(context, product.Id, 0.15m);

        await AddDiscountAsync(context, 20, productId: product.Id);
        await AssertDiscountAsync(context, product.Id, 0.20m);
    }

    [Fact]
    public async Task DiscountOfAnotherProductOrCategory_DoesNotApply()
    {
        // Arrange: the product is in a main category, so its ParentCategoryId is null
        await using var context = GetInMemoryDbContext();
        var main = new ProductCategoryEntity { Name = "Glavna", IsEnabled = true };
        var sub = new ProductCategoryEntity { Name = "Podkategorija", IsEnabled = true, ParentCategory = main };
        var product = await AddProductAsync(context, main);
        var other = await AddProductAsync(context, sub, "SKU-2");

        // Act: the first discount has CategoryId null, which must not match the missing parent
        await AddDiscountAsync(context, 50, productId: other.Id);
        await AddDiscountAsync(context, 60, categoryId: sub.Id);

        // Assert
        await AssertDiscountAsync(context, product.Id, null);
    }

    [Theory]
    [InlineData(0, 60, true, true)]     // starts exactly now
    [InlineData(1, 60, true, false)]    // starts in a minute
    [InlineData(-60, 1, true, true)]    // ends in a minute
    [InlineData(-60, 0, true, false)]   // ends exactly now
    [InlineData(-60, 60, false, false)] // switched off
    public async Task OnlySwitchedOnDiscountInsideItsPeriod_Applies(int startMinutes, int endMinutes, bool isActive, bool expected)
    {
        // Arrange
        await using var context = GetInMemoryDbContext();
        var product = await AddProductAsync(context, new ProductCategoryEntity { Name = "Glavna", IsEnabled = true });
        await AddDiscountAsync(context, 25, startsAtUtc: Now.AddMinutes(startMinutes), endsAtUtc: Now.AddMinutes(endMinutes), isActive: isActive);

        // Act + Assert
        await AssertDiscountAsync(context, product.Id, expected ? 0.25m : null);
    }

    [Fact]
    public async Task Details_DiscountAlsoAppliesToThePriceOfAVariant()
    {
        // Arrange
        await using var context = GetInMemoryDbContext();
        var product = await AddProductAsync(context, new ProductCategoryEntity { Name = "Glavna", IsEnabled = true });
        context.ProductVariants.Add(new ProductVariantEntity { ProductId = product.Id, Name = "512 GB", Sku = "V-1", Price = 19.99m });
        await AddDiscountAsync(context, 15);

        // Act
        var details = await new GetProductByIdQueryHandler(context, new FakeCurrentUser(), _clock)
            .Handle(new GetProductByIdQuery { Id = product.Id }, CancellationToken.None);

        // Assert: 15 % of 19.99 is 2.9985, rounded to 3.00
        Assert.Equal(16.99m, Assert.Single(details.Variants).FinalPrice);
    }

    [Fact]
    public async Task Order_KeepsItsDiscount_UntilTheDraftIsUpdated()
    {
        // Arrange
        await using var context = GetInMemoryDbContext();
        var product = await AddProductAsync(context, new ProductCategoryEntity { Name = "Glavna", IsEnabled = true });
        var discount = await AddDiscountAsync(context, 10);
        var orderId = await CreateOrderAsync(context, product.Id, quantity: 2m);

        // Act: the discount ends, then the customer changes the draft order
        discount.IsActive = false;
        await context.SaveChangesAsync();
        var before = await context.OrderItems.AsNoTracking().SingleAsync(x => x.OrderId == orderId);

        await new UpdateOrderCommandHandler(context, new FakeCurrentUser(), _clock, new CurrencyConverter(context, _clock)).Handle(new UpdateOrderCommand
        {
            Id = orderId,
            Items = [new UpdateOrderCommandItem { Id = before.Id, ProductId = product.Id, Quantity = 2m }]
        }, CancellationToken.None);
        var after = await context.OrderItems.AsNoTracking().SingleAsync(x => x.OrderId == orderId);

        // Assert
        Assert.Equal(0.10m, before.DiscountPercent);
        Assert.Equal(20m, before.DiscountAmount);
        Assert.Equal(180m, before.Total);
        Assert.Null(after.DiscountPercent);
        Assert.Null(after.DiscountAmount);
        Assert.Equal(200m, after.Total);
        Assert.Equal(200m, (await context.Orders.AsNoTracking().SingleAsync(x => x.Id == orderId)).TotalAmount);
    }

    private sealed class FakeCurrentUser : IAppCurrentUser
    {
        public int? UserId => 1;
        public string? Email => null;
        public bool IsAuthenticated => true;
        public bool IsAdmin => false;
        public bool IsManager => false;
        public bool IsEmployee => false;
    }
}
