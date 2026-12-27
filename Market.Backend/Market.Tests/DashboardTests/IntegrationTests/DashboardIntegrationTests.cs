using Market.Application.Common;
using Market.Application.Modules.Catalog.Products.Queries.List;
using Market.Application.Modules.Dashboard.Queries.GetPerformance;
using Market.Application.Modules.Dashboard.Queries.GetSales;
using Market.Application.Modules.Dashboard.Queries.GetWaiting;
using Market.Application.Modules.Dashboard.Queries.ListSalesByCustomer;
using Market.Application.Modules.Dashboard.Queries.ListSalesByProduct;
using System.Net;
using System.Net.Http.Json;

namespace Market.Tests.DashboardTests.IntegrationTests;

[Collection(IntegrationTestCollection.Name)]
public class DashboardIntegrationTests
{
    private readonly CustomWebApplicationFactory<Program> _factory;

    public DashboardIntegrationTests(CustomWebApplicationFactory<Program> factory)
    {
        _factory = factory;
    }

    [Fact]
    public async Task Get_Sales_OnlyForTheAdmin()
    {
        // Arrange
        var visitor = _factory.CreateClient();
        var customer = await _factory.GetAuthenticatedClientAsync("edin@market.local", "Edin123!");
        var employee = await _factory.GetAuthenticatedClientAsync(
            CustomWebApplicationFactory<Program>.EmployeeEmail, CustomWebApplicationFactory<Program>.EmployeePassword);
        var admin = await _factory.GetAuthenticatedClientAsync();

        // Act
        var byVisitor = await visitor.GetAsync("/Dashboard/sales");
        var byCustomer = await customer.GetAsync("/Dashboard/sales");
        var byEmployee = await employee.GetAsync("/Dashboard/sales");
        var unknownPeriod = await admin.GetAsync("/Dashboard/sales?period=9");
        var result = await admin.GetFromJsonAsync<GetSalesDashboardQueryDto>("/Dashboard/sales");

        // Assert
        Assert.Equal(HttpStatusCode.Unauthorized, byVisitor.StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, byCustomer.StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, byEmployee.StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, unknownPeriod.StatusCode);

        // The seeder has paid orders from the last 30 days (the default period).
        Assert.Equal(30, result!.RevenueChart.Count);
        Assert.True(result.Revenue.Current > 0);
        Assert.Equal(result.Revenue.Current, result.RevenueChart.Sum(x => x.Revenue));
        Assert.Equal(result.Revenue.Current, result.RevenueByCategory.Sum(x => x.Revenue));
    }

    [Theory]
    [InlineData("/Dashboard/waiting")]
    [InlineData("/Dashboard/performance")]
    [InlineData("/Dashboard/sales-by-product")]
    [InlineData("/Dashboard/sales-by-customer")]
    public async Task Get_OtherParts_OnlyForTheAdmin(string url)
    {
        // Arrange
        var visitor = _factory.CreateClient();
        var employee = await _factory.GetAuthenticatedClientAsync(
            CustomWebApplicationFactory<Program>.EmployeeEmail, CustomWebApplicationFactory<Program>.EmployeePassword);
        var admin = await _factory.GetAuthenticatedClientAsync();

        // Act
        var byVisitor = await visitor.GetAsync(url);
        var byEmployee = await employee.GetAsync(url);
        var byAdmin = await admin.GetAsync(url);

        // Assert
        Assert.Equal(HttpStatusCode.Unauthorized, byVisitor.StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, byEmployee.StatusCode);
        Assert.Equal(HttpStatusCode.OK, byAdmin.StatusCode);
    }

    [Fact]
    public async Task Get_Reports_HaveTheSameRevenueAsTheDashboard()
    {
        // Arrange
        var admin = await _factory.GetAuthenticatedClientAsync();

        // Act
        var sales = await admin.GetFromJsonAsync<GetSalesDashboardQueryDto>("/Dashboard/sales");
        var products = await admin.GetFromJsonAsync<PageResult<ListSalesByProductQueryDto>>("/Dashboard/sales-by-product?paging.pageSize=100&sortBy=Quantity");
        var customers = await admin.GetFromJsonAsync<PageResult<ListSalesByCustomerQueryDto>>("/Dashboard/sales-by-customer?paging.pageSize=100");
        var longSearch = await admin.GetAsync($"/Dashboard/sales-by-product?search={new string('a', 201)}");
        var unknownColumn = await admin.GetAsync("/Dashboard/sales-by-customer?sortBy=9");

        // Assert
        Assert.True(sales!.Revenue.Current > 0);
        Assert.Equal(sales.Revenue.Current, products!.Items.Sum(x => x.Revenue));
        Assert.Equal(sales.Revenue.Current, customers!.Items.Sum(x => x.Revenue));
        Assert.Equal(HttpStatusCode.BadRequest, longSearch.StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, unknownColumn.StatusCode);
    }

    [Fact]
    public async Task Get_WaitingAndPerformance_ReturnTheSeededData()
    {
        // Arrange
        var admin = await _factory.GetAuthenticatedClientAsync();

        // Act
        var waiting = await admin.GetFromJsonAsync<GetWaitingDashboardQueryDto>("/Dashboard/waiting");
        var lowStock = await admin.GetFromJsonAsync<PageResult<ListProductsQueryDto>>("/Products?onlyLowStock=true");
        var performance = await admin.GetFromJsonAsync<GetPerformanceDashboardQueryDto>("/Dashboard/performance");

        // Assert: the number is the same as in the list it opens, and the seeder has finished work from the last 30 days
        Assert.Equal(lowStock!.TotalItems, waiting!.LowStockProducts);
        Assert.True(waiting.NewOrders > 0);
        Assert.True(performance!.OrderCompletionHours > 0);
        Assert.True(performance.B2BAnswerHours > 0);
        Assert.True(performance.BuybackAnswerHours > 0);
    }
}
