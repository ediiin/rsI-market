using Market.Application.Abstractions;
using Market.Application.Common.Exceptions;
using Market.Application.Modules.Catalog.Products.Commands.Delete;
using Market.Application.Modules.Catalog.Products.Queries.List;
using Market.Application.Modules.Catalog.ProductVariantAttributes.Commands.Create;
using Market.Application.Modules.Catalog.ProductVariantAttributes.Commands.Delete;
using Market.Application.Modules.Catalog.ProductVariantAttributes.Commands.Update;
using Market.Application.Modules.Catalog.ProductVariantAttributes.Queries.List;
using Market.Application.Modules.Catalog.ProductVariants.Commands.Delete;
using Market.Domain.Entities.Catalog;
using Microsoft.Extensions.Time.Testing;

namespace Market.Tests.ProductTests.UnitTests;

/// <summary>
/// Rules of option attributes (name once per option, limit, only through its own option)
/// and the product filter that uses them.
/// </summary>
public class ProductVariantAttributeUnitTests
{
    private static DatabaseContext GetInMemoryDbContext()
    {
        var options = new DbContextOptionsBuilder<DatabaseContext>()
            .UseInMemoryDatabase(Guid.NewGuid().ToString()) // Each test gets a new database
            .Options;

        var context = new DatabaseContext(options, new FakeTimeProvider());
        context.Database.EnsureCreated(); // shop settings from StaticDataSeeder, the product list needs them

        return context;
    }

    /// <summary>Adds a product (in its own category) with one option.</summary>
    private static async Task<ProductVariantEntity> AddVariantAsync(DatabaseContext context, string sku, bool isEnabled = true)
    {
        var category = new ProductCategoryEntity { Name = $"Kategorija {sku}", IsEnabled = true };
        var product = new ProductEntity { Name = $"Proizvod {sku}", Sku = sku, Price = 10m, Category = category, IsEnabled = true };
        var variant = new ProductVariantEntity { Product = product, Name = "Opcija", Sku = $"V-{sku}", Price = 10m, IsEnabled = isEnabled };
        context.ProductVariants.Add(variant);
        await context.SaveChangesAsync();

        return variant;
    }

    private static async Task<ProductVariantAttributeEntity> AddAttributeAsync(
        DatabaseContext context, ProductVariantEntity variant, string name, string value)
    {
        var attribute = new ProductVariantAttributeEntity { ProductVariantId = variant.Id, Name = name, Value = value };
        context.ProductVariantAttributes.Add(attribute);
        await context.SaveChangesAsync();

        return attribute;
    }

    [Fact]
    public async Task Create_ValidAttribute_IsSavedTrimmed()
    {
        // Arrange
        await using var context = GetInMemoryDbContext();
        var variant = await AddVariantAsync(context, "A");
        var handler = new CreateProductVariantAttributeCommandHandler(context);

        // Act
        var id = await handler.Handle(new CreateProductVariantAttributeCommand
        {
            ProductId = variant.ProductId, VariantId = variant.Id, Name = " Boja ", Value = " Crna "
        }, CancellationToken.None);

        // Assert
        var saved = await context.ProductVariantAttributes.SingleAsync(x => x.Id == id);
        Assert.Equal(variant.Id, saved.ProductVariantId);
        Assert.Equal("Boja", saved.Name);
        Assert.Equal("Crna", saved.Value);
    }

    [Fact]
    public async Task Create_VariantOfAnotherProduct_ThrowsNotFound()
    {
        // Arrange
        await using var context = GetInMemoryDbContext();
        var first = await AddVariantAsync(context, "A");
        var second = await AddVariantAsync(context, "B");
        var handler = new CreateProductVariantAttributeCommandHandler(context);

        // Act + Assert
        await Assert.ThrowsAsync<MarketNotFoundException>(() => handler.Handle(new CreateProductVariantAttributeCommand
        {
            ProductId = second.ProductId, VariantId = first.Id, Name = "Boja", Value = "Crna"
        }, CancellationToken.None));
    }

    [Fact]
    public async Task Create_SameName_IsRejectedOnTheSameVariant_ButAllowedOnAnother()
    {
        // Arrange
        await using var context = GetInMemoryDbContext();
        var first = await AddVariantAsync(context, "A");
        var second = await AddVariantAsync(context, "B");
        await AddAttributeAsync(context, first, "Boja", "Crna");
        var handler = new CreateProductVariantAttributeCommandHandler(context);

        // Act
        await handler.Handle(new CreateProductVariantAttributeCommand
        {
            ProductId = second.ProductId, VariantId = second.Id, Name = "Boja", Value = "Crna"
        }, CancellationToken.None);
        var ex = await Assert.ThrowsAsync<MarketBusinessRuleException>(() => handler.Handle(new CreateProductVariantAttributeCommand
        {
            ProductId = first.ProductId, VariantId = first.Id, Name = "BOJA", Value = "Bijela"
        }, CancellationToken.None));

        // Assert
        Assert.Equal("product.variant.attribute.duplicateName", ex.Code);
        Assert.Equal(2, await context.ProductVariantAttributes.CountAsync());
    }

