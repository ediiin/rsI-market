using Market.Application.Abstractions;
using Market.Application.Common.Exceptions;
using Market.Application.Modules.Catalog.StockMovements.Commands.Create;
using Market.Domain.Entities.Catalog;
using Microsoft.Extensions.Time.Testing;

namespace Market.Tests.StockMovementTests.UnitTests;

/// <summary>
/// Stock ledger rules: the cached stock and the movement change together, and stock never goes below 0.
/// </summary>
public class StockMovementUnitTests
{
    private readonly CreateStockMovementCommandValidator _validator = new();

    private static DatabaseContext GetInMemoryDbContext()
    {
        var options = new DbContextOptionsBuilder<DatabaseContext>()
            .UseInMemoryDatabase(Guid.NewGuid().ToString()) // Each test gets a new database
            .Options;

        return new DatabaseContext(options, new FakeTimeProvider());
    }

    private static async Task<ProductEntity> AddProductAsync(DatabaseContext context, int stock)
    {
        var category = new ProductCategoryEntity { Name = "Test", IsEnabled = true };
        var product = new ProductEntity { Name = "Test", Sku = "T-1", Price = 10m, StockQuantity = stock, Category = category, IsEnabled = true };

        context.Products.Add(product);
        await context.SaveChangesAsync();
        return product;
    }

    [Fact]
    public async Task Handler_Restock_IncreasesStockAndStoresStockAfter()
    {
        // Arrange
        await using var context = GetInMemoryDbContext();
        var product = await AddProductAsync(context, stock: 5);
        var handler = new CreateStockMovementCommandHandler(context, new FakeCurrentUser(7));

        // Act
        var id = await handler.Handle(new CreateStockMovementCommand
        {
            ProductId = product.Id,
            Type = StockMovementType.Restock,
            Quantity = 3
        }, CancellationToken.None);

        // Assert
        var movement = await context.StockMovements.SingleAsync(x => x.Id == id);
        Assert.Equal(8, product.StockQuantity);
        Assert.Equal(8, movement.StockAfter);
        Assert.Equal(7, movement.CreatedByUserId);
    }

    [Fact]
    public async Task Handler_CorrectionBelowZero_ThrowsBusinessRule_AndStockIsUnchanged()
    {
        // Arrange
        await using var context = GetInMemoryDbContext();
        var product = await AddProductAsync(context, stock: 2);
        var handler = new CreateStockMovementCommandHandler(context, new FakeCurrentUser(7));

        // Act
        var ex = await Assert.ThrowsAsync<MarketBusinessRuleException>(() => handler.Handle(new CreateStockMovementCommand
        {
            ProductId = product.Id,
            Type = StockMovementType.Correction,
            Quantity = -3,
            Note = "Inventura"
        }, CancellationToken.None));

        // Assert
        Assert.Equal("product.stock.negative", ex.Code);
        Assert.Equal(2, product.StockQuantity);
        Assert.Empty(context.StockMovements);
    }

    [Theory]
    [InlineData(StockMovementType.Restock, -1, null, "Quantity")]     // restock must be positive
    [InlineData(StockMovementType.Correction, 0, "Inventura", "Quantity")] // quantity 0
    [InlineData(StockMovementType.Correction, -1, null, "Note")]     // correction needs a reason
    [InlineData(StockMovementType.Sale, -1, null, "Type")]           // sale is created only by orders
    public void Validator_InvalidRequest_HasErrorOnField(StockMovementType type, int quantity, string? note, string field)
    {
        // Arrange
        var command = new CreateStockMovementCommand { ProductId = 1, Type = type, Quantity = quantity, Note = note };

        // Act
        var result = _validator.Validate(command);

        // Assert
        Assert.Contains(result.Errors, e => e.PropertyName == field);
    }

    private sealed class FakeCurrentUser(int userId) : IAppCurrentUser
    {
        public int? UserId => userId;
        public string? Email => null;
        public bool IsAuthenticated => true;
        public bool IsAdmin => false;
        public bool IsManager => false;
        public bool IsEmployee => true;
    }
}
