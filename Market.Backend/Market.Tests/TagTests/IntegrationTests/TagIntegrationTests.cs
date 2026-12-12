using Market.Application.Common;
using Market.Application.Modules.Catalog.ProductCategories.Queries.List;
using Market.Application.Modules.Catalog.Products.Queries.GetById;
using Market.Application.Modules.Catalog.Products.Queries.List;
using Market.Application.Modules.Catalog.Tags.Queries.List;
using System.Net;
using System.Net.Http.Json;

namespace Market.Tests.TagTests.IntegrationTests;

[Collection(IntegrationTestCollection.Name)]
public class TagIntegrationTests
{
    private readonly CustomWebApplicationFactory<Program> _factory;

    public TagIntegrationTests(CustomWebApplicationFactory<Program> factory)
    {
        _factory = factory;
    }

    private static async Task<int> CreateProductAsync(HttpClient admin)
    {
        var categories = await admin.GetFromJsonAsync<PageResult<ListProductCategoriesQueryDto>>("/ProductCategories?onlyEnabled=true");
        var response = await admin.PostAsJsonAsync("/Products", new
        {
            Name = $"Tags {Guid.NewGuid():N}",
            Sku = $"T-{Guid.NewGuid():N}",
            Price = 10m,
            CategoryId = categories!.Items[0].Id,
            IsEnabled = true
        });
        response.EnsureSuccessStatusCode();

        var result = await response.Content.ReadFromJsonAsync<Dictionary<string, int>>();
        return result!["id"];
    }

    private static async Task<int> CreateTagAsync(HttpClient admin, string name)
    {
        var response = await admin.PostAsJsonAsync("/Tags", new { Name = name });
        Assert.Equal(HttpStatusCode.Created, response.StatusCode);

        var result = await response.Content.ReadFromJsonAsync<Dictionary<string, int>>();
        return result!["id"];
    }

    private static async Task AddTagToProductAsync(HttpClient admin, int productId, int tagId)
    {
        var response = await admin.PostAsync($"/Products/{productId}/tags/{tagId}", null);
        Assert.Equal(HttpStatusCode.NoContent, response.StatusCode);
    }

    [Fact]
    public async Task ProductList_FilteredByTwoTags_ReturnsOnlyProductsWithBoth()
    {
        // Arrange: the keyboard has both tags, the memory only the first one
        var admin = await _factory.GetAuthenticatedClientAsync();
        var anonymous = _factory.CreateClient();
        var keyboardId = await CreateProductAsync(admin);
        var memoryId = await CreateProductAsync(admin);
        var firstTagId = await CreateTagAsync(admin, $"A {Guid.NewGuid():N}");
        var secondTagId = await CreateTagAsync(admin, $"B {Guid.NewGuid():N}");
        await AddTagToProductAsync(admin, keyboardId, firstTagId);
        await AddTagToProductAsync(admin, keyboardId, secondTagId);
        await AddTagToProductAsync(admin, memoryId, firstTagId);

        // Act
        var oneTag = await anonymous.GetFromJsonAsync<PageResult<ListProductsQueryDto>>($"/Products?tagIds={firstTagId}");
        var bothTags = await anonymous.GetFromJsonAsync<PageResult<ListProductsQueryDto>>($"/Products?tagIds={firstTagId}&tagIds={secondTagId}");

        // Assert
        Assert.Equal(new[] { keyboardId, memoryId }, oneTag!.Items.Select(x => x.Id).Order());
        Assert.Equal(keyboardId, Assert.Single(bothTags!.Items).Id);
    }

    [Fact]
    public async Task ProductDetails_ShowRenamedTag_AndDropDeletedTag()
    {
        // Arrange
        var admin = await _factory.GetAuthenticatedClientAsync();
        var anonymous = _factory.CreateClient();
        var productId = await CreateProductAsync(admin);
        var tagId = await CreateTagAsync(admin, $"Old {Guid.NewGuid():N}");
        await AddTagToProductAsync(admin, productId, tagId);
        var newName = $"New {Guid.NewGuid():N}";

        // Act
        var rename = await admin.PutAsJsonAsync($"/Tags/{tagId}", new { Name = newName });
        var afterRename = await anonymous.GetFromJsonAsync<GetProductByIdQueryDto>($"/Products/{productId}");
        var delete = await admin.DeleteAsync($"/Tags/{tagId}");
        var afterDelete = await anonymous.GetFromJsonAsync<GetProductByIdQueryDto>($"/Products/{productId}");

        // Assert
        Assert.Equal(HttpStatusCode.NoContent, rename.StatusCode);
        var tag = Assert.Single(afterRename!.Tags);
        Assert.Equal(tagId, tag.Id);
        Assert.Equal(newName, tag.Name);
        Assert.Equal(HttpStatusCode.NoContent, delete.StatusCode);
        Assert.Empty(afterDelete!.Tags);
    }

    [Fact]
    public async Task List_Anonymous_FindsTagBySearch()
    {
        // Arrange
        var admin = await _factory.GetAuthenticatedClientAsync();
        var anonymous = _factory.CreateClient();
        var name = $"Search {Guid.NewGuid():N}";
        var tagId = await CreateTagAsync(admin, name);

        // Act
        var result = await anonymous.GetFromJsonAsync<PageResult<ListTagsQueryDto>>($"/Tags?search={name.ToUpper()}");

        // Assert
        Assert.Equal(tagId, Assert.Single(result!.Items).Id);
    }

    [Fact]
    public async Task AddToProduct_MissingTagOrProduct_ShouldReturnNotFound()
    {
        // Arrange
        var admin = await _factory.GetAuthenticatedClientAsync();
        var productId = await CreateProductAsync(admin);
        var tagId = await CreateTagAsync(admin, $"Tag {Guid.NewGuid():N}");

        // Act
        var missingTag = await admin.PostAsync($"/Products/{productId}/tags/999999", null);
        var missingProduct = await admin.PostAsync($"/Products/999999/tags/{tagId}", null);

        // Assert
        Assert.Equal(HttpStatusCode.NotFound, missingTag.StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, missingProduct.StatusCode);
    }

    [Fact]
    public async Task Writes_Anonymous_ShouldReturnUnauthorized()
    {
        // Arrange
        var anonymous = _factory.CreateClient();

        // Act
        var createTag = await anonymous.PostAsJsonAsync("/Tags", new { Name = "RGB" });
        var addToProduct = await anonymous.PostAsync("/Products/1/tags/1", null);

        // Assert
        Assert.Equal(HttpStatusCode.Unauthorized, createTag.StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, addToProduct.StatusCode);
    }
}
