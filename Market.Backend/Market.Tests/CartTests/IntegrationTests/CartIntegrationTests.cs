using Market.Application.Common;
using Market.Application.Modules.Catalog.ProductCategories.Queries.List;
using Market.Application.Modules.Sales.Carts.Queries.Get;
using Market.Domain.Entities.Sales;
using System.Net;
using System.Net.Http.Json;

namespace Market.Tests.CartTests.IntegrationTests;

[Collection(IntegrationTestCollection.Name)]
public class CartIntegrationTests
{
    private readonly CustomWebApplicationFactory<Program> _factory;

    public CartIntegrationTests(CustomWebApplicationFactory<Program> factory)
    {
        _factory = factory;
    }

    private static async Task<int> CreateProductAsync(HttpClient admin, string name)
    {
        var categories = await admin.GetFromJsonAsync<PageResult<ListProductCategoriesQueryDto>>("/ProductCategories?onlyEnabled=true");
        var response = await admin.PostAsJsonAsync("/Products", new
        {
            Name = name, Sku = $"CART-{Guid.NewGuid():N}", Price = 10m, StockQuantity = 10, CategoryId = categories!.Items[0].Id
        });
        Assert.Equal(HttpStatusCode.Created, response.StatusCode);

        return (await response.Content.ReadFromJsonAsync<Dictionary<string, int>>())!["id"];
    }

    [Fact]
    public async Task Cart_WithoutLogin_Returns401()
    {
        var response = await _factory.CreateClient().GetAsync("/Cart");

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    [Fact]
    public async Task Cart_AddSaveAndOrder_WorksEndToEnd()
    {
        // Arrange
        var admin = await _factory.GetAuthenticatedClientAsync();
        var employee = await _factory.GetAuthenticatedClientAsync(
            CustomWebApplicationFactory<Program>.EmployeeEmail, CustomWebApplicationFactory<Program>.EmployeePassword);
        var orderedId = await CreateProductAsync(admin, "Cart product 1");
        var savedId = await CreateProductAsync(admin, "Cart product 2");

        // Act
        var invalid = await employee.PostAsJsonAsync("/Cart/items", new { ProductId = orderedId, Quantity = 0 });
        var add = await employee.PostAsJsonAsync("/Cart/items", new { ProductId = orderedId, Quantity = 2 });
        var addSecond = await employee.PostAsJsonAsync("/Cart/items", new { ProductId = savedId, Quantity = 1 });
        var savedItemId = (await addSecond.Content.ReadFromJsonAsync<Dictionary<string, int>>())!["id"];
        var tooMany = await employee.PostAsJsonAsync("/Cart/items", new { ProductId = orderedId, Quantity = 9 });
        var foreign = await admin.PutAsJsonAsync($"/Cart/items/{savedItemId}", new { Quantity = 1, IsSavedForLater = true });
        var save = await employee.PutAsJsonAsync($"/Cart/items/{savedItemId}", new { Quantity = 1, IsSavedForLater = true });
        var before = await employee.GetFromJsonAsync<GetCartQueryDto>("/Cart");
        var order = await employee.PostAsJsonAsync("/Orders", new
        {
            DeliveryMethod = DeliveryMethodType.StorePickup,
            PaymentMethod = 1,
            CurrencyCode = "BAM",
            Items = new[] { new { ProductId = orderedId, Quantity = 2 } }
        });
        var after = await employee.GetFromJsonAsync<GetCartQueryDto>("/Cart");
        var remove = await employee.DeleteAsync($"/Cart/items/{savedItemId}");
        var removeAgain = await employee.DeleteAsync($"/Cart/items/{savedItemId}");

        // Assert
        Assert.Equal(HttpStatusCode.BadRequest, invalid.StatusCode);
        Assert.Equal(HttpStatusCode.OK, add.StatusCode);
        Assert.Equal(HttpStatusCode.Conflict, tooMany.StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, foreign.StatusCode);
        Assert.Equal(HttpStatusCode.NoContent, save.StatusCode);
        Assert.Equal(2, Assert.Single(before!.Items).Quantity);
        Assert.Equal(before.Items[0].Total, before.TotalAmount);
        Assert.Equal(savedId, Assert.Single(before.SavedItems).ProductId);
        Assert.Equal(HttpStatusCode.Created, order.StatusCode);
        Assert.Empty(after!.Items);
        Assert.Single(after.SavedItems);
        Assert.Equal(HttpStatusCode.NoContent, remove.StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, removeAgain.StatusCode);
    }
}
