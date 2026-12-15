using Market.Application.Common;
using Market.Application.Modules.Auth.Commands.Register;
using Market.Application.Modules.Catalog.ProductCategories.Queries.List;
using Market.Application.Modules.Catalog.Products.Queries.GetById;
using Market.Application.Modules.Catalog.StockMovements.Queries.List;
using Market.Domain.Entities.Catalog;
using Market.Shared.Dtos;
using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;

namespace Market.Tests.StockMovementTests.IntegrationTests;

[Collection(IntegrationTestCollection.Name)]
public class StockMovementIntegrationTests
{
    private readonly CustomWebApplicationFactory<Program> _factory;

    public StockMovementIntegrationTests(CustomWebApplicationFactory<Program> factory)
    {
        _factory = factory;
    }

    /// <summary>
    /// Creates a product as admin (in the first seeded category) with the given starting stock and returns its id.
    /// </summary>
    private static async Task<int> CreateProductAsync(HttpClient adminClient, int stock)
    {
        var categories = await adminClient.GetFromJsonAsync<PageResult<ListProductCategoriesQueryDto>>("/ProductCategories?onlyEnabled=true");

        var response = await adminClient.PostAsJsonAsync("/Products", new
        {
            Name = $"Stock {Guid.NewGuid():N}",
            Sku = $"T-{Guid.NewGuid():N}",
            Price = 10m,
            StockQuantity = stock,
            CategoryId = categories!.Items[0].Id,
            IsEnabled = true
        });
        response.EnsureSuccessStatusCode();

        var result = await response.Content.ReadFromJsonAsync<Dictionary<string, int>>();
        return result!["id"];
    }

    private Task<HttpClient> EmployeeClientAsync() => _factory.GetAuthenticatedClientAsync(
        CustomWebApplicationFactory<Program>.EmployeeEmail,
        CustomWebApplicationFactory<Program>.EmployeePassword);

    [Fact]
    public async Task Post_Restock_ByEmployee_UpdatesStock_AndHistoryIsNewestFirst()
    {
        // Arrange
        var admin = await _factory.GetAuthenticatedClientAsync();
        var employee = await EmployeeClientAsync();
        var productId = await CreateProductAsync(admin, stock: 5);

        // Act
        var response = await employee.PostAsJsonAsync($"/Products/{productId}/stock-movements",
            new { Type = StockMovementType.Restock, Quantity = 3, Note = "Nova pošiljka" });
        var product = await admin.GetFromJsonAsync<GetProductByIdQueryDto>($"/Products/{productId}");
        var history = await employee.GetFromJsonAsync<PageResult<ListStockMovementsQueryDto>>($"/Products/{productId}/stock-movements");

        // Assert
        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        Assert.Equal(8, product!.StockQuantity);
        Assert.Collection(history!.Items,
            newest =>
            {
                Assert.Equal(StockMovementType.Restock, newest.Type);
                Assert.Equal(8, newest.StockAfter);
                Assert.NotNull(newest.CreatedByName);
            },
            initial =>
            {
                Assert.Equal(StockMovementType.Initial, initial.Type);
                Assert.Equal(5, initial.StockAfter);
            });
    }

    [Fact]
    public async Task Post_CorrectionBelowZero_ShouldReturnConflict()
    {
        // Arrange
        var admin = await _factory.GetAuthenticatedClientAsync();
        var productId = await CreateProductAsync(admin, stock: 1);

        // Act
        var response = await admin.PostAsJsonAsync($"/Products/{productId}/stock-movements",
            new { Type = StockMovementType.Correction, Quantity = -2, Note = "Oštećeno" });

        // Assert
        Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);
        var error = await response.Content.ReadFromJsonAsync<ErrorDto>();
        // (MarketExceptionHandler sends every 409 as "entity.error"; the rule code is checked in the unit test)
        Assert.StartsWith("Zaliha ne može biti negativna", error!.Message);
    }

    [Fact]
    public async Task Post_WithVariant_UpdatesVariantAndTotal_AndHistoryShowsTheVariant()
    {
        // Arrange
        var admin = await _factory.GetAuthenticatedClientAsync();
        var productId = await CreateProductAsync(admin, stock: 5);
        var createVariant = await admin.PostAsJsonAsync($"/Products/{productId}/variants",
            new { Name = "Crna", Sku = $"V-{Guid.NewGuid():N}", Price = 10m });
        var variantId = (await createVariant.Content.ReadFromJsonAsync<Dictionary<string, int>>())!["id"];
        var url = $"/Products/{productId}/stock-movements";

        // Act
        var restock = await admin.PostAsJsonAsync(url, new { VariantId = variantId, Type = StockMovementType.Restock, Quantity = 3 });
        var withoutVariant = await admin.PostAsJsonAsync(url, new { Type = StockMovementType.Restock, Quantity = 3 });
        var delete = await admin.DeleteAsync($"/Products/{productId}/variants/{variantId}");
        var product = await admin.GetFromJsonAsync<GetProductByIdQueryDto>($"/Products/{productId}");
        var history = await admin.GetFromJsonAsync<PageResult<ListStockMovementsQueryDto>>(url);

        // Assert
        Assert.Equal(HttpStatusCode.Created, restock.StatusCode);
        Assert.Equal(HttpStatusCode.Conflict, withoutVariant.StatusCode);
        Assert.Equal(HttpStatusCode.Conflict, delete.StatusCode);
        Assert.Equal(8, product!.StockQuantity);
        Assert.Equal(3, Assert.Single(product.Variants).StockQuantity);
        Assert.Equal(["Crna", null], history!.Items.Select(x => x.VariantName)); // newest first, the initial stock has no option
    }

    [Fact]
    public async Task Put_Product_DoesNotChangeStock()
    {
        // Arrange
        var admin = await _factory.GetAuthenticatedClientAsync();
        var productId = await CreateProductAsync(admin, stock: 4);
        var before = await admin.GetFromJsonAsync<GetProductByIdQueryDto>($"/Products/{productId}");

        // Act: an old client still sends StockQuantity, it is ignored
        var response = await admin.PutAsJsonAsync($"/Products/{productId}", new
        {
            before!.Name,
            before.Sku,
            before.Price,
            before.CategoryId,
            IsEnabled = true,
            StockQuantity = 999
        });
        var after = await admin.GetFromJsonAsync<GetProductByIdQueryDto>($"/Products/{productId}");

        // Assert
        Assert.Equal(HttpStatusCode.NoContent, response.StatusCode);
        Assert.Equal(4, after!.StockQuantity);
    }

    [Fact]
    public async Task Post_StockMovement_ByCustomer_ShouldReturnForbidden()
    {
        // Arrange
        var admin = await _factory.GetAuthenticatedClientAsync();
        var productId = await CreateProductAsync(admin, stock: 1);

        var customer = _factory.CreateClient();
        var register = await customer.PostAsJsonAsync("api/auth/register", new
        {
            Firstname = "Test",
            Lastname = "Kupac",
            Email = $"stock-{Guid.NewGuid():N}@test.local",
            Password = "Customer123!"
        });
        register.EnsureSuccessStatusCode();
        var tokens = await register.Content.ReadFromJsonAsync<RegisterCommandDto>();
        customer.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", tokens!.AccessToken);

        // Act
        var response = await customer.PostAsJsonAsync($"/Products/{productId}/stock-movements",
            new { Type = StockMovementType.Restock, Quantity = 1 });

        // Assert
        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
    }
}
