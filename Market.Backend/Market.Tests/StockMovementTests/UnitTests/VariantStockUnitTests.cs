using Market.Application.Abstractions;
using Market.Application.Common.Exceptions;
using Market.Application.Modules.Catalog.ProductVariants.Commands.Delete;
using Market.Application.Modules.Catalog.StockMovements.Commands.Create;
using Market.Domain.Entities.Catalog;
using Microsoft.Extensions.Time.Testing;

namespace Market.Tests.StockMovementTests.UnitTests;

/// <summary>
/// Stock per option: the option and the product total change together, and the total is never
/// lower than the sum of the options.
/// </summary>
public class VariantStockUnitTests
{
    private static DatabaseContext GetInMemoryDbContext()
    {
        var options = new DbContextOptionsBuilder<DatabaseContext>()
            .UseInMemoryDatabase(Guid.NewGuid().ToString()) // Each test gets a new database
            .Options;

        return new DatabaseContext(options, new FakeTimeProvider());
    }

    /// <summary>Adds an option, together with its product (total stock = productStock).</summary>
    private static async Task<ProductVariantEntity> AddVariantAsync(DatabaseContext context, string sku, int productStock, int variantStock)
    {
        var category = new ProductCategoryEntity { Name = $"Kategorija {sku}", IsEnabled = true };
        var product = new ProductEntity
        {
            Name = $"Proizvod {sku}", Sku = sku, Price = 10m, StockQuantity = productStock, Category = category, IsEnabled = true
        };
        var variant = new ProductVariantEntity { Product = product, Name = "Crna", Sku = $"V-{sku}", Price = 10m, StockQuantity = variantStock };
        context.ProductVariants.Add(variant);
        await context.SaveChangesAsync();

        return variant;
    }

    private static Task<int> MoveAsync(DatabaseContext context, int productId, int? variantId, int quantity)
    {
        return new CreateStockMovementCommandHandler(context, new FakeCurrentUser()).Handle(new CreateStockMovementCommand
        {
            ProductId = productId, VariantId = variantId, Type = StockMovementType.Correction, Quantity = quantity, Note = "Inventura"
        }, CancellationToken.None);
    }

    [Theory]
    [InlineData(5, 15, 25)]
    [InlineData(-10, 0, 10)] // down to exactly 0
    public async Task WithVariant_ChangesVariantAndProductTotal(int quantity, int expectedVariantStock, int expectedTotal)
    {
        // Arrange
        await using var context = GetInMemoryDbContext();
        var variant = await AddVariantAsync(context, "A", productStock: 20, variantStock: 10);

        // Act
        var id = await MoveAsync(context, variant.ProductId, variant.Id, quantity);

        // Assert
        var movement = await context.StockMovements.SingleAsync(x => x.Id == id);
        Assert.Equal(variant.Id, movement.ProductVariantId);
        Assert.Equal(expectedTotal, movement.StockAfter);
        Assert.Equal(expectedVariantStock, (await context.ProductVariants.AsNoTracking().SingleAsync()).StockQuantity);
        Assert.Equal(expectedTotal, (await context.Products.AsNoTracking().SingleAsync()).StockQuantity);
    }

    [Theory]
    [InlineData(true, -11, "product.variant.stock.negative")] // the option has 10, although the product has 20
    [InlineData(false, 1, "product.stock.variantRequired")]   // nobody knows which option arrived
    [InlineData(false, -11, "product.stock.assigned")]        // only 10 pieces are unassigned
    public async Task BrokenRule_ThrowsBusinessRule_AndNothingIsSaved(bool withVariant, int quantity, string expectedCode)
    {
        // Arrange
        await using var context = GetInMemoryDbContext();
        var variant = await AddVariantAsync(context, "A", productStock: 20, variantStock: 10);

        // Act
        var ex = await Assert.ThrowsAsync<MarketBusinessRuleException>(
            () => MoveAsync(context, variant.ProductId, withVariant ? variant.Id : null, quantity));
        await context.SaveChangesAsync(); // would save a change that the handler made before the check

        // Assert
        Assert.Equal(expectedCode, ex.Code);
        Assert.Equal(10, (await context.ProductVariants.AsNoTracking().SingleAsync()).StockQuantity);
        Assert.Equal(20, (await context.Products.AsNoTracking().SingleAsync()).StockQuantity);
        Assert.Empty(context.StockMovements);
    }

    [Fact]
    public async Task WithoutVariant_RemovesUnassignedStock()
    {
        // Arrange
        await using var context = GetInMemoryDbContext();
        var variant = await AddVariantAsync(context, "A", productStock: 20, variantStock: 10);

        // Act
        await MoveAsync(context, variant.ProductId, null, -10);

        // Assert
        Assert.Null((await context.StockMovements.SingleAsync()).ProductVariantId);
        Assert.Equal(10, (await context.Products.AsNoTracking().SingleAsync()).StockQuantity);
        Assert.Equal(10, (await context.ProductVariants.AsNoTracking().SingleAsync()).StockQuantity);
    }

    [Fact]
    public async Task VariantOfAnotherProduct_ThrowsNotFound()
    {
        // Arrange
        await using var context = GetInMemoryDbContext();
        var first = await AddVariantAsync(context, "A", productStock: 5, variantStock: 5);
        var second = await AddVariantAsync(context, "B", productStock: 5, variantStock: 5);

        // Act + Assert
        await Assert.ThrowsAsync<MarketNotFoundException>(() => MoveAsync(context, second.ProductId, first.Id, 1));
    }

    [Fact]
    public async Task DeleteVariant_WithStock_ThrowsBusinessRule_AndWithoutStockIsDeleted()
    {
        // Arrange
        await using var context = GetInMemoryDbContext();
        var variant = await AddVariantAsync(context, "A", productStock: 3, variantStock: 3);
        var handler = new DeleteProductVariantCommandHandler(context);
        var command = new DeleteProductVariantCommand { Id = variant.Id, ProductId = variant.ProductId };

        // Act
        var ex = await Assert.ThrowsAsync<MarketBusinessRuleException>(() => handler.Handle(command, CancellationToken.None));
        await MoveAsync(context, variant.ProductId, variant.Id, -3);
        await handler.Handle(command, CancellationToken.None);

        // Assert
        Assert.Equal("product.variant.hasStock", ex.Code);
        Assert.Empty(context.ProductVariants);
    }

    private sealed class FakeCurrentUser : IAppCurrentUser
    {
        public int? UserId => 7;
        public string? Email => null;
        public bool IsAuthenticated => true;
        public bool IsAdmin => false;
        public bool IsManager => false;
        public bool IsEmployee => true;
    }
}
