using Market.Application.Abstractions;
using Market.Application.Common.Exceptions;
using Market.Application.Modules.Catalog.ProductCategories.Commands.Create;
using Market.Application.Modules.Catalog.ProductCategories.Commands.Delete;
using Market.Application.Modules.Catalog.ProductCategories.Commands.Status.Disable;
using Market.Application.Modules.Catalog.ProductCategories.Commands.Status.Enable;
using Market.Application.Modules.Catalog.ProductCategories.Commands.Update;
using Market.Domain.Entities.Buyback;
using Market.Domain.Entities.Catalog;
using Microsoft.Extensions.Time.Testing;

namespace Market.Tests.ProductCategoryTests.UnitTests;

/// <summary>
/// Subcategory rules: only two levels, and a main category and its subcategories stay consistent
/// when they are deleted, disabled or enabled.
/// </summary>
public class ProductSubcategoryUnitTests
{
    private static DatabaseContext GetInMemoryDbContext()
    {
        var options = new DbContextOptionsBuilder<DatabaseContext>()
            .UseInMemoryDatabase(Guid.NewGuid().ToString()) // Each test gets a new database
            .Options;

        return new DatabaseContext(options, new FakeTimeProvider());
    }

    /// <summary>
    /// "Komponente" (main) with "RAM" (subcategory), both enabled.
    /// </summary>
    private static async Task<(ProductCategoryEntity Main, ProductCategoryEntity Sub)> AddMainWithSubAsync(DatabaseContext context)
    {
        var main = new ProductCategoryEntity { Name = "Komponente", IsEnabled = true };
        context.ProductCategories.Add(main);
        await context.SaveChangesAsync();

        var sub = new ProductCategoryEntity { Name = "RAM", ParentCategoryId = main.Id, IsEnabled = true };
        context.ProductCategories.Add(sub);
        await context.SaveChangesAsync();

        return (main, sub);
    }

    [Fact]
    public async Task Create_UnderSubcategory_ThrowsBusinessRule()
    {
        // Arrange
        await using var context = GetInMemoryDbContext();
        var (_, sub) = await AddMainWithSubAsync(context);
        var handler = new CreateProductCategoryCommandHandler(context);

        // Act: "RAM" → "DDR5" would be a third level
        var ex = await Assert.ThrowsAsync<MarketBusinessRuleException>(() => handler.Handle(
            new CreateProductCategoryCommand { Name = "DDR5", ParentCategoryId = sub.Id }, CancellationToken.None));

        // Assert
        Assert.Equal("category.parent.isSubcategory", ex.Code);
    }

    [Fact]
    public async Task Update_MainCategoryWithSubcategories_CannotGetParent()
    {
        // Arrange
        await using var context = GetInMemoryDbContext();
        var (main, _) = await AddMainWithSubAsync(context);
        var other = new ProductCategoryEntity { Name = "Periferija", IsEnabled = true };
        context.ProductCategories.Add(other);
        await context.SaveChangesAsync();
        var handler = new UpdateProductCategoryCommandHandler(context);

        // Act: moving "Komponente" (with RAM) under "Periferija" would push RAM to a third level
        var ex = await Assert.ThrowsAsync<MarketBusinessRuleException>(() => handler.Handle(
            new UpdateProductCategoryCommand { Id = main.Id, Name = main.Name, IsEnabled = true, ParentCategoryId = other.Id },
            CancellationToken.None));

        // Assert
        Assert.Equal("category.parent.hasSubcategories", ex.Code);
    }

    [Fact]
    public async Task Disable_MainWithActiveSubcategory_ThrowsBusinessRule()
    {
        // Arrange
        await using var context = GetInMemoryDbContext();
        var (main, _) = await AddMainWithSubAsync(context);
        var handler = new DisableProductCategoryCommandHandler(context);

        // Act
        var ex = await Assert.ThrowsAsync<MarketBusinessRuleException>(() => handler.Handle(
            new DisableProductCategoryCommand { Id = main.Id }, CancellationToken.None));

        // Assert
        Assert.Equal("category.disable.blocked.activeSubcategories", ex.Code);
        Assert.True(main.IsEnabled);
    }

    [Fact]
    public async Task Enable_SubcategoryUnderDisabledParent_ThrowsBusinessRule()
    {
        // Arrange
        await using var context = GetInMemoryDbContext();
        var (main, sub) = await AddMainWithSubAsync(context);
        sub.IsEnabled = false;
        main.IsEnabled = false;
        await context.SaveChangesAsync();
        var handler = new EnableProductCategoryCommandHandler(context);

        // Act
        var ex = await Assert.ThrowsAsync<MarketBusinessRuleException>(() => handler.Handle(
            new EnableProductCategoryCommand { Id = sub.Id }, CancellationToken.None));

        // Assert
        Assert.Equal("category.enable.blocked.parentDisabled", ex.Code);
        Assert.False(sub.IsEnabled);
    }

    [Fact]
    public async Task Delete_MainWithSubcategories_ThrowsConflict()
    {
        // Arrange
        await using var context = GetInMemoryDbContext();
        var (main, _) = await AddMainWithSubAsync(context);
        var handler = new DeleteProductCategoryCommandHandler(context, new FakeAdmin());

        // Act + Assert
        await Assert.ThrowsAsync<MarketConflictException>(() => handler.Handle(
            new DeleteProductCategoryCommand { Id = main.Id }, CancellationToken.None));
        Assert.False(main.IsDeleted);
    }

    [Fact]
    public async Task Delete_CategoryWithBuybackRequest_ThrowsConflict()
    {
        // Arrange
        await using var context = GetInMemoryDbContext();
        var category = new ProductCategoryEntity { Name = "Konzole", IsEnabled = true };
        context.BuybackRequests.Add(new BuybackRequestEntity
        {
            ReferenceNumber = "BUY-TEST", MarketUserId = 1, ProductCategory = category, DeviceName = "PlayStation 5",
            Description = "Ispravno", CustomerConditionGrade = 4, Status = BuybackStatus.Submitted
        });
        await context.SaveChangesAsync();
        var handler = new DeleteProductCategoryCommandHandler(context, new FakeAdmin());

        // Act + Assert
        await Assert.ThrowsAsync<MarketConflictException>(() => handler.Handle(
            new DeleteProductCategoryCommand { Id = category.Id }, CancellationToken.None));
        Assert.False(category.IsDeleted);
    }

    [Fact]
    public void UpdateValidator_CategoryAsItsOwnParent_IsInvalid()
    {
        // Arrange
        var validator = new UpdateProductCategoryCommandValidator();
        var command = new UpdateProductCategoryCommand { Id = 5, Name = "RAM", IsEnabled = true, ParentCategoryId = 5 };

        // Act
        var result = validator.Validate(command);

        // Assert
        Assert.Contains(result.Errors, e => e.PropertyName == "ParentCategoryId");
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
