using Market.Application.Abstractions;
using Market.Application.Common.Exceptions;
using Market.Application.Modules.Catalog.Discounts.Commands.Create;
using Market.Application.Modules.Catalog.Discounts.Commands.Delete;
using Market.Application.Modules.Catalog.Discounts.Commands.Update;
using Market.Application.Modules.Catalog.ProductCategories.Commands.Delete;
using Market.Application.Modules.Catalog.Products.Commands.Delete;
using Market.Domain.Entities.Catalog;
using Microsoft.Extensions.Time.Testing;

namespace Market.Tests.DiscountTests.UnitTests;

/// <summary>
/// Discount rules: a discount is for an existing product, an existing category or the whole shop,
/// and deleting a product or category deletes only its own discounts.
/// </summary>
public class DiscountUnitTests
{
    private static readonly DateTime Start = new(2026, 12, 20, 0, 0, 0, DateTimeKind.Utc);
    private static readonly DateTime End = new(2026, 12, 31, 0, 0, 0, DateTimeKind.Utc);

    private static DatabaseContext GetInMemoryDbContext()
    {
        var options = new DbContextOptionsBuilder<DatabaseContext>()
            .UseInMemoryDatabase(Guid.NewGuid().ToString()) // Each test gets a new database
            .Options;

        return new DatabaseContext(options, new FakeTimeProvider());
    }

    private static async Task<ProductCategoryEntity> AddCategoryAsync(DatabaseContext context, string name)
    {
        var category = new ProductCategoryEntity { Name = name, IsEnabled = true };
        context.ProductCategories.Add(category);
        await context.SaveChangesAsync();

        return category;
    }

    private static async Task<ProductEntity> AddProductAsync(DatabaseContext context)
    {
        var category = await AddCategoryAsync(context, "Kategorija proizvoda");
        var product = new ProductEntity { Name = "Proizvod", Sku = "SKU-1", Price = 10m, CategoryId = category.Id, IsEnabled = true };
        context.Products.Add(product);
        await context.SaveChangesAsync();

        return product;
    }

    private static async Task<DiscountEntity> AddDiscountAsync(
        DatabaseContext context, string name, int? productId = null, int? categoryId = null)
    {
        var discount = new DiscountEntity
        {
            Name = name,
            Percent = 10,
            ProductId = productId,
            CategoryId = categoryId,
            StartsAtUtc = Start,
            EndsAtUtc = End
        };
        context.Discounts.Add(discount);
        await context.SaveChangesAsync();

        return discount;
    }

    [Fact]
    public async Task Create_WithoutProductAndCategory_IsSavedForWholeShop()
    {
        // Arrange
        await using var context = GetInMemoryDbContext();
        var handler = new CreateDiscountCommandHandler(context);

        // Act
        var id = await handler.Handle(
            new CreateDiscountCommand { Name = " Zimska akcija ", Percent = 15, StartsAtUtc = Start }, CancellationToken.None);

        // Assert
        var saved = await context.Discounts.AsNoTracking().SingleAsync(x => x.Id == id);
        Assert.Equal("Zimska akcija", saved.Name);
        Assert.Equal(15, saved.Percent);
        Assert.Null(saved.ProductId);
        Assert.Null(saved.CategoryId);
        Assert.Null(saved.EndsAtUtc);
        Assert.True(saved.IsActive);
    }

    [Fact]
    public async Task Create_MissingProduct_ThrowsNotFound()
    {
        // Arrange
        await using var context = GetInMemoryDbContext();
        var handler = new CreateDiscountCommandHandler(context);

        // Act + Assert
        await Assert.ThrowsAsync<MarketNotFoundException>(() => handler.Handle(
            new CreateDiscountCommand { Name = "Akcija", Percent = 15, ProductId = 999, StartsAtUtc = Start }, CancellationToken.None));
    }

    [Fact]
    public async Task Create_MissingCategory_ThrowsNotFoundWithCategoryId()
    {
        // Arrange
        await using var context = GetInMemoryDbContext();
        var handler = new CreateDiscountCommandHandler(context);

        // Act
        var ex = await Assert.ThrowsAsync<MarketNotFoundException>(() => handler.Handle(
            new CreateDiscountCommand { Name = "Akcija", Percent = 15, CategoryId = 999, StartsAtUtc = Start }, CancellationToken.None));

        // Assert: the message names the category id, not the (empty) product id
        Assert.Contains("999", ex.Message);
    }

    [Fact]
    public async Task Update_ChangesEveryField()
    {
        // Arrange
        await using var context = GetInMemoryDbContext();
        var product = await AddProductAsync(context);
        var category = await AddCategoryAsync(context, "Periferija");
        var discount = await AddDiscountAsync(context, "Stara akcija", productId: product.Id);
        var handler = new UpdateDiscountCommandHandler(context);

        // Act
        await handler.Handle(new UpdateDiscountCommand
        {
            Id = discount.Id,
            Name = " Nova akcija ",
            Percent = 25,
            ProductId = null,
            CategoryId = category.Id,
            StartsAtUtc = Start.AddDays(1),
            EndsAtUtc = End.AddDays(1),
            IsActive = false
        }, CancellationToken.None);

        // Assert: AsNoTracking reads the stored values, not the entity that is still in memory
        var saved = await context.Discounts.AsNoTracking().SingleAsync(x => x.Id == discount.Id);
        Assert.Equal("Nova akcija", saved.Name);
        Assert.Equal(25, saved.Percent);
        Assert.Null(saved.ProductId);
        Assert.Equal(category.Id, saved.CategoryId);
        Assert.Equal(Start.AddDays(1), saved.StartsAtUtc);
        Assert.Equal(End.AddDays(1), saved.EndsAtUtc);
        Assert.False(saved.IsActive);
    }

