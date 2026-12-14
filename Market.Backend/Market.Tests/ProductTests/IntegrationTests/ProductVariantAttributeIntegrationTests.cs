using Market.Application.Common;
using Market.Application.Modules.Catalog.ProductCategories.Queries.List;
using Market.Application.Modules.Catalog.Products.Queries.GetById;
using Market.Application.Modules.Catalog.Products.Queries.List;
using Market.Application.Modules.Catalog.ProductVariantAttributes.Queries.List;
using System.Net;
using System.Net.Http.Json;

namespace Market.Tests.ProductTests.IntegrationTests;

[Collection(IntegrationTestCollection.Name)]
public class ProductVariantAttributeIntegrationTests
{
    // Seeded customer (see DynamicDataSeeder)
    private const string NinaEmail = "nina.bijedic@email.com";
    private const string NinaPassword = "Customer123!";

    private readonly CustomWebApplicationFactory<Program> _factory;

    public ProductVariantAttributeIntegrationTests(CustomWebApplicationFactory<Program> factory)
    {
        _factory = factory;
    }

    private static async Task<int> PostAsync(HttpClient admin, string url, object body)
    {
        var response = await admin.PostAsJsonAsync(url, body);
        Assert.Equal(HttpStatusCode.Created, response.StatusCode);

        var result = await response.Content.ReadFromJsonAsync<Dictionary<string, int>>();
        return result!["id"];
    }

    [Fact]
    public async Task Attributes_CreateFilterUpdateDelete_WorksEndToEnd()
    {
        // Arrange
        var admin = await _factory.GetAuthenticatedClientAsync();
        var visitor = _factory.CreateClient();
        var unique = Guid.NewGuid().ToString("N");
        var categories = await admin.GetFromJsonAsync<PageResult<ListProductCategoriesQueryDto>>("/ProductCategories?onlyEnabled=true");
        var productId = await PostAsync(admin, "/Products", new
        {
            Name = $"Attributes {unique}", Sku = $"T-{unique}", Price = 10m, CategoryId = categories!.Items[0].Id, IsEnabled = true
        });
        var variantId = await PostAsync(admin, $"/Products/{productId}/variants", new { Name = "Crna", Sku = $"V-{unique}", Price = 10m });
        var url = $"/Products/{productId}/variants/{variantId}/attributes";

        // Act
        var attributeId = await PostAsync(admin, url, new { Name = "Boja", Value = unique });
        var duplicate = await admin.PostAsJsonAsync(url, new { Name = "boja", Value = "Bijela" });
        var empty = await admin.PostAsJsonAsync(url, new { Name = "", Value = "" });
        var found = await visitor.GetFromJsonAsync<PageResult<ListProductsQueryDto>>($"/Products?attributeName=Boja&attributeValue={unique}");
        var details = await visitor.GetFromJsonAsync<GetProductByIdQueryDto>($"/Products/{productId}");
        var update = await admin.PutAsJsonAsync($"{url}/{attributeId}", new { Name = "Boja", Value = "Crna" });
        var afterUpdate = await visitor.GetFromJsonAsync<PageResult<ListProductsQueryDto>>($"/Products?attributeName=Boja&attributeValue={unique}");
        var delete = await admin.DeleteAsync($"{url}/{attributeId}");
        var repeatedDelete = await admin.DeleteAsync($"{url}/{attributeId}");

        // Assert
        Assert.Equal(HttpStatusCode.Conflict, duplicate.StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, empty.StatusCode);
        Assert.Equal(productId, Assert.Single(found!.Items).Id);
        Assert.Equal(attributeId, Assert.Single(Assert.Single(details!.Variants).Attributes).Id);
        Assert.Equal(HttpStatusCode.NoContent, update.StatusCode);
        Assert.Empty(afterUpdate!.Items);
        Assert.Equal(HttpStatusCode.NoContent, delete.StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, repeatedDelete.StatusCode);
    }

    [Fact]
    public async Task Get_FilterWithoutValue_ShouldReturnBadRequest()
    {
        var response = await _factory.CreateClient().GetAsync("/Products?attributeName=Boja");

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [Fact]
    public async Task Get_VariantAttributes_AsVisitor_ReturnsSeededValuesWithoutDisabledVariants()
    {
        var result = await _factory.CreateClient()
            .GetFromJsonAsync<PageResult<ListProductVariantAttributesQueryDto>>("/Products/variant-attributes?paging.pageSize=100");

        Assert.Contains(result!.Items, x => x.Name == "Memorija" && x.Value == "512 GB");
        Assert.DoesNotContain(result.Items, x => x.Name == "Memorija" && x.Value == "1 TB"); // the option is disabled
    }

    [Fact]
    public async Task Post_WithoutAdminRole_IsRejected()
    {
        // Arrange
        var visitor = _factory.CreateClient();
        var customer = await _factory.GetAuthenticatedClientAsync(NinaEmail, NinaPassword);
        var body = new { Name = "Boja", Value = "Crna" };

        // Act
        var forVisitor = await visitor.PostAsJsonAsync("/Products/1/variants/1/attributes", body);
        var forCustomer = await customer.PostAsJsonAsync("/Products/1/variants/1/attributes", body);

        // Assert
        Assert.Equal(HttpStatusCode.Unauthorized, forVisitor.StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, forCustomer.StatusCode);
    }
}
