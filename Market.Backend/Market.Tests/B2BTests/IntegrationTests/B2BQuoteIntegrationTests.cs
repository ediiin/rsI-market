using Market.Application.Common;
using Market.Application.Modules.B2B.B2BQuotes.Queries.GetById;
using Market.Application.Modules.B2B.B2BQuotes.Queries.List;
using Market.Application.Modules.B2B.B2BQuotes.Queries.Preview;
using Market.Application.Modules.Catalog.Products.Queries.List;
using Market.Domain.Entities.B2B;
using System.Net;
using System.Net.Http.Json;

namespace Market.Tests.B2BTests.IntegrationTests;

[Collection(IntegrationTestCollection.Name)]
public class B2BQuoteIntegrationTests
{
    private readonly CustomWebApplicationFactory<Program> _factory;

    public B2BQuoteIntegrationTests(CustomWebApplicationFactory<Program> factory)
    {
        _factory = factory;
    }

    private static async Task<int> GetProductIdAsync(HttpClient client, string name)
    {
        var products = await client.GetFromJsonAsync<PageResult<ListProductsQueryDto>>($"/Products?search={name}");
        return products!.Items.Single(x => x.Name == name).Id;
    }

    [Fact]
    public async Task Preview_WorksWithoutLogin_ButSendingNeedsOne()
    {
        // Arrange
        var visitor = _factory.CreateClient();
        var productId = await GetProductIdAsync(visitor, "Samsung 990 PRO NVMe SSD 2TB");
        var items = new[] { new { ProductId = productId, Quantity = 2 } };

        // Act
        var preview = await visitor.PostAsJsonAsync("/B2BQuotes/preview", new { Items = items });
        var send = await visitor.PostAsJsonAsync("/B2BQuotes", new
        {
            CompanyName = "Firma", CompanyIdNumber = "4200000000001", ContactName = "Kontakt", ContactPhone = "061", Items = items
        });

        // Assert
        Assert.Equal(HttpStatusCode.OK, preview.StatusCode);
        Assert.True((await preview.Content.ReadFromJsonAsync<PreviewB2BQuoteQueryDto>())!.IsMinimumReached);
        Assert.Equal(HttpStatusCode.Unauthorized, send.StatusCode);
    }

    [Fact]
    public async Task Request_SubmitListReadAndCancel_Works()
    {
        // Arrange
        var customer = await _factory.GetAuthenticatedClientAsync("edin@market.local", "Edin123!");
        var employee = await _factory.GetAuthenticatedClientAsync(
            CustomWebApplicationFactory<Program>.EmployeeEmail, CustomWebApplicationFactory<Program>.EmployeePassword);
        var productId = await GetProductIdAsync(customer, "Samsung 990 PRO NVMe SSD 2TB");

        // Act
        var invalid = await customer.PostAsJsonAsync("/B2BQuotes", new { CompanyIdNumber = "123", Items = Array.Empty<object>() });
        var create = await customer.PostAsJsonAsync("/B2BQuotes", new
        {
            CompanyName = "Demo Škola", CompanyIdNumber = "4200000000005", ContactName = "Edin", ContactPhone = "061 000 000",
            Items = new[] { new { ProductId = productId, Quantity = 10 } }
        });
        Assert.Equal(HttpStatusCode.Created, create.StatusCode);
        var id = (await create.Content.ReadFromJsonAsync<Dictionary<string, int>>())!["id"];
        var created = await customer.GetFromJsonAsync<GetB2BQuoteByIdQueryDto>($"/B2BQuotes/{id}");
        var customerList = await customer.GetFromJsonAsync<PageResult<ListB2BQuotesQueryDto>>("/B2BQuotes");
        var employeeSearch = await employee.GetFromJsonAsync<PageResult<ListB2BQuotesQueryDto>>("/B2BQuotes?search=demo škola");
        var foreign = await customer.GetAsync("/B2BQuotes/1");
        var employeeCancel = await employee.PutAsJsonAsync($"/B2BQuotes/{id}/cancel", new { });
        var cancel = await customer.PutAsJsonAsync($"/B2BQuotes/{id}/cancel", new { Note = "Nije više potrebno" });
        var cancelAgain = await customer.PutAsJsonAsync($"/B2BQuotes/{id}/cancel", new { });
        var cancelled = await employee.GetFromJsonAsync<GetB2BQuoteByIdQueryDto>($"/B2BQuotes/{id}");

        // Assert
        Assert.Equal(HttpStatusCode.BadRequest, invalid.StatusCode);
        Assert.Equal(B2BQuoteStatus.Submitted, created!.Status);
        Assert.Equal(created.TotalAmount, created.Items.Sum(x => x.Total));
        Assert.Null(Assert.Single(created.Items).AvailableStock); // the stock is only for the staff
        Assert.Equal(id, Assert.Single(customerList!.Items).Id);
        Assert.Equal(id, Assert.Single(employeeSearch!.Items).Id);
        Assert.Equal(HttpStatusCode.NotFound, foreign.StatusCode); // B2B-0001 from the seeder belongs to Nina
        Assert.Equal(HttpStatusCode.NotFound, employeeCancel.StatusCode);
        Assert.Equal(HttpStatusCode.NoContent, cancel.StatusCode);
        Assert.Equal(HttpStatusCode.Conflict, cancelAgain.StatusCode);
        Assert.Equal(B2BQuoteStatus.Cancelled, cancelled!.Status);
        Assert.NotNull(cancelled.StatusHistory[^1].ChangedByName); // the staff sees who changed it
        Assert.NotNull(Assert.Single(cancelled.Items).AvailableStock); // and the stock
    }

    [Fact]
    public async Task List_SortsByClickedColumn_AndRejectsUnknownColumn()
    {
        // Arrange
        var employee = await _factory.GetAuthenticatedClientAsync(
            CustomWebApplicationFactory<Program>.EmployeeEmail, CustomWebApplicationFactory<Program>.EmployeePassword);

        // Act
        var byAmount = await employee.GetFromJsonAsync<PageResult<ListB2BQuotesQueryDto>>(
            "/B2BQuotes?sortBy=TotalAmount&sortDescending=false&paging.pageSize=100");
        var unknown = await employee.GetAsync("/B2BQuotes?sortBy=99");

        // Assert
        Assert.True(byAmount!.Items.Count >= 2); // the seeder has several requests
        Assert.Equal(byAmount.Items.OrderBy(x => x.TotalAmount).ThenBy(x => x.Id).Select(x => x.Id), byAmount.Items.Select(x => x.Id));
        Assert.Equal(HttpStatusCode.BadRequest, unknown.StatusCode); // ASP.NET does not bind a number that is not in the enum
    }
}
