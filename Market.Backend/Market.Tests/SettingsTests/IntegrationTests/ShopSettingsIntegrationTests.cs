using Market.Application.Common;
using Market.Application.Modules.Catalog.Products.Queries.List;
using Market.Application.Modules.Settings.ShopSettings.Queries.Get;
using System.Net;
using System.Net.Http.Json;

namespace Market.Tests.SettingsTests.IntegrationTests;

[Collection(IntegrationTestCollection.Name)]
public class ShopSettingsIntegrationTests
{
    private readonly CustomWebApplicationFactory<Program> _factory;

    public ShopSettingsIntegrationTests(CustomWebApplicationFactory<Program> factory)
    {
        _factory = factory;
    }

    [Fact]
    public async Task Settings_EveryoneCanRead_ButOnlyAdminCanChange()
    {
        // Arrange
        var visitor = _factory.CreateClient();
        var customer = await _factory.GetAuthenticatedClientAsync("edin@market.local", "Edin123!");
        var employee = await _factory.GetAuthenticatedClientAsync(
            CustomWebApplicationFactory<Program>.EmployeeEmail, CustomWebApplicationFactory<Program>.EmployeePassword);
        var admin = await _factory.GetAuthenticatedClientAsync();
        var original = await visitor.GetFromJsonAsync<GetShopSettingsQueryDto>("/Settings");
        var changes = new { CourierPrice = 8.5m, LowStockThreshold = 6 };

        try
        {
            // Act
            var byVisitor = await visitor.PutAsJsonAsync("/Settings", changes);
            var byCustomer = await customer.PutAsJsonAsync("/Settings", changes);
            var byEmployee = await employee.PutAsJsonAsync("/Settings", changes);
            var empty = await admin.PutAsJsonAsync("/Settings", new { });
            var unchanged = await visitor.GetFromJsonAsync<GetShopSettingsQueryDto>("/Settings");
            var byAdmin = await admin.PutAsJsonAsync("/Settings", changes);
            var changed = await visitor.GetFromJsonAsync<GetShopSettingsQueryDto>("/Settings");
            var lowStock = await visitor.GetFromJsonAsync<PageResult<ListProductsQueryDto>>("/Products?onlyLowStock=true&paging.pageSize=100");

            // Assert
            Assert.Equal(HttpStatusCode.Unauthorized, byVisitor.StatusCode);
            Assert.Equal(HttpStatusCode.Forbidden, byCustomer.StatusCode);
            Assert.Equal(HttpStatusCode.Forbidden, byEmployee.StatusCode);
            Assert.Equal(HttpStatusCode.BadRequest, empty.StatusCode);
            Assert.Equal(original!.CourierPrice, unchanged!.CourierPrice);
            Assert.Equal(HttpStatusCode.NoContent, byAdmin.StatusCode);
            Assert.Equal((8.5m, 6), (changed!.CourierPrice, changed.LowStockThreshold));
            Assert.All(lowStock!.Items, x => Assert.True(x.IsLowStock && x.StockQuantity <= 6));
        }
        finally
        {
            // The other tests share this database and expect the original courier price.
            await admin.PutAsJsonAsync("/Settings", new { original!.CourierPrice, original.LowStockThreshold });
        }
    }
}
