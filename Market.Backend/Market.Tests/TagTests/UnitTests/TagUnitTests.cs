using Market.Application.Common.Exceptions;
using Market.Application.Modules.Catalog.ProductTags.Commands.Create;
using Market.Application.Modules.Catalog.ProductTags.Commands.Delete;
using Market.Application.Modules.Catalog.Tags.Commands.Create;
using Market.Application.Modules.Catalog.Tags.Commands.Delete;
using Market.Application.Modules.Catalog.Tags.Commands.Update;
using Market.Domain.Entities.Catalog;
using Microsoft.Extensions.Time.Testing;

namespace Market.Tests.TagTests.UnitTests;

/// <summary>
/// Tag rules: a tag name is unique (case-insensitive), a product has the same tag only once and at most
/// MaxTagsPerProduct tags, and deleting a tag removes it from all products.
/// </summary>
public class TagUnitTests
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

    private static async Task<TagEntity> AddTagAsync(DatabaseContext context, string name)
    {
        var tag = new TagEntity { Name = name };
        context.Tags.Add(tag);
        await context.SaveChangesAsync();

        return tag;
    }

    private static async Task AddProductTagAsync(DatabaseContext context, ProductEntity product, TagEntity tag)
    {
        context.ProductTags.Add(new ProductTagEntity { ProductId = product.Id, TagId = tag.Id });
        await context.SaveChangesAsync();
    }

    [Fact]
    public async Task Create_DuplicateNameInDifferentCase_ThrowsConflict()
    {
        // Arrange
        await using var context = GetInMemoryDbContext();
        await AddTagAsync(context, "RGB");
        var handler = new CreateTagCommandHandler(context);

        // Act + Assert
        await Assert.ThrowsAsync<MarketConflictException>(() =>
            handler.Handle(new CreateTagCommand { Name = " rgb " }, CancellationToken.None));
    }

    [Fact]
    public async Task Update_NewName_IsSavedToDatabase()
    {
        // Arrange
        await using var context = GetInMemoryDbContext();
        var tag = await AddTagAsync(context, "RGB");
        var handler = new UpdateTagCommandHandler(context);

        // Act
        await handler.Handle(new UpdateTagCommand { Id = tag.Id, Name = " RGB LED " }, CancellationToken.None);

        // Assert: AsNoTracking reads the stored value, not the entity that is still in memory
        var saved = await context.Tags.AsNoTracking().SingleAsync(x => x.Id == tag.Id);
        Assert.Equal("RGB LED", saved.Name);
    }

    [Fact]
    public async Task Update_OwnNameInDifferentCase_IsAllowed()
    {
        // Arrange
        await using var context = GetInMemoryDbContext();
        var tag = await AddTagAsync(context, "Wireless");
        var handler = new UpdateTagCommandHandler(context);

        // Act: the tag must not count as a duplicate of itself
        await handler.Handle(new UpdateTagCommand { Id = tag.Id, Name = "WIRELESS" }, CancellationToken.None);

        // Assert
        Assert.Equal("WIRELESS", tag.Name);
    }

    [Fact]
    public async Task Update_NameOfAnotherTag_ThrowsConflict()
    {
        // Arrange
        await using var context = GetInMemoryDbContext();
        await AddTagAsync(context, "RGB");
        var wireless = await AddTagAsync(context, "Wireless");
        var handler = new UpdateTagCommandHandler(context);

        // Act + Assert
        await Assert.ThrowsAsync<MarketConflictException>(() =>
            handler.Handle(new UpdateTagCommand { Id = wireless.Id, Name = "rgb" }, CancellationToken.None));
    }

    [Fact]
    public async Task Update_MissingTag_ThrowsNotFound()
    {
        // Arrange
        await using var context = GetInMemoryDbContext();
        var handler = new UpdateTagCommandHandler(context);

        // Act + Assert
        await Assert.ThrowsAsync<MarketNotFoundException>(() =>
            handler.Handle(new UpdateTagCommand { Id = 999, Name = "RGB" }, CancellationToken.None));
    }

    [Fact]
    public async Task Delete_TagInUse_RemovesOnlyItsOwnLinks()
    {
        // Arrange
        await using var context = GetInMemoryDbContext();
        var keyboard = await AddProductAsync(context, "SKU-1");
        var memory = await AddProductAsync(context, "SKU-2");
        var rgb = await AddTagAsync(context, "RGB");
        var wireless = await AddTagAsync(context, "Wireless");
        await AddProductTagAsync(context, keyboard, rgb);
        await AddProductTagAsync(context, keyboard, wireless);
        await AddProductTagAsync(context, memory, rgb);
        var handler = new DeleteTagCommandHandler(context);

        // Act
        await handler.Handle(new DeleteTagCommand { Id = rgb.Id }, CancellationToken.None);

        // Assert
        Assert.Equal("Wireless", (await context.Tags.SingleAsync()).Name);
        Assert.Equal(wireless.Id, (await context.ProductTags.SingleAsync()).TagId);
        Assert.Equal(2, await context.Products.CountAsync());
    }

    [Fact]
    public async Task AddToProduct_SameTagTwice_ThrowsBusinessRule()
    {
        // Arrange
        await using var context = GetInMemoryDbContext();
        var product = await AddProductAsync(context);
        var tag = await AddTagAsync(context, "RGB");
        await AddProductTagAsync(context, product, tag);
        var handler = new CreateProductTagCommandHandler(context);

        // Act
        var ex = await Assert.ThrowsAsync<MarketBusinessRuleException>(() =>
            handler.Handle(new CreateProductTagCommand { ProductId = product.Id, TagId = tag.Id }, CancellationToken.None));

        // Assert
        Assert.Equal("product.tag.duplicate", ex.Code);
    }

    [Fact]
    public async Task AddToProduct_WhenLimitReached_ThrowsBusinessRule()
    {
        // Arrange: the product already has the maximum number of tags
        await using var context = GetInMemoryDbContext();
        var product = await AddProductAsync(context);
        for (var i = 0; i < ProductTagEntity.Constraints.MaxTagsPerProduct; i++)
            await AddProductTagAsync(context, product, await AddTagAsync(context, $"Tag {i}"));
        var oneTooMany = await AddTagAsync(context, "Jedan previše");
        var handler = new CreateProductTagCommandHandler(context);

        // Act
        var ex = await Assert.ThrowsAsync<MarketBusinessRuleException>(() =>
            handler.Handle(new CreateProductTagCommand { ProductId = product.Id, TagId = oneTooMany.Id }, CancellationToken.None));

        // Assert
        Assert.Equal("product.tags.limit", ex.Code);
    }

    [Fact]
    public async Task RemoveFromProduct_KeepsTagAndAllowsAddingAgain()
    {
        // Arrange
        await using var context = GetInMemoryDbContext();
        var product = await AddProductAsync(context);
        var tag = await AddTagAsync(context, "RGB");
        await AddProductTagAsync(context, product, tag);

        // Act
        await new DeleteProductTagCommandHandler(context)
            .Handle(new DeleteProductTagCommand { ProductId = product.Id, TagId = tag.Id }, CancellationToken.None);
        var linksAfterRemove = await context.ProductTags.CountAsync();
        await new CreateProductTagCommandHandler(context)
            .Handle(new CreateProductTagCommand { ProductId = product.Id, TagId = tag.Id }, CancellationToken.None);

        // Assert
        Assert.Equal(0, linksAfterRemove);
        Assert.True(await context.Tags.AnyAsync(x => x.Id == tag.Id));
        Assert.Equal(1, await context.ProductTags.CountAsync());
    }

    [Theory]
    [InlineData(0)]
    [InlineData(TagEntity.Constraints.NameMaxLength + 1)]
    public void Validators_EmptyOrTooLongName_IsInvalid(int nameLength)
    {
        // Arrange
        var name = new string('x', nameLength);

        // Act
        var create = new CreateTagCommandValidator().Validate(new CreateTagCommand { Name = name });
        var update = new UpdateTagCommandValidator().Validate(new UpdateTagCommand { Id = 1, Name = name });

        // Assert
        Assert.Contains(create.Errors, e => e.PropertyName == "Name");
        Assert.Contains(update.Errors, e => e.PropertyName == "Name");
    }
}