    [Fact]
    public async Task Create_WhenLimitReached_ThrowsBusinessRule()
    {
        // Arrange
        await using var context = GetInMemoryDbContext();
        var variant = await AddVariantAsync(context, "A");
        for (var i = 1; i <= ProductVariantAttributeEntity.Constraints.MaxAttributesPerVariant; i++)
            await AddAttributeAsync(context, variant, $"Atribut {i}", "x");
        var handler = new CreateProductVariantAttributeCommandHandler(context);

        // Act
        var ex = await Assert.ThrowsAsync<MarketBusinessRuleException>(() => handler.Handle(new CreateProductVariantAttributeCommand
        {
            ProductId = variant.ProductId, VariantId = variant.Id, Name = "Viška", Value = "x"
        }, CancellationToken.None));

        // Assert
        Assert.Equal("product.variant.attributes.limit", ex.Code);
    }

    [Fact]
    public async Task Update_SameNameNewValue_IsSaved_ButNameOfAnotherAttributeIsNot()
    {
        // Arrange
        await using var context = GetInMemoryDbContext();
        var variant = await AddVariantAsync(context, "A");
        var color = await AddAttributeAsync(context, variant, "Boja", "Crna");
        await AddAttributeAsync(context, variant, "Memorija", "256 GB");
        var handler = new UpdateProductVariantAttributeCommandHandler(context);

        // Act
        await handler.Handle(new UpdateProductVariantAttributeCommand
        {
            Id = color.Id, ProductId = variant.ProductId, VariantId = variant.Id, Name = "Boja", Value = "Bijela"
        }, CancellationToken.None);
        var ex = await Assert.ThrowsAsync<MarketBusinessRuleException>(() => handler.Handle(new UpdateProductVariantAttributeCommand
        {
            Id = color.Id, ProductId = variant.ProductId, VariantId = variant.Id, Name = "memorija", Value = "x"
        }, CancellationToken.None));

        // Assert
        Assert.Equal("product.variant.attribute.duplicateName", ex.Code);
        Assert.Equal("Bijela", (await context.ProductVariantAttributes.AsNoTracking().SingleAsync(x => x.Id == color.Id)).Value);
    }

    [Fact]
    public async Task Delete_AttributeOfAnotherVariant_ThrowsNotFound()
    {
        // Arrange
        await using var context = GetInMemoryDbContext();
        var first = await AddVariantAsync(context, "A");
        var second = await AddVariantAsync(context, "B");
        var attribute = await AddAttributeAsync(context, first, "Boja", "Crna");
        var handler = new DeleteProductVariantAttributeCommandHandler(context);

        // Act + Assert
        await Assert.ThrowsAsync<MarketNotFoundException>(() => handler.Handle(new DeleteProductVariantAttributeCommand
        {
            Id = attribute.Id, ProductId = second.ProductId, VariantId = second.Id
        }, CancellationToken.None));
        Assert.Equal(1, await context.ProductVariantAttributes.CountAsync());
    }

    [Fact]
    public async Task DeleteVariantOrProduct_DeletesOnlyItsAttributes()
    {
        // Arrange
        await using var context = GetInMemoryDbContext();
        var first = await AddVariantAsync(context, "A");
        var second = await AddVariantAsync(context, "B");
        var third = await AddVariantAsync(context, "C");
        foreach (var variant in new[] { first, second, third })
            await AddAttributeAsync(context, variant, "Boja", "Crna");

        // Act
        await new DeleteProductVariantCommandHandler(context).Handle(
            new DeleteProductVariantCommand { Id = first.Id, ProductId = first.ProductId }, CancellationToken.None);
        await new DeleteProductCommandHandler(context, new FakeCurrentUser(true)).Handle(
            new DeleteProductCommand { Id = second.ProductId }, CancellationToken.None);

        // Assert
        Assert.Equal(third.Id, (await context.ProductVariantAttributes.SingleAsync()).ProductVariantId);
    }

