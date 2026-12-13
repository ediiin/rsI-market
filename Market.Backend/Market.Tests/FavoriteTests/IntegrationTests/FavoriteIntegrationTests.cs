using Market.Application.Common;
using Market.Application.Modules.Catalog.Favorites.Queries.List;
using Market.Application.Modules.Catalog.ProductCategories.Queries.List;
using Market.Application.Modules.Catalog.Products.Queries.GetById;
using Market.Application.Modules.Catalog.Products.Queries.List;
using System.Net;
using System.Net.Http.Json;

namespace Market.Tests.FavoriteTests.IntegrationTests;

[Collection(IntegrationTestCollection.Name)]
public class FavoriteIntegrationTests
{
    // Seeded customer (see DynamicDataSeeder)
    private const string NinaEmail = "nina.bijedic@email.com";
    private const string NinaPassword = "Customer123!";

    private readonly CustomWebApplicationFactory<Program> _factory;

    public FavoriteIntegrationTests(CustomWebApplicationFactory<Program> factory)
    {
        _factory = factory;
    }

    private static async Task<int> CreateProductAsync(HttpClient admin, string name)
    {
        var categories = await admin.GetFromJsonAsync<PageResult<ListProductCategoriesQueryDto>>("/ProductCategories?onlyEnabled=true");
        var response = await admin.PostAsJsonAsync("/Products", new
        {
            Name = name,
            Sku = $"FAV-{Guid.NewGuid():N}",
            Price = 10m,
            StockQuantity = 10,
            CategoryId = categories!.Items[0].Id
        });
        Assert.Equal(HttpStatusCode.Created, response.StatusCode);

        var result = await response.Content.ReadFromJsonAsync<Dictionary<string, int>>();
        return result!["id"];
    }

    [Fact]
    public async Task Favorite_AddListRemove_WorksEndToEnd()
    {
        // Arrange
        var admin = await _factory.GetAuthenticatedClientAsync();
        var nina = await _factory.GetAuthenticatedClientAsync(NinaEmail, NinaPassword);
        var productId = await CreateProductAsync(admin, "Favorite product");

        // Act
        var add = await nina.PutAsync($"/Favorites/{productId}", null);
        var repeatedAdd = await nina.PutAsync($"/Favorites/{productId}", null);
        var afterAdd = await nina.GetFromJsonAsync<PageResult<ListFavoritesQueryDto>>("/Favorites?paging.pageSize=100");
        var remove = await nina.DeleteAsync($"/Favorites/{productId}");
        var repeatedRemove = await nina.DeleteAsync($"/Favorites/{productId}");
        var afterRemove = await nina.GetFromJsonAsync<PageResult<ListFavoritesQueryDto>>("/Favorites?paging.pageSize=100");

        // Assert
        Assert.Equal(HttpStatusCode.NoContent, add.StatusCode);
        Assert.Equal(HttpStatusCode.NoContent, repeatedAdd.StatusCode);
        Assert.Single(afterAdd!.Items, x => x.ProductId == productId);
        Assert.Equal(HttpStatusCode.NoContent, remove.StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, repeatedRemove.StatusCode);
        Assert.DoesNotContain(afterRemove!.Items, x => x.ProductId == productId);
    }

    [Fact]
    public async Task Product_IsFavorite_OnlyForTheUserWhoAddedIt()
    {
        // Arrange
        var admin = await _factory.GetAuthenticatedClientAsync();
        var nina = await _factory.GetAuthenticatedClientAsync(NinaEmail, NinaPassword);
        var visitor = _factory.CreateClient();
        var productId = await CreateProductAsync(admin, "Favorite flag product");

        // Act
        (await nina.PutAsync($"/Favorites/{productId}", null)).EnsureSuccessStatusCode();
        var details = await nina.GetFromJsonAsync<GetProductByIdQueryDto>($"/Products/{productId}");
        var list = await nina.GetFromJsonAsync<PageResult<ListProductsQueryDto>>("/Products?search=Favorite flag product");
        var detailsForAdmin = await admin.GetFromJsonAsync<GetProductByIdQueryDto>($"/Products/{productId}");
        var detailsForVisitor = await visitor.GetFromJsonAsync<GetProductByIdQueryDto>($"/Products/{productId}");

        // Assert
        Assert.True(details!.IsFavorite);
        Assert.True(Assert.Single(list!.Items).IsFavorite);
        Assert.False(detailsForAdmin!.IsFavorite);
        Assert.False(detailsForVisitor!.IsFavorite);
    }

    [Fact]
    public async Task Put_MissingProduct_ShouldReturnNotFound()
    {
        var nina = await _factory.GetAuthenticatedClientAsync(NinaEmail, NinaPassword);

        var response = await nina.PutAsync("/Favorites/999999", null);

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
    }

    [Fact]
    public async Task Visitor_ShouldReturnUnauthorized()
    {
        var visitor = _factory.CreateClient();

        var list = await visitor.GetAsync("/Favorites");
        var add = await visitor.PutAsync("/Favorites/1", null);

        Assert.Equal(HttpStatusCode.Unauthorized, list.StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, add.StatusCode);
    }
}
