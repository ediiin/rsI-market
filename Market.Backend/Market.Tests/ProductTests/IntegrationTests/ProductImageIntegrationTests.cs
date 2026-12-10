using Market.Application.Common;
using Market.Application.Modules.Catalog.ProductCategories.Queries.List;
using Market.Application.Modules.Catalog.ProductImages.Commands.Create;
using Market.Application.Modules.Catalog.Products.Queries.GetById;
using Market.Application.Modules.Catalog.Products.Queries.List;
using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;

namespace Market.Tests.ProductTests.IntegrationTests;

[Collection(IntegrationTestCollection.Name)]
public class ProductImageIntegrationTests
{
    // Smallest valid PNG: 1×1 transparent pixel.
    private static readonly byte[] OnePixelPng = Convert.FromBase64String(
        "iVBORw0KGgoAAAANSUhEUgAAAAEAAAABCAYAAAAfFcSJAAAADUlEQVR42mNkYPhfDwAChwGA60e6kgAAAABJRU5ErkJggg==");

    private readonly CustomWebApplicationFactory<Program> _factory;

    public ProductImageIntegrationTests(CustomWebApplicationFactory<Program> factory)
    {
        _factory = factory;
    }

    private static async Task<int> CreateProductAsync(HttpClient admin, string name)
    {
        var categories = await admin.GetFromJsonAsync<PageResult<ListProductCategoriesQueryDto>>("/ProductCategories?onlyEnabled=true");
        var response = await admin.PostAsJsonAsync("/Products", new
        {
            Name = name,
            Sku = $"T-{Guid.NewGuid():N}",
            Price = 10m,
            CategoryId = categories!.Items[0].Id,
            IsEnabled = true
        });
        response.EnsureSuccessStatusCode();

        var result = await response.Content.ReadFromJsonAsync<Dictionary<string, int>>();
        return result!["id"];
    }

    private static async Task<CreateProductImageCommandDto> UploadPngAsync(HttpClient admin, int productId)
    {
        using var form = new MultipartFormDataContent();
        var file = new ByteArrayContent(OnePixelPng);
        file.Headers.ContentType = new MediaTypeHeaderValue("image/png");
        form.Add(file, "file", "pixel.png");

        var response = await admin.PostAsync($"/Products/{productId}/images", form);
        Assert.Equal(HttpStatusCode.Created, response.StatusCode);

        return (await response.Content.ReadFromJsonAsync<CreateProductImageCommandDto>())!;
    }

    [Fact]
    public async Task Gallery_SetMain_ProductAndListShowNewMainImage()
    {
        // Arrange
        var admin = await _factory.GetAuthenticatedClientAsync();
        var name = $"Gallery {Guid.NewGuid():N}";
        var productId = await CreateProductAsync(admin, name);
        var first = await UploadPngAsync(admin, productId);
        var second = await UploadPngAsync(admin, productId);

        // Act
        var setMain = await admin.PutAsync($"/Products/{productId}/images/{second.Id}/main", null);
        var product = await admin.GetFromJsonAsync<GetProductByIdQueryDto>($"/Products/{productId}");
        var list = await admin.GetFromJsonAsync<PageResult<ListProductsQueryDto>>($"/Products?search={name}");

        // Assert
        Assert.True(first.IsMain);
        Assert.Equal(HttpStatusCode.NoContent, setMain.StatusCode);
        Assert.Equal(2, product!.Images.Count);
        Assert.Equal(second.Id, product.Images[0].Id); // main image first
        Assert.True(product.Images[0].IsMain);
        Assert.False(product.Images[1].IsMain);
        Assert.Equal(second.ImageUrl, product.ImageUrl);
        Assert.Equal(second.ImageUrl, Assert.Single(list!.Items).ImageUrl);
    }

    [Fact]
    public async Task Delete_ImageOfAnotherProduct_ShouldReturnNotFound()
    {
        // Arrange
        var admin = await _factory.GetAuthenticatedClientAsync();
        var productId = await CreateProductAsync(admin, $"Owner {Guid.NewGuid():N}");
        var otherProductId = await CreateProductAsync(admin, $"Other {Guid.NewGuid():N}");
        var image = await UploadPngAsync(admin, productId);

        // Act
        var response = await admin.DeleteAsync($"/Products/{otherProductId}/images/{image.Id}");

        // Assert
        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
    }

    [Fact]
    public async Task Post_Image_Anonymous_ShouldReturnUnauthorized()
    {
        // Arrange
        var anonymous = _factory.CreateClient();
        using var form = new MultipartFormDataContent();
        form.Add(new ByteArrayContent(OnePixelPng), "file", "pixel.png");

        // Act
        var response = await anonymous.PostAsync("/Products/1/images", form);

        // Assert
        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }
}
