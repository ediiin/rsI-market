using Market.Application.Abstractions;
using Market.Application.Common.Exceptions;
using Market.Application.Modules.Catalog.Products.Commands.Delete;
using Market.Application.Modules.Catalog.ProductVariants.Commands.Create;
using Market.Application.Modules.Catalog.ProductVariants.Commands.Delete;
using Market.Application.Modules.Catalog.ProductVariants.Commands.Update;
using Market.Domain.Entities.B2B;
using Market.Domain.Entities.Catalog;
using Microsoft.Extensions.Time.Testing;

namespace Market.Tests.ProductTests.UnitTests;

/// <summary>
/// Product option rules: the name is unique per product, the SKU is unique among all options,
/// at most MaxVariantsPerProduct options, and an option is changed only through its own product.
/// </summary>
public class ProductVariantUnitTests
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
        var product = new ProductEntity { Name = $"Proizvod {sku}", Sku = sku, Price = 10m, Category = category, IsEnabled = true };
        context.Products.Add(product);
        await context.SaveChangesAsync();

        return product;
    }

    private static async Task<ProductVariantEntity> AddVariantAsync(DatabaseContext context, ProductEntity product, string name, string sku)
    {
        var variant = new ProductVariantEntity { ProductId = product.Id, Name = name, Sku = sku, Price = 10m };
        context.ProductVariants.Add(variant);
        await context.SaveChangesAsync();

        return variant;
    }

    [Fact]
    public async Task Create_ValidVariant_IsSavedTrimmed()
    {
        // Arrange
        await using var context = GetInMemoryDbContext();
        var product = await AddProductAsync(context);
        var handler = new CreateProductVariantCommandHandler(context);

        // Act
        var id = await handler.Handle(
            new CreateProductVariantCommand { ProductId = product.Id, Name = " 256 GB ", Sku = " P-256 ", Price = 99m }, CancellationToken.None);

        // Assert
        var saved = await context.ProductVariants.SingleAsync(x => x.Id == id);
        Assert.Equal(product.Id, saved.ProductId);
        Assert.Equal("256 GB", saved.Name);
        Assert.Equal("P-256", saved.Sku);
        Assert.Equal(99m, saved.Price);
        Assert.True(saved.IsEnabled);
    }

    [Fact]
    public async Task Create_DuplicateNameInDifferentCase_ThrowsBusinessRule()
    {
        // Arrange
        await using var context = GetInMemoryDbContext();
        var product = await AddProductAsync(context);
        await AddVariantAsync(context, product, "Crna", "P-1");
        var handler = new CreateProductVariantCommandHandler(context);

        // Act
        var ex = await Assert.ThrowsAsync<MarketBusinessRuleException>(() => handler.Handle(
            new CreateProductVariantCommand { ProductId = product.Id, Name = "CRNA", Sku = "P-2", Price = 10m }, CancellationToken.None));

        // Assert
        Assert.Equal("product.variant.duplicateName", ex.Code);
    }

    [Fact]
    public async Task Create_OnAnotherProduct_SameNameIsAllowed_SameSkuIsNot()
    {
        // Arrange
        await using var context = GetInMemoryDbContext();
        var first = await AddProductAsync(context, "SKU-1");
        var second = await AddProductAsync(context, "SKU-2");
        await AddVariantAsync(context, first, "Crna", "BLACK-1");
        var handler = new CreateProductVariantCommandHandler(context);

        // Act
        await handler.Handle(
            new CreateProductVariantCommand { ProductId = second.Id, Name = "Crna", Sku = "BLACK-2", Price = 10m }, CancellationToken.None);
        var ex = await Assert.ThrowsAsync<MarketBusinessRuleException>(() => handler.Handle(
            new CreateProductVariantCommand { ProductId = second.Id, Name = "Bijela", Sku = "black-1", Price = 10m }, CancellationToken.None));

        // Assert
        Assert.Equal("product.variant.duplicateSku", ex.Code);
        Assert.Equal(2, await context.ProductVariants.CountAsync());
    }

    [Fact]
    public async Task Create_WhenLimitReached_ThrowsBusinessRule()
    {
        // Arrange
        await using var context = GetInMemoryDbContext();
        var product = await AddProductAsync(context);
        for (var i = 1; i <= ProductVariantEntity.Constraints.MaxVariantsPerProduct; i++)
            await AddVariantAsync(context, product, $"Opcija {i}", $"P-{i}");
        var handler = new CreateProductVariantCommandHandler(context);

        // Act
        var ex = await Assert.ThrowsAsync<MarketBusinessRuleException>(() => handler.Handle(
            new CreateProductVariantCommand { ProductId = product.Id, Name = "Viška", Sku = "P-X", Price = 10m }, CancellationToken.None));

        // Assert
        Assert.Equal("product.variants.limit", ex.Code);
    }

    [Fact]
    public async Task Update_SameNameAndSku_ChangesPriceAndIsEnabled()
    {
        // Arrange
        await using var context = GetInMemoryDbContext();
        var product = await AddProductAsync(context);
        var variant = await AddVariantAsync(context, product, "Crna", "P-1");
        var handler = new UpdateProductVariantCommandHandler(context);

        // Act
        await handler.Handle(new UpdateProductVariantCommand
        {
            Id = variant.Id, ProductId = product.Id, Name = "Crna", Sku = "P-1", Price = 25m, IsEnabled = false
        }, CancellationToken.None);

        // Assert
        var saved = await context.ProductVariants.AsNoTracking().SingleAsync();
        Assert.Equal(25m, saved.Price);
        Assert.False(saved.IsEnabled);
    }

    [Theory]
    [InlineData("crna", "P-NEW", "product.variant.duplicateName")]
    [InlineData("Plava", "p-1", "product.variant.duplicateSku")]
    public async Task Update_NameOrSkuOfAnotherVariant_ThrowsBusinessRule(string name, string sku, string expectedCode)
    {
        // Arrange
        await using var context = GetInMemoryDbContext();
        var product = await AddProductAsync(context);
        await AddVariantAsync(context, product, "Crna", "P-1");
        var white = await AddVariantAsync(context, product, "Bijela", "P-2");
        var handler = new UpdateProductVariantCommandHandler(context);

        // Act
        var ex = await Assert.ThrowsAsync<MarketBusinessRuleException>(() => handler.Handle(new UpdateProductVariantCommand
        {
            Id = white.Id, ProductId = product.Id, Name = name, Sku = sku, Price = 10m, IsEnabled = true
        }, CancellationToken.None));

        // Assert
        Assert.Equal(expectedCode, ex.Code);
    }

    [Fact]
    public async Task Delete_VariantOfAnotherProduct_ThrowsNotFound()
    {
        // Arrange
        await using var context = GetInMemoryDbContext();
        var first = await AddProductAsync(context, "SKU-1");
        var second = await AddProductAsync(context, "SKU-2");
        var variant = await AddVariantAsync(context, first, "Crna", "P-1");
        var handler = new DeleteProductVariantCommandHandler(context);

        // Act + Assert
        await Assert.ThrowsAsync<MarketNotFoundException>(() =>
            handler.Handle(new DeleteProductVariantCommand { Id = variant.Id, ProductId = second.Id }, CancellationToken.None));
        Assert.Equal(1, await context.ProductVariants.CountAsync());
    }

    [Fact]
    public async Task DeleteProduct_DeletesItsVariants_SoTheSkuIsFreeAgain()
    {
        // Arrange
        await using var context = GetInMemoryDbContext();
        var deleted = await AddProductAsync(context, "SKU-1");
        var other = await AddProductAsync(context, "SKU-2");
        await AddVariantAsync(context, deleted, "Crna", "P-1");

        // Act
        await new DeleteProductCommandHandler(context, new FakeAdmin())
            .Handle(new DeleteProductCommand { Id = deleted.Id }, CancellationToken.None);
        await new CreateProductVariantCommandHandler(context)
            .Handle(new CreateProductVariantCommand { ProductId = other.Id, Name = "Crna", Sku = "P-1", Price = 10m }, CancellationToken.None);

        // Assert
        Assert.Equal(other.Id, (await context.ProductVariants.SingleAsync()).ProductId);
    }

    [Fact]
    public async Task DeleteVariantOrProduct_UsedInB2BQuote_IsRejected()
    {
        // Arrange
        await using var context = GetInMemoryDbContext();
        var product = await AddProductAsync(context);
        var variant = await AddVariantAsync(context, product, "Crna", "P-1");
        var quote = new B2BQuoteEntity
        {
            ReferenceNumber = "B2B-TEST", MarketUserId = 1, CompanyName = "Firma", CompanyIdNumber = "4200000000009",
            ContactName = "Kontakt", ContactPhone = "061 000 000", Status = B2BQuoteStatus.Submitted
        };
        context.B2BQuoteItems.Add(new B2BQuoteItemEntity
        {
            B2BQuote = quote, ProductId = product.Id, ProductVariantId = variant.Id, RequestedQuantity = 20, UnitPrice = 10m
        });
        await context.SaveChangesAsync();

        // Act
        var variantEx = await Assert.ThrowsAsync<MarketBusinessRuleException>(() => new DeleteProductVariantCommandHandler(context)
            .Handle(new DeleteProductVariantCommand { Id = variant.Id, ProductId = product.Id }, CancellationToken.None));
        await Assert.ThrowsAsync<MarketConflictException>(() => new DeleteProductCommandHandler(context, new FakeAdmin())
            .Handle(new DeleteProductCommand { Id = product.Id }, CancellationToken.None));

        // Assert
        Assert.Equal("product.variant.usedInB2BQuotes", variantEx.Code);
        Assert.False(variant.IsDeleted);
        Assert.False(product.IsDeleted);
    }

    [Fact]
    public void Validators_EmptyNameAndSkuAndNegativePrice_AreInvalid()
    {
        // Act
        var create = new CreateProductVariantCommandValidator().Validate(
            new CreateProductVariantCommand { ProductId = 1, Name = " ", Sku = "", Price = -1m });
        var update = new UpdateProductVariantCommandValidator().Validate(
            new UpdateProductVariantCommand { Id = 1, ProductId = 1, Name = " ", Sku = "", Price = -1m, IsEnabled = true });

        // Assert
        string[] expected = ["Name", "Sku", "Price"];
        Assert.Equal(expected, create.Errors.Select(x => x.PropertyName));
        Assert.Equal(expected, update.Errors.Select(x => x.PropertyName));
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
