using Market.Application.Common;
using Market.Application.Modules.B2B.B2BQuotes.Queries.GetById;
using Market.Application.Modules.B2B.B2BQuotes.Queries.List;
using Market.Application.Modules.Catalog.Products.Queries.List;
using Market.Domain.Entities.B2B;
using System.Net;
using System.Net.Http.Json;

namespace Market.Tests.B2BTests.IntegrationTests;

[Collection(IntegrationTestCollection.Name)]
public class B2BQuoteReviewIntegrationTests
{
    private readonly CustomWebApplicationFactory<Program> _factory;

    public B2BQuoteReviewIntegrationTests(CustomWebApplicationFactory<Program> factory)
    {
        _factory = factory;
    }

    private Task<HttpClient> GetEmployeeAsync()
    {
        return _factory.GetAuthenticatedClientAsync(
            CustomWebApplicationFactory<Program>.EmployeeEmail, CustomWebApplicationFactory<Program>.EmployeePassword);
    }

    [Fact]
    public async Task Offer_ByEmployee_Works_AndOnlyOnce()
    {
        // Arrange: B2B-0001 from the seeder (Nina, Submitted)
        var employee = await GetEmployeeAsync();
        var customer = await _factory.GetAuthenticatedClientAsync("edin@market.local", "Edin123!");
        var list = await employee.GetFromJsonAsync<PageResult<ListB2BQuotesQueryDto>>("/B2BQuotes?search=B2B-0001");
        var id = Assert.Single(list!.Items).Id;
        var request = await employee.GetFromJsonAsync<GetB2BQuoteByIdQueryDto>($"/B2BQuotes/{id}");
        var items = request!.Items
            .Select(x => new { ItemId = x.Id, OfferedQuantity = 5, DiscountPercent = x.DiscountPercent!.Value + 0.02m })
            .ToArray();

        // Act
        var byCustomer = await customer.PutAsJsonAsync($"/B2BQuotes/{id}/offer", new { ValidDays = 14, Items = items });
        var invalid = await employee.PutAsJsonAsync($"/B2BQuotes/{id}/offer", new { ValidDays = 0, Items = items });
        var offer = await employee.PutAsJsonAsync($"/B2BQuotes/{id}/offer", new { ValidDays = 14, Note = "Dostava za 7 dana", Items = items });
        var offerAgain = await employee.PutAsJsonAsync($"/B2BQuotes/{id}/offer", new { ValidDays = 14, Items = items });
        var offered = await employee.GetFromJsonAsync<GetB2BQuoteByIdQueryDto>($"/B2BQuotes/{id}");

        // Assert
        Assert.Equal(HttpStatusCode.Forbidden, byCustomer.StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, invalid.StatusCode);
        Assert.Equal(HttpStatusCode.NoContent, offer.StatusCode);
        Assert.Equal(HttpStatusCode.Conflict, offerAgain.StatusCode);
        Assert.Equal(B2BQuoteStatus.Offered, offered!.Status);
        Assert.NotNull(offered.ValidUntilUtc);
        Assert.All(offered.Items, x => Assert.Equal(5, x.OfferedQuantity));
        Assert.Equal(offered.TotalAmount, offered.Items.Sum(x => x.Total));
        Assert.Equal("Dostava za 7 dana", offered.StatusHistory[^1].Note);
    }

    [Fact]
    public async Task Reject_ByEmployee_NeedsAReason()
    {
        // Arrange: the admin sends a request, so the employee can review it
        var admin = await _factory.GetAuthenticatedClientAsync();
        var employee = await GetEmployeeAsync();
        var products = await admin.GetFromJsonAsync<PageResult<ListProductsQueryDto>>("/Products?search=Samsung 990 PRO NVMe SSD 2TB");
        var productId = products!.Items.Single(x => x.Name == "Samsung 990 PRO NVMe SSD 2TB").Id;
        var create = await admin.PostAsJsonAsync("/B2BQuotes", new
        {
            CompanyName = "Test Firma", CompanyIdNumber = "4200000000009", ContactName = "Admin", ContactPhone = "061 000 001",
            Items = new[] { new { ProductId = productId, Quantity = 7 } }
        });
        var id = (await create.Content.ReadFromJsonAsync<Dictionary<string, int>>())!["id"];

        // Act
        var withoutReason = await employee.PutAsJsonAsync($"/B2BQuotes/{id}/reject", new { Reason = "" });
        var reject = await employee.PutAsJsonAsync($"/B2BQuotes/{id}/reject", new { Reason = "Ne radimo s ovim dobavljačem" });
        var rejected = await admin.GetFromJsonAsync<GetB2BQuoteByIdQueryDto>($"/B2BQuotes/{id}");

        // Assert
        Assert.Equal(HttpStatusCode.Created, create.StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, withoutReason.StatusCode);
        Assert.Equal(HttpStatusCode.NoContent, reject.StatusCode);
        Assert.Equal(B2BQuoteStatus.Rejected, rejected!.Status);
        Assert.Equal("Ne radimo s ovim dobavljačem", rejected.StatusHistory[^1].Note);
    }
}
