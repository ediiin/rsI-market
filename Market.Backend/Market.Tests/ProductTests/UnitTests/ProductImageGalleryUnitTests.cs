using Market.Application.Abstractions;
using Market.Application.Common.Exceptions;
using Market.Application.Modules.Catalog.ProductImages.Commands.Create;
using Market.Application.Modules.Catalog.ProductImages.Commands.Delete;
using Market.Application.Modules.Catalog.ProductImages.Commands.SetMain;
using Market.Domain.Entities.Catalog;
using Microsoft.Extensions.Time.Testing;

namespace Market.Tests.ProductTests.UnitTests;

/// <summary>
/// Product gallery rules: one main image per product, Product.ImageUrl follows the main image,
/// at most MaxImagesPerProduct images, and an image is changed only through its own product.
/// </summary>
public class ProductImageGalleryUnitTests
{
    private static readonly byte[] Png = [0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A, 0x00, 0x00, 0x00, 0x0D];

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

    private static async Task<ProductImageEntity> AddImageAsync(DatabaseContext context, ProductEntity product, string url, bool isMain)
    {
        var image = new ProductImageEntity { ProductId = product.Id, ImageUrl = url, IsMain = isMain };
        context.ProductImages.Add(image);
        if (isMain)
            product.ImageUrl = url;
        await context.SaveChangesAsync();

        return image;
    }

    [Fact]
    public async Task Create_FirstImage_BecomesMainAndProductImageUrl_SecondIsNotMain()
    {
        // Arrange
        await using var context = GetInMemoryDbContext();
        var product = await AddProductAsync(context);
        var handler = new CreateProductImageCommandHandler(context, new FakeFileStorage());
        var command = new CreateProductImageCommand { ProductId = product.Id, Content = Png, ContentType = "image/png" };

        // Act
        var first = await handler.Handle(command, CancellationToken.None);
        var second = await handler.Handle(command, CancellationToken.None);

        // Assert
        Assert.True(first.IsMain);
        Assert.False(second.IsMain);
        Assert.Equal(first.ImageUrl, product.ImageUrl);
    }

    [Fact]
    public async Task Create_WhenLimitReached_ThrowsBusinessRule()
    {
        // Arrange: the product already has the maximum number of images
        await using var context = GetInMemoryDbContext();
        var product = await AddProductAsync(context);
        for (var i = 0; i < ProductImageEntity.Constraints.MaxImagesPerProduct; i++)
            await AddImageAsync(context, product, $"/uploads/products/{i}.png", isMain: i == 0);
        var handler = new CreateProductImageCommandHandler(context, new FakeFileStorage());

        // Act
        var ex = await Assert.ThrowsAsync<MarketBusinessRuleException>(() => handler.Handle(
            new CreateProductImageCommand { ProductId = product.Id, Content = Png, ContentType = "image/png" }, CancellationToken.None));

        // Assert
        Assert.Equal("product.images.limit", ex.Code);
    }

    [Fact]
    public async Task SetMain_MovesMainImageAndUpdatesProductImageUrl()
    {
        // Arrange
        await using var context = GetInMemoryDbContext();
        var product = await AddProductAsync(context);
        var oldMain = await AddImageAsync(context, product, "/uploads/products/a.png", isMain: true);
        var other = await AddImageAsync(context, product, "/uploads/products/b.png", isMain: false);
        var handler = new SetMainProductImageCommandHandler(context);

        // Act
        await handler.Handle(new SetMainProductImageCommand { ProductId = product.Id, ImageId = other.Id }, CancellationToken.None);

        // Assert
        Assert.False(oldMain.IsMain);
        Assert.True(other.IsMain);
        Assert.Equal("/uploads/products/b.png", product.ImageUrl);
    }

    [Fact]
    public async Task SetMain_ImageOfAnotherProduct_ThrowsNotFound()
    {
        // Arrange
        await using var context = GetInMemoryDbContext();
        var product = await AddProductAsync(context, "SKU-1");
        var otherProduct = await AddProductAsync(context, "SKU-2");
        var otherImage = await AddImageAsync(context, otherProduct, "/uploads/products/x.png", isMain: true);
        var handler = new SetMainProductImageCommandHandler(context);

        // Act + Assert: the image exists, but not on this product
        await Assert.ThrowsAsync<MarketNotFoundException>(() => handler.Handle(
            new SetMainProductImageCommand { ProductId = product.Id, ImageId = otherImage.Id }, CancellationToken.None));
    }

    [Fact]
    public async Task Delete_MainImage_OldestRemainingBecomesMain_AndFileIsDeleted()
    {
        // Arrange
        await using var context = GetInMemoryDbContext();
        var product = await AddProductAsync(context);
        var main = await AddImageAsync(context, product, "/uploads/products/a.png", isMain: true);
        var oldest = await AddImageAsync(context, product, "/uploads/products/b.png", isMain: false);
        await AddImageAsync(context, product, "/uploads/products/c.png", isMain: false);
        var storage = new FakeFileStorage();
        var handler = new DeleteProductImageCommandHandler(context, storage);

        // Act
        await handler.Handle(new DeleteProductImageCommand { ProductId = product.Id, ImageId = main.Id }, CancellationToken.None);

        // Assert
        Assert.True(oldest.IsMain);
        Assert.Equal("/uploads/products/b.png", product.ImageUrl);
        Assert.Contains("/uploads/products/a.png", storage.DeletedUrls);
    }

    [Fact]
    public async Task Delete_LastImage_ProductHasNoImage()
    {
        // Arrange
        await using var context = GetInMemoryDbContext();
        var product = await AddProductAsync(context);
        var only = await AddImageAsync(context, product, "/uploads/products/a.png", isMain: true);
        var handler = new DeleteProductImageCommandHandler(context, new FakeFileStorage());

        // Act
        await handler.Handle(new DeleteProductImageCommand { ProductId = product.Id, ImageId = only.Id }, CancellationToken.None);

        // Assert
        Assert.Null(product.ImageUrl);
        Assert.False(await context.ProductImages.AnyAsync(x => x.ProductId == product.Id));
    }

    /// <summary>
    /// Stores nothing on disk: returns a new URL for every save and remembers deleted URLs.
    /// </summary>
    private sealed class FakeFileStorage : IFileStorage
    {
        private int _counter;

        public List<string> DeletedUrls { get; } = [];

        public Task<string> SaveAsync(Stream content, string folder, string extension, CancellationToken ct = default)
        {
            _counter++;
            return Task.FromResult($"/uploads/{folder}/{_counter}{extension}");
        }

        public Task DeleteAsync(string relativeUrl, CancellationToken ct = default)
        {
            DeletedUrls.Add(relativeUrl);
            return Task.CompletedTask;
        }
    }
}
