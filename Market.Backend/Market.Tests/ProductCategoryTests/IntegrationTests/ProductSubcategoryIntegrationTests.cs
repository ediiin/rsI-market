using Market.Application.Common;
using Market.Application.Modules.Catalog.ProductCategories.Queries.List;
using Market.Application.Modules.Catalog.Products.Queries.List;
using System.Net;
using System.Net.Http.Json;

namespace Market.Tests.ProductCategoryTests.IntegrationTests;

[Collection(IntegrationTestCollection.Name)]
public class ProductSubcategoryIntegrationTests
{
    private readonly CustomWebApplicationFactory<Program> _factory;

    public ProductSubcategoryIntegrationTests(CustomWebApplicationFactory<Program> factory)
    {
        _factory = factory;
    }

    private static async Task<int> CreateCategoryAsync(HttpClient admin, string name, int? parentCategoryId = null)
    {
        var response = await admin.PostAsJsonAsync("/ProductCategories", new { Name = name, ParentCategoryId = parentCategoryId });
        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        return (await response.Content.ReadFromJsonAsync<Dictionary<string, int>>())!["id"];
    }

    [Fact]
    public async Task Subcategory_IsListedUnderParent_AndItsProductsShowInMainCategory()
    {
        // Arrange
        var admin = await _factory.GetAuthenticatedClientAsync();
        var mainName = $"Main {Guid.NewGuid():N}";
        var mainId = await CreateCategoryAsync(admin, mainName);
        var subId = await CreateCategoryAsync(admin, $"Sub {Guid.NewGuid():N}", mainId);

        var productName = $"Sub product {Guid.NewGuid():N}";
        var product = await admin.PostAsJsonAsync("/Products", new
        {
            Name = productName,
            Sku = $"T-{Guid.NewGuid():N}",
            Price = 10m,
            CategoryId = subId
        });
        product.EnsureSuccessStatusCode();

        // Act
        var subcategories = await admin.GetFromJsonAsync<PageResult<ListProductCategoriesQueryDto>>($"/ProductCategories?parentCategoryId={mainId}");
        var roots = await admin.GetFromJsonAsync<PageResult<ListProductCategoriesQueryDto>>($"/ProductCategories?onlyRoot=true&search={mainName}");
        var productsInMain = await admin.GetFromJsonAsync<PageResult<ListProductsQueryDto>>($"/Products?categoryId={mainId}");

        // Assert
        var sub = Assert.Single(subcategories!.Items);
        Assert.Equal(subId, sub.Id);
        Assert.Equal(mainName, sub.ParentCategoryName);
        Assert.Null(Assert.Single(roots!.Items).ParentCategoryId);
        Assert.Contains(productsInMain!.Items, p => p.Name == productName);
    }

    [Fact]
    public async Task Post_Category_WithMissingParent_ShouldReturnNotFound()
    {
        // Arrange
        var admin = await _factory.GetAuthenticatedClientAsync();

        // Act
        var response = await admin.PostAsJsonAsync("/ProductCategories", new { Name = $"Orphan {Guid.NewGuid():N}", ParentCategoryId = 999999 });

        // Assert
        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
    }

    [Fact]
    public async Task Post_Category_UnderSubcategory_ShouldReturnConflict()
    {
        // Arrange
        var admin = await _factory.GetAuthenticatedClientAsync();
        var mainId = await CreateCategoryAsync(admin, $"Main {Guid.NewGuid():N}");
        var subId = await CreateCategoryAsync(admin, $"Sub {Guid.NewGuid():N}", mainId);

        // Act
        var response = await admin.PostAsJsonAsync("/ProductCategories", new { Name = $"Third {Guid.NewGuid():N}", ParentCategoryId = subId });

        // Assert
        Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);
    }
}
