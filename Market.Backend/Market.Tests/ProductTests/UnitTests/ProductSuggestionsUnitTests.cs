using Market.Application.Modules.Catalog.Products.Queries.Suggestions;
using Market.Domain.Entities.Catalog;

namespace Market.Tests.ProductTests.UnitTests;

/// <summary>
/// Suggestions under the search box: which products, in which order and how many.
/// </summary>
public class ProductSuggestionsUnitTests
{
    private static DatabaseContext GetInMemoryDbContext()
    {
        var options = new DbContextOptionsBuilder<DatabaseContext>()
            .UseInMemoryDatabase(Guid.NewGuid().ToString()) // Each test gets a new database
            .Options;

        return new DatabaseContext(options, TimeProvider.System);
    }

    private static ProductEntity Product(string name, ProductCategoryEntity category, bool isEnabled = true)
    {
        return new ProductEntity { Name = name, Sku = name, Price = 10m, Category = category, IsEnabled = isEnabled };
    }

    private static async Task<List<string>> SuggestAsync(DatabaseContext context, string term)
    {
        var result = await new ListProductSuggestionsQueryHandler(context)
            .Handle(new ListProductSuggestionsQuery { Term = term }, CancellationToken.None);

        return result.Select(x => x.Name).ToList();
    }

    [Fact]
    public async Task Suggestions_NamesThatStartWithTheTermComeFirst()
    {
        // Arrange
        await using var context = GetInMemoryDbContext();
        var monitors = new ProductCategoryEntity { Name = "Monitori", IsEnabled = true };
        context.Products.AddRange(
            Product("Monitor Samsung Odyssey", monitors),
            Product("Samsung 990 PRO", monitors),
            Product("samsung T7 Shield", monitors),
            Product("Logitech G502", monitors));
        await context.SaveChangesAsync();

        // Act
        var names = await SuggestAsync(context, "  SAMS ");

        // Assert
        Assert.Equal(["Samsung 990 PRO", "samsung T7 Shield", "Monitor Samsung Odyssey"], names);
    }

    [Fact]
    public async Task Suggestions_HiddenProductsAreNotSuggested()
    {
        // Arrange
        await using var context = GetInMemoryDbContext();
        var enabled = new ProductCategoryEntity { Name = "Miševi", IsEnabled = true };
        var disabled = new ProductCategoryEntity { Name = "Stari miševi", IsEnabled = false };
        context.Products.AddRange(
            Product("Mouse A", enabled),
            Product("Mouse B", enabled, isEnabled: false),
            Product("Mouse C", disabled));
        await context.SaveChangesAsync();

        var deleted = await context.Products.SingleAsync(x => x.Name == "Mouse A");
        context.Products.Add(Product("Mouse D", enabled));
        context.Products.Remove(deleted); // soft delete
        await context.SaveChangesAsync();

        // Act
        var names = await SuggestAsync(context, "mouse");

        // Assert
        Assert.Equal(["Mouse D"], names);
    }

    [Fact]
    public async Task Suggestions_AtMostEight_WithCategoryAndImage()
    {
        // Arrange
        await using var context = GetInMemoryDbContext();
        var keyboards = new ProductCategoryEntity { Name = "Tastature", IsEnabled = true };
        for (var i = 1; i <= 10; i++)
            context.Products.Add(Product($"Keychron K{i:00}", keyboards));
        await context.SaveChangesAsync();
        (await context.Products.SingleAsync(x => x.Name == "Keychron K01")).ImageUrl = "/uploads/k01.jpg";
        await context.SaveChangesAsync();

        // Act
        var result = await new ListProductSuggestionsQueryHandler(context)
            .Handle(new ListProductSuggestionsQuery { Term = "keychron" }, CancellationToken.None);

        // Assert
        Assert.Equal(8, result.Count);
        Assert.Equal("Keychron K01", result[0].Name);
        Assert.Equal("Keychron K08", result[^1].Name);
        Assert.Equal("Tastature", result[0].CategoryName);
        Assert.Equal("/uploads/k01.jpg", result[0].ImageUrl);
    }

    [Theory]
    [InlineData("", false)]
    [InlineData("a", false)]
    [InlineData(" a ", false)]
    [InlineData("ab", true)]
    public void Validator_NeedsAtLeastTwoCharacters(string term, bool expected)
    {
        // Act
        var result = new ListProductSuggestionsQueryValidator().Validate(new ListProductSuggestionsQuery { Term = term });

        // Assert
        Assert.Equal(expected, result.IsValid);
    }

    [Fact]
    public void Validator_TooLong_IsInvalid()
    {
        // Act
        var result = new ListProductSuggestionsQueryValidator()
            .Validate(new ListProductSuggestionsQuery { Term = new string('a', ProductEntity.Constraints.NameMaxLength + 1) });

        // Assert
        Assert.False(result.IsValid);
    }
}
