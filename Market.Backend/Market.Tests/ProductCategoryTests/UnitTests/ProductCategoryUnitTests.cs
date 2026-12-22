using Market.Application.Modules.Catalog.ProductCategories.Commands.Create;
using Market.Application.Modules.Catalog.ProductCategories.Queries.List;

namespace Market.Tests.ProductCategoryTests.UnitTests;

public class ProductCategoryUnitTests
{
    private DatabaseContext GetInMemoryDbContext()
    {
        var options = new DbContextOptionsBuilder<DatabaseContext>()
            .UseInMemoryDatabase(Guid.NewGuid().ToString())// Each test gets a new database
            .Options;

        var fakeClock = new Microsoft.Extensions.Time.Testing.FakeTimeProvider();

        return new DatabaseContext(options, fakeClock);
    }

    [Fact]
    public async Task Handle_ShouldAddNewCategory()
    {
        // Arrange
        using var context = GetInMemoryDbContext(); // dispose
        var handler = new CreateProductCategoryCommandHandler(context);
        var command = new CreateProductCategoryCommand { Name = "Test Category" };

        // Act
        var resultId = await handler.Handle(command, CancellationToken.None);

        // Assert
        var category = await context.ProductCategories.FindAsync(resultId);
        Assert.NotNull(category);
        Assert.Equal("Test Category", category!.Name);
        // (Optional) if using UTC:
        // Assert.True(category.CreatedAt > DateTime.MinValue);
    }

    [Theory]
    [InlineData("  miš ")]
    [InlineData("MIŠ")]
    public async Task List_SearchIgnoresSpacesAroundTheTextAndLetterCase(string search)
    {
        // Arrange
        using var context = GetInMemoryDbContext();
        var create = new CreateProductCategoryCommandHandler(context);
        await create.Handle(new CreateProductCategoryCommand { Name = "Gaming miševi" }, CancellationToken.None);
        await create.Handle(new CreateProductCategoryCommand { Name = "Tastature" }, CancellationToken.None);

        // Act
        var result = await new ListProductCategoriesQueryHandler(context)
            .Handle(new ListProductCategoriesQuery { Search = search }, CancellationToken.None);

        // Assert
        Assert.Equal("Gaming miševi", Assert.Single(result.Items).Name);
    }
}