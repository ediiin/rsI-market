using Market.Application.Common.Exceptions;
using Market.Application.Modules.Catalog.ProductSpecifications.Commands.Create;
using Market.Application.Modules.Catalog.ProductSpecifications.Commands.Delete;
using Market.Application.Modules.Catalog.ProductSpecifications.Commands.Update;
using Market.Domain.Entities.Catalog;
using Microsoft.Extensions.Time.Testing;

namespace Market.Tests.ProductTests.UnitTests;

/// <summary>
/// Product specification rules: a name appears once per product (case-insensitive), at most
/// MaxSpecificationsPerProduct specifications, and a specification is changed only through its own product.
/// </summary>
public class ProductSpecificationUnitTests
{
    private static DatabaseContext GetInMemoryDbContext()
    {
        var options = new DbContextOptionsBuilder<DatabaseContext>()
            .UseInMemoryDatabase(Guid.NewGuid().ToString()) // Each test gets a new database
            .Options;

        return new DatabaseContext(options, new FakeTimeProvider());
    }

    private static async Task<ProductEntity> AddProductAsync(DatabaseContext context, string sku = "SKU-1")
    {
        var category = new ProductCategoryEntity { Name = $"Kategorija {sku}", IsEnabled = true };
        context.ProductCategories.Add(category);
        await context.SaveChangesAsync();

        var product = new ProductEntity { Name = $"Proizvod {sku}", Sku = sku, Price = 10m, CategoryId = category.Id, IsEnabled = true };
        context.Products.Add(product);
        await context.SaveChangesAsync();

        return product;
    }

    private static async Task<ProductSpecificationEntity> AddSpecificationAsync(DatabaseContext context, ProductEntity product, string name, string value)
    {
        var specification = new ProductSpecificationEntity { ProductId = product.Id, Name = name, Value = value };
        context.ProductSpecifications.Add(specification);
        await context.SaveChangesAsync();

        return specification;
    }

    [Fact]
    public async Task Create_ValidSpecification_IsSavedTrimmed()
    {
        // Arrange
        await using var context = GetInMemoryDbContext();
        var product = await AddProductAsync(context);
        var handler = new CreateProductSpecificationCommandHandler(context);

        // Act
        var id = await handler.Handle(
            new CreateProductSpecificationCommand { ProductId = product.Id, Name = " Kapacitet ", Value = " 32 GB " }, CancellationToken.None);

        // Assert
        var saved = await context.ProductSpecifications.SingleAsync(x => x.Id == id);
        Assert.Equal(product.Id, saved.ProductId);
        Assert.Equal("Kapacitet", saved.Name);
        Assert.Equal("32 GB", saved.Value);
    }

    [Fact]
    public async Task Create_DuplicateNameInDifferentCase_ThrowsBusinessRule()
    {
        // Arrange
        await using var context = GetInMemoryDbContext();
        var product = await AddProductAsync(context);
        await AddSpecificationAsync(context, product, "Kapacitet", "32 GB");
        var handler = new CreateProductSpecificationCommandHandler(context);

        // Act
        var ex = await Assert.ThrowsAsync<MarketBusinessRuleException>(() => handler.Handle(
            new CreateProductSpecificationCommand { ProductId = product.Id, Name = "KAPACITET", Value = "16 GB" }, CancellationToken.None));

        // Assert
        Assert.Equal("product.specification.duplicateName", ex.Code);
    }

    [Fact]
    public async Task Create_SameNameOnAnotherProduct_IsAllowed()
    {
        // Arrange
        await using var context = GetInMemoryDbContext();
        var product = await AddProductAsync(context, "SKU-1");
        var otherProduct = await AddProductAsync(context, "SKU-2");
        await AddSpecificationAsync(context, product, "Kapacitet", "32 GB");
        var handler = new CreateProductSpecificationCommandHandler(context);

        // Act
        await handler.Handle(
            new CreateProductSpecificationCommand { ProductId = otherProduct.Id, Name = "Kapacitet", Value = "2 TB" }, CancellationToken.None);

        // Assert
        Assert.Equal(2, await context.ProductSpecifications.CountAsync(x => x.Name == "Kapacitet"));
    }

    [Fact]
    public async Task Create_WhenLimitReached_ThrowsBusinessRule()
    {
        // Arrange: the product already has the maximum number of specifications
        await using var context = GetInMemoryDbContext();
        var product = await AddProductAsync(context);
        for (var i = 0; i < ProductSpecificationEntity.Constraints.MaxSpecificationsPerProduct; i++)
            await AddSpecificationAsync(context, product, $"Naziv {i}", "x");
        var handler = new CreateProductSpecificationCommandHandler(context);

        // Act
        var ex = await Assert.ThrowsAsync<MarketBusinessRuleException>(() => handler.Handle(
            new CreateProductSpecificationCommand { ProductId = product.Id, Name = "Jedan previše", Value = "x" }, CancellationToken.None));

        // Assert
        Assert.Equal("product.specifications.limit", ex.Code);
    }

    [Fact]
    public async Task Update_OnlyValue_KeepsNameWithoutDuplicateError()
    {
        // Arrange
        await using var context = GetInMemoryDbContext();
        var product = await AddProductAsync(context);
        var specification = await AddSpecificationAsync(context, product, "Kapacitet", "32 GB");
        var handler = new UpdateProductSpecificationCommandHandler(context);

        // Act: the same name must not count as a duplicate of itself
        await handler.Handle(
            new UpdateProductSpecificationCommand { Id = specification.Id, ProductId = product.Id, Name = "Kapacitet", Value = "64 GB" }, CancellationToken.None);

        // Assert
        Assert.Equal("64 GB", specification.Value);
    }

    [Fact]
    public async Task Update_NameOfAnotherSpecification_ThrowsBusinessRule()
    {
        // Arrange
        await using var context = GetInMemoryDbContext();
        var product = await AddProductAsync(context);
        await AddSpecificationAsync(context, product, "Kapacitet", "32 GB");
        var speed = await AddSpecificationAsync(context, product, "Brzina", "6000 MT/s");
        var handler = new UpdateProductSpecificationCommandHandler(context);

        // Act
        var ex = await Assert.ThrowsAsync<MarketBusinessRuleException>(() => handler.Handle(
            new UpdateProductSpecificationCommand { Id = speed.Id, ProductId = product.Id, Name = "kapacitet", Value = "x" }, CancellationToken.None));

        // Assert
        Assert.Equal("product.specification.duplicateName", ex.Code);
    }

    [Fact]
    public async Task Delete_SpecificationOfAnotherProduct_ThrowsNotFound()
    {
        // Arrange
        await using var context = GetInMemoryDbContext();
        var product = await AddProductAsync(context, "SKU-1");
        var otherProduct = await AddProductAsync(context, "SKU-2");
        var specification = await AddSpecificationAsync(context, product, "Kapacitet", "32 GB");
        var handler = new DeleteProductSpecificationCommandHandler(context);

        // Act + Assert: the specification exists, but not on this product
        await Assert.ThrowsAsync<MarketNotFoundException>(() => handler.Handle(
            new DeleteProductSpecificationCommand { Id = specification.Id, ProductId = otherProduct.Id }, CancellationToken.None));
        Assert.True(await context.ProductSpecifications.AnyAsync(x => x.Id == specification.Id));
    }

    [Fact]
    public void Validator_EmptyNameAndTooLongValue_IsInvalid()
    {
        // Arrange
        var command = new CreateProductSpecificationCommand
        {
            ProductId = 1,
            Name = " ",
            Value = new string('x', ProductSpecificationEntity.Constraints.ValueMaxLength + 1)
        };

        // Act
        var result = new CreateProductSpecificationCommandValidator().Validate(command);

        // Assert
        Assert.Contains(result.Errors, e => e.PropertyName == "Name");
        Assert.Contains(result.Errors, e => e.PropertyName == "Value");
    }
}
