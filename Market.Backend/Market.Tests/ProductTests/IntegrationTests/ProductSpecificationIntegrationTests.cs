using Market.Application.Common;
using Market.Application.Modules.Catalog.ProductCategories.Queries.List;
using Market.Application.Modules.Catalog.Products.Queries.GetById;
using System.Net;
using System.Net.Http.Json;

namespace Market.Tests.ProductTests.IntegrationTests;

[Collection(IntegrationTestCollection.Name)]
public class ProductSpecificationIntegrationTests
{
    private readonly CustomWebApplicationFactory<Program> _factory;

    public ProductSpecificationIntegrationTests(CustomWebApplicationFactory<Program> factory)
    {
        _factory = factory;
    }

    private static async Task<int> CreateProductAsync(HttpClient admin)
    {
        var categories = await admin.GetFromJsonAsync<PageResult<ListProductCategoriesQueryDto>>("/ProductCategories?onlyEnabled=true");
        var response = await admin.PostAsJsonAsync("/Products", new
        {
            Name = $"Specs {Guid.NewGuid():N}",
            Sku = $"T-{Guid.NewGuid():N}",
            Price = 10m,
            CategoryId = categories!.Items[0].Id,
            IsEnabled = true
        });
        response.EnsureSuccessStatusCode();

        var result = await response.Content.ReadFromJsonAsync<Dictionary<string, int>>();
        return result!["id"];
    }

    private static async Task<int> AddSpecificationAsync(HttpClient admin, int productId, string name, string value)
    {
        var response = await admin.PostAsJsonAsync($"/Products/{productId}/specifications", new { Name = name, Value = value });
        Assert.Equal(HttpStatusCode.Created, response.StatusCode);

        var result = await response.Content.ReadFromJsonAsync<Dictionary<string, int>>();
        return result!["id"];
    }

    [Fact]
    public async Task Specifications_CreateUpdateDelete_AreVisibleOnProduct()
    {
        // Arrange
        var admin = await _factory.GetAuthenticatedClientAsync();
        var anonymous = _factory.CreateClient();
        var productId = await CreateProductAsync(admin);
        var typeId = await AddSpecificationAsync(admin, productId, "Tip", "DDR5");
        var capacityId = await AddSpecificationAsync(admin, productId, "Kapacitet", "16 GB");

        // Act
        var update = await admin.PutAsJsonAsync($"/Products/{productId}/specifications/{capacityId}", new { Name = "Kapacitet", Value = "32 GB" });
        var afterUpdate = await anonymous.GetFromJsonAsync<GetProductByIdQueryDto>($"/Products/{productId}");
        var delete = await admin.DeleteAsync($"/Products/{productId}/specifications/{typeId}");
        var afterDelete = await anonymous.GetFromJsonAsync<GetProductByIdQueryDto>($"/Products/{productId}");

        // Assert
        Assert.Equal(HttpStatusCode.NoContent, update.StatusCode);
        Assert.Equal(new[] { "Tip", "Kapacitet" }, afterUpdate!.Specifications.Select(x => x.Name)); // in the order they were added
        Assert.Equal("32 GB", afterUpdate.Specifications[1].Value);
        Assert.Equal(HttpStatusCode.NoContent, delete.StatusCode);
        Assert.Equal(capacityId, Assert.Single(afterDelete!.Specifications).Id);
    }

    [Fact]
    public async Task Post_DuplicateName_ShouldReturnConflict()
    {
        // Arrange
        var admin = await _factory.GetAuthenticatedClientAsync();
        var productId = await CreateProductAsync(admin);
        await AddSpecificationAsync(admin, productId, "Kapacitet", "32 GB");

        // Act
        var response = await admin.PostAsJsonAsync($"/Products/{productId}/specifications", new { Name = "kapacitet", Value = "16 GB" });

        // Assert
        Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);
    }

    [Fact]
    public async Task Post_MissingProduct_ShouldReturnNotFound()
    {
        // Arrange
        var admin = await _factory.GetAuthenticatedClientAsync();

        // Act
        var response = await admin.PostAsJsonAsync("/Products/999999/specifications", new { Name = "Kapacitet", Value = "32 GB" });

        // Assert
        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
    }

    [Fact]
    public async Task Post_Anonymous_ShouldReturnUnauthorized()
    {
        // Arrange
        var anonymous = _factory.CreateClient();

        // Act
        var response = await anonymous.PostAsJsonAsync("/Products/1/specifications", new { Name = "Kapacitet", Value = "32 GB" });

        // Assert
        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }
}
