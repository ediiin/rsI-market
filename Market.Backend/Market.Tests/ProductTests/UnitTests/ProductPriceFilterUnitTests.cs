using Market.Application.Abstractions;
using Market.Application.Common;
using Market.Application.Modules.Catalog.Products.Queries.List;
using Market.Domain.Entities.Catalog;
using Microsoft.Extensions.Time.Testing;

namespace Market.Tests.ProductTests.UnitTests;

/// <summary>
/// Price filter of the product list: it uses the price with the discount and includes both ends.
/// </summary>
public class ProductPriceFilterUnitTests
{
    private static readonly DateTime Now = new(2026, 12, 27, 12, 0, 0, DateTimeKind.Utc);

    private readonly FakeTimeProvider _clock = new(new DateTimeOffset(Now));

    // One database per test; every context below is a new request to the same database.
    private readonly string _databaseName = Guid.NewGuid().ToString();

    private DatabaseContext NewContext()
    {
        var options = new DbContextOptionsBuilder<DatabaseContext>()
            .UseInMemoryDatabase(_databaseName)
            .Options;

        var context = new DatabaseContext(options, _clock);
        context.Database.EnsureCreated(); // shop settings from StaticDataSeeder

        return context;
    }

    /// <summary>
    /// Miš costs 100 and Tastatura 500, both without a discount. Mikrofon costs 169, but 152.10 with the 10 % discount
    /// of its category. Telefon costs 1899, and its most expensive option 3599.
    /// </summary>
    private async Task AddProductsAsync()
    {
        await using var context = NewContext();
        var gear = new ProductCategoryEntity { Name = "Periferija", IsEnabled = true };
        var audio = new ProductCategoryEntity { Name = "Audio", IsEnabled = true };

        context.Products.AddRange(
            new ProductEntity { Name = "Miš", Sku = "A", Price = 100m, Category = gear, IsEnabled = true },
            new ProductEntity { Name = "Tastatura", Sku = "B", Price = 500m, Category = gear, IsEnabled = true },
            new ProductEntity { Name = "Mikrofon", Sku = "C", Price = 169m, Category = audio, IsEnabled = true });

        var phone = new ProductEntity { Name = "Telefon", Sku = "D", Price = 1899m, Category = gear, IsEnabled = true };
        context.ProductVariants.Add(new ProductVariantEntity { Product = phone, Name = "1 TB", Sku = "D-1", Price = 3599m, IsEnabled = true });

        context.Discounts.AddRange(
            new DiscountEntity { Name = "Audio", Percent = 10, Category = audio, StartsAtUtc = Now.AddDays(-1), IsActive = true },
            new DiscountEntity { Name = "Istekao", Percent = 50, StartsAtUtc = Now.AddDays(-9), EndsAtUtc = Now.AddDays(-1), IsActive = true });
        await context.SaveChangesAsync();
    }

    private async Task<PageResult<ListProductsQueryDto>> ListAsync(ListProductsQuery query)
    {
        await using var context = NewContext();
        return await new ListProductsQueryHandler(context, new FakeCurrentUser(), _clock).Handle(query, CancellationToken.None);
    }

    [Theory]
    [InlineData(null, null, "Mikrofon,Miš,Tastatura,Telefon")]
    [InlineData(100.0, 500.0, "Mikrofon,Miš,Tastatura")] // both ends are included
    [InlineData(100.01, 499.99, "Mikrofon")]
    [InlineData(null, 160.0, "Mikrofon,Miš")] // 169 is 152.10 with the discount
    [InlineData(152.10, 152.10, "Mikrofon")]
    [InlineData(152.11, 200.0, "")] // nobody pays 169
    [InlineData(1000.0, null, "Telefon")]
    [InlineData(3000.0, 4000.0, "")] // the price of an option does not count
    public async Task List_FiltersByThePriceWithTheDiscount(double? min, double? max, string expected)
    {
        // Arrange
        await AddProductsAsync();

        // Act
        var result = await ListAsync(new ListProductsQuery { MinPrice = (decimal?)min, MaxPrice = (decimal?)max });

        // Assert
        Assert.Equal(expected, string.Join(",", result.Items.Select(x => x.Name).Order(StringComparer.Ordinal)));
        Assert.All(result.Items, x => Assert.InRange(x.FinalPrice, (decimal)(min ?? 0), (decimal)(max ?? 9999)));
    }

    [Fact]
    public async Task List_WorksWithOtherFiltersAndPages()
    {
        // Arrange
        await AddProductsAsync();

        // Act
        var searched = await ListAsync(new ListProductsQuery { Search = "mi", MinPrice = 120m });
        var secondPage = await ListAsync(new ListProductsQuery { MaxPrice = 500m, Paging = new PageRequest { Page = 2, PageSize = 2 } });

        // Assert
        Assert.Equal("Mikrofon", Assert.Single(searched.Items).Name);
        Assert.Equal((3, 2, 1), (secondPage.TotalItems, secondPage.TotalPages, secondPage.Items.Count));
    }

    [Theory]
    [InlineData(null, null, null)]
    [InlineData(0, 1_000_000, null)]
    [InlineData(100, 100, null)]
    [InlineData(500, null, null)]
    [InlineData(-1, null, "Cijena ne može biti negativna.")]
    [InlineData(null, -1, "Cijena ne može biti negativna.")]
    [InlineData(1_000_001, null, "Cijena može biti najviše 1000000 KM.")]
    [InlineData(null, 1_000_001, "Cijena može biti najviše 1000000 KM.")]
    [InlineData(500, 100, "Najniža cijena ne može biti veća od najviše.")]
    public void Validator_ChecksTheRange(int? min, int? max, string? expectedMessage)
    {
        // Act
        var result = new ListProductsQueryValidator().Validate(new ListProductsQuery { MinPrice = min, MaxPrice = max });

        // Assert
        Assert.Equal(expectedMessage, result.Errors.SingleOrDefault()?.ErrorMessage);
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
