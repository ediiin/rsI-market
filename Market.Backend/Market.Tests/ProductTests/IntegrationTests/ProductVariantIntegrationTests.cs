using Market.Application.Common;
using Market.Application.Modules.Catalog.ProductCategories.Queries.List;
using Market.Application.Modules.Catalog.Products.Queries.GetById;
using System.Net;
using System.Net.Http.Json;

namespace Market.Tests.ProductTests.IntegrationTests;

[Collection(IntegrationTestCollection.Name)]
public class ProductVariantIntegrationTests
{
    // Seeded customer (see DynamicDataSeeder)
    private const string NinaEmail = "nina.bijedic@email.com";
    private const string NinaPassword = "Customer123!";

    private readonly CustomWebApplicationFactory<Program> _factory;

    public ProductVariantIntegrationTests(CustomWebApplicationFactory<Program> factory)
    {
        _factory = factory;
    }

    private static async Task<int> CreateProductAsync(HttpClient admin)
    {
        var categories = await admin.GetFromJsonAsync<PageResult<ListProductCategoriesQueryDto>>("/ProductCategories?onlyEnabled=true");
        var response = await admin.PostAsJsonAsync("/Products", new
        {
            Name = $"Variants {Guid.NewGuid():N}",
            Sku = $"T-{Guid.NewGuid():N}",
            Price = 10m,
            CategoryId = categories!.Items[0].Id,
            IsEnabled = true
        });
        response.EnsureSuccessStatusCode();

        var result = await response.Content.ReadFromJsonAsync<Dictionary<string, int>>();
        return result!["id"];
    }

    private static async Task<int> AddVariantAsync(HttpClient admin, int productId, string name, string sku)
    {
        var response = await admin.PostAsJsonAsync($"/Products/{productId}/variants", new { Name = name, Sku = sku, Price = 20m });
        Assert.Equal(HttpStatusCode.Created, response.StatusCode);

        var result = await response.Content.ReadFromJsonAsync<Dictionary<string, int>>();
        return result!["id"];
    }

    [Fact]
    public async Task Variants_CreateUpdateDelete_WorksEndToEnd()
    {
        // Arrange
        var admin = await _factory.GetAuthenticatedClientAsync();
        var visitor = _factory.CreateClient();
        var productId = await CreateProductAsync(admin);
        var sku = $"V-{Guid.NewGuid():N}";
        var smallId = await AddVariantAsync(admin, productId, "256 GB", $"{sku}-1");
        var largeId = await AddVariantAsync(admin, productId, "512 GB", $"{sku}-2");

        // Act
        var duplicate = await admin.PostAsJsonAsync($"/Products/{productId}/variants", new { Name = "256 gb", Sku = $"{sku}-3", Price = 20m });
        var disable = await admin.PutAsJsonAsync($"/Products/{productId}/variants/{largeId}",
            new { Name = "512 GB", Sku = $"{sku}-2", Price = 30m, IsEnabled = false });
        var forVisitor = await visitor.GetFromJsonAsync<GetProductByIdQueryDto>($"/Products/{productId}");
        var forAdmin = await admin.GetFromJsonAsync<GetProductByIdQueryDto>($"/Products/{productId}");
        var delete = await admin.DeleteAsync($"/Products/{productId}/variants/{smallId}");
        var repeatedDelete = await admin.DeleteAsync($"/Products/{productId}/variants/{smallId}");

        // Assert
        Assert.Equal(HttpStatusCode.Conflict, duplicate.StatusCode);
        Assert.Equal(HttpStatusCode.NoContent, disable.StatusCode);
        Assert.Equal(smallId, Assert.Single(forVisitor!.Variants).Id); // the disabled option is hidden
        Assert.Equal([smallId, largeId], forAdmin!.Variants.Select(x => x.Id)); // in the order they were added
        Assert.Equal(30m, forAdmin.Variants[1].Price);
        Assert.Equal(HttpStatusCode.NoContent, delete.StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, repeatedDelete.StatusCode);
    }

    [Fact]
    public async Task Post_InvalidOrMissingPrice_ShouldReturnBadRequest()
    {
        // Arrange
        var admin = await _factory.GetAuthenticatedClientAsync();
        var productId = await CreateProductAsync(admin);

        // Act
        var negative = await admin.PostAsJsonAsync($"/Products/{productId}/variants", new { Name = "A", Sku = "A", Price = -1m });
        var missing = await admin.PostAsJsonAsync($"/Products/{productId}/variants", new { Name = "A", Sku = "A" });

        // Assert
        Assert.Equal(HttpStatusCode.BadRequest, negative.StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, missing.StatusCode);
    }

    [Fact]
    public async Task Post_WithoutAdminRole_IsRejected()
    {
        // Arrange
        var visitor = _factory.CreateClient();
        var customer = await _factory.GetAuthenticatedClientAsync(NinaEmail, NinaPassword);
        var body = new { Name = "A", Sku = "A", Price = 1m };

        // Act
        var forVisitor = await visitor.PostAsJsonAsync("/Products/1/variants", body);
        var forCustomer = await customer.PostAsJsonAsync("/Products/1/variants", body);

        // Assert
        Assert.Equal(HttpStatusCode.Unauthorized, forVisitor.StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, forCustomer.StatusCode);
    }
}