    [Theory]
    [InlineData(false, 1)] // a customer cannot choose the disabled option, so it does not count
    [InlineData(true, 2)]
    public async Task ProductFilter_ReturnsProductsWithMatchingVariant(bool isAdmin, int expectedCount)
    {
        // Arrange
        await using var context = GetInMemoryDbContext();
        await AddAttributeAsync(context, await AddVariantAsync(context, "BLACK"), "Boja", "Crna");
        await AddAttributeAsync(context, await AddVariantAsync(context, "BLACK-OFF", isEnabled: false), "Boja", "Crna");
        await AddAttributeAsync(context, await AddVariantAsync(context, "WHITE"), "Boja", "Bijela");
        var handler = new ListProductsQueryHandler(context, new FakeCurrentUser(isAdmin), TimeProvider.System);

        // Act
        var result = await handler.Handle(
            new ListProductsQuery { AttributeName = " boja ", AttributeValue = "CRNA" }, CancellationToken.None);

        // Assert
        Assert.Equal(expectedCount, result.Items.Count);
        Assert.All(result.Items, x => Assert.StartsWith("BLACK", x.Sku));
    }

    [Fact]
    public async Task ProductFilter_NameAndValueMustBeOnTheSameAttribute()
    {
        // Arrange
        await using var context = GetInMemoryDbContext();
        var variant = await AddVariantAsync(context, "A");
        await AddAttributeAsync(context, variant, "Boja", "Crna");
        await AddAttributeAsync(context, variant, "Okvir", "Bijela");
        var handler = new ListProductsQueryHandler(context, new FakeCurrentUser(false), TimeProvider.System);

        // Act
        var result = await handler.Handle(
            new ListProductsQuery { AttributeName = "Boja", AttributeValue = "Bijela" }, CancellationToken.None);

        // Assert
        Assert.Empty(result.Items);
    }

    [Fact]
    public async Task List_ReturnsEachPairOnce_AndOnlyEnabledVariantsForCustomer()
    {
        // Arrange
        await using var context = GetInMemoryDbContext();
        var first = await AddVariantAsync(context, "A");
        await AddAttributeAsync(context, first, "Memorija", "512 GB");
        await AddAttributeAsync(context, first, "Boja", "Crna");
        await AddAttributeAsync(context, await AddVariantAsync(context, "B"), "Boja", "Crna");
        await AddAttributeAsync(context, await AddVariantAsync(context, "C", isEnabled: false), "Boja", "Plava");
        var categoryId = (await context.Products.SingleAsync(x => x.Id == first.ProductId)).CategoryId;

        // Act
        var customer = await new ListProductVariantAttributesQueryHandler(context, new FakeCurrentUser(false))
            .Handle(new ListProductVariantAttributesQuery(), CancellationToken.None);
        var admin = await new ListProductVariantAttributesQueryHandler(context, new FakeCurrentUser(true))
            .Handle(new ListProductVariantAttributesQuery(), CancellationToken.None);
        var missingCategory = await new ListProductVariantAttributesQueryHandler(context, new FakeCurrentUser(false))
            .Handle(new ListProductVariantAttributesQuery { CategoryId = categoryId + 100 }, CancellationToken.None);

        // Assert
        Assert.Equal(["Boja=Crna", "Memorija=512 GB"], customer.Items.Select(x => $"{x.Name}={x.Value}"));
        Assert.Equal(3, admin.Items.Count);
        Assert.Empty(missingCategory.Items);
    }

    [Theory]
    [InlineData(null, null, true)]
    [InlineData("Boja", "Crna", true)]
    [InlineData("Boja", null, false)]
    [InlineData(null, "Crna", false)]
    public void ProductFilterValidator_NeedsBothNameAndValue(string? name, string? value, bool expected)
    {
        var result = new ListProductsQueryValidator().Validate(new ListProductsQuery { AttributeName = name, AttributeValue = value });

        Assert.Equal(expected, result.IsValid);
    }

    [Fact]
    public void Validators_EmptyNameAndTooLongValue_AreInvalid()
    {
        // Arrange
        var longValue = new string('x', ProductVariantAttributeEntity.Constraints.ValueMaxLength + 1);

        // Act
        var create = new CreateProductVariantAttributeCommandValidator().Validate(
            new CreateProductVariantAttributeCommand { ProductId = 1, VariantId = 1, Name = " ", Value = longValue });
        var update = new UpdateProductVariantAttributeCommandValidator().Validate(
            new UpdateProductVariantAttributeCommand { Id = 1, ProductId = 1, VariantId = 1, Name = " ", Value = longValue });

        // Assert
        string[] expected = ["Name", "Value"];
        Assert.Equal(expected, create.Errors.Select(x => x.PropertyName));
        Assert.Equal(expected, update.Errors.Select(x => x.PropertyName));
    }

    private sealed class FakeCurrentUser(bool isAdmin) : IAppCurrentUser
    {
        public int? UserId => 1;
        public string? Email => null;
        public bool IsAuthenticated => true;
        public bool IsAdmin => isAdmin;
        public bool IsManager => false;
        public bool IsEmployee => false;
    }
}