    [Fact]
    public async Task Update_MissingDiscount_ThrowsNotFound()
    {
        // Arrange
        await using var context = GetInMemoryDbContext();
        var handler = new UpdateDiscountCommandHandler(context);

        // Act + Assert
        await Assert.ThrowsAsync<MarketNotFoundException>(() => handler.Handle(
            new UpdateDiscountCommand { Id = 999, Name = "Akcija", Percent = 15, StartsAtUtc = Start, IsActive = true }, CancellationToken.None));
    }

    [Fact]
    public async Task Delete_IsSoftDelete()
    {
        // Arrange
        await using var context = GetInMemoryDbContext();
        var discount = await AddDiscountAsync(context, "Akcija");
        var handler = new DeleteDiscountCommandHandler(context);

        // Act
        await handler.Handle(new DeleteDiscountCommand { Id = discount.Id }, CancellationToken.None);

        // Assert: hidden by the global filter, but the row is still in the table
        Assert.False(await context.Discounts.AnyAsync());
        Assert.True((await context.Discounts.IgnoreQueryFilters().SingleAsync()).IsDeleted);
    }

    [Fact]
    public async Task DeleteProduct_DeletesOnlyItsOwnDiscounts()
    {
        // Arrange
        await using var context = GetInMemoryDbContext();
        var product = await AddProductAsync(context);
        await AddDiscountAsync(context, "Za proizvod", productId: product.Id);
        await AddDiscountAsync(context, "Za cijelu prodavnicu");
        var handler = new DeleteProductCommandHandler(context, new FakeAdmin());

        // Act
        await handler.Handle(new DeleteProductCommand { Id = product.Id }, CancellationToken.None);

        // Assert
        Assert.Equal("Za cijelu prodavnicu", (await context.Discounts.SingleAsync()).Name);
    }

    [Fact]
    public async Task DeleteCategory_DeletesOnlyItsOwnDiscounts()
    {
        // Arrange
        await using var context = GetInMemoryDbContext();
        var category = await AddCategoryAsync(context, "Prazna kategorija");
        await AddDiscountAsync(context, "Za kategoriju", categoryId: category.Id);
        await AddDiscountAsync(context, "Za cijelu prodavnicu");
        var handler = new DeleteProductCategoryCommandHandler(context, new FakeAdmin());

        // Act
        await handler.Handle(new DeleteProductCategoryCommand { Id = category.Id }, CancellationToken.None);

        // Assert
        Assert.Equal("Za cijelu prodavnicu", (await context.Discounts.SingleAsync()).Name);
    }

    [Theory]
    [InlineData(0, false)]
    [InlineData(1, true)]
    [InlineData(90, true)]
    [InlineData(91, false)]
    public void Validators_Percent_MustBeBetween1And90(int percent, bool isValid)
    {
        // Arrange
        var create = new CreateDiscountCommand { Name = "Akcija", Percent = percent, StartsAtUtc = Start };
        var update = new UpdateDiscountCommand { Id = 1, Name = "Akcija", Percent = percent, StartsAtUtc = Start, IsActive = true };

        // Act + Assert
        Assert.Equal(isValid, new CreateDiscountCommandValidator().Validate(create).IsValid);
        Assert.Equal(isValid, new UpdateDiscountCommandValidator().Validate(update).IsValid);
    }

    [Fact]
    public void Validators_ProductAndCategoryTogether_IsInvalid()
    {
        // Arrange
        var create = new CreateDiscountCommand { Name = "Akcija", Percent = 10, ProductId = 1, CategoryId = 1, StartsAtUtc = Start };
        var update = new UpdateDiscountCommand { Id = 1, Name = "Akcija", Percent = 10, ProductId = 1, CategoryId = 1, StartsAtUtc = Start, IsActive = true };

        // Act + Assert
        Assert.Contains(new CreateDiscountCommandValidator().Validate(create).Errors, e => e.PropertyName == "CategoryId");
        Assert.Contains(new UpdateDiscountCommandValidator().Validate(update).Errors, e => e.PropertyName == "CategoryId");
    }

    [Fact]
    public void Validators_EndNotAfterStart_IsInvalid()
    {
        // Arrange: the same moment is not "after"
        var create = new CreateDiscountCommand { Name = "Akcija", Percent = 10, StartsAtUtc = Start, EndsAtUtc = Start };
        var update = new UpdateDiscountCommand { Id = 1, Name = "Akcija", Percent = 10, StartsAtUtc = Start, EndsAtUtc = Start, IsActive = true };

        // Act + Assert
        Assert.Contains(new CreateDiscountCommandValidator().Validate(create).Errors, e => e.PropertyName == "EndsAtUtc");
        Assert.Contains(new UpdateDiscountCommandValidator().Validate(update).Errors, e => e.PropertyName == "EndsAtUtc");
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
