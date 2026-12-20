using Market.Application.Common;
using Market.Application.Modules.B2B.B2BQuotes.Queries.GetById;
using Market.Application.Modules.Catalog.Products.Queries.List;
using Market.Application.Modules.Sales.Orders.Queries.GetById;
using Market.Domain.Entities.B2B;
using Market.Domain.Entities.Sales;
using System.Net;
using System.Net.Http.Json;

namespace Market.Tests.B2BTests.IntegrationTests;

[Collection(IntegrationTestCollection.Name)]
public class B2BQuoteAcceptIntegrationTests
{
    private readonly CustomWebApplicationFactory<Program> _factory;

    public B2BQuoteAcceptIntegrationTests(CustomWebApplicationFactory<Program> factory)
    {
        _factory = factory;
    }

    /// <summary>The admin sends a request for 7 SSDs and the employee offers all 7; returns the quote ID.</summary>
    private async Task<int> CreateOfferedQuoteAsync(HttpClient admin, HttpClient employee)
    {
        var products = await admin.GetFromJsonAsync<PageResult<ListProductsQueryDto>>("/Products?search=Samsung 990 PRO NVMe SSD 2TB");
        var productId = products!.Items.Single(x => x.Name == "Samsung 990 PRO NVMe SSD 2TB").Id;
        var create = await admin.PostAsJsonAsync("/B2BQuotes", new
        {
            CompanyName = "Test Firma", CompanyIdNumber = "4200000000009", ContactName = "Admin", ContactPhone = "061 000 001",
            Items = new[] { new { ProductId = productId, Quantity = 7 } }
        });
        var id = (await create.Content.ReadFromJsonAsync<Dictionary<string, int>>())!["id"];
        var request = await employee.GetFromJsonAsync<GetB2BQuoteByIdQueryDto>($"/B2BQuotes/{id}");
        var offer = await employee.PutAsJsonAsync($"/B2BQuotes/{id}/offer", new
        {
            ValidDays = 7,
            Items = new[] { new { ItemId = request!.Items[0].Id, OfferedQuantity = 7, DiscountPercent = 0.12m } }
        });
        Assert.Equal(HttpStatusCode.NoContent, offer.StatusCode);

        return id;
    }

    [Fact]
    public async Task Accept_CreatesAnOrder_ThatCannotBeEdited_ButCanBeConfirmed()
    {
        // Arrange
        var admin = await _factory.GetAuthenticatedClientAsync();
        var employee = await _factory.GetAuthenticatedClientAsync(
            CustomWebApplicationFactory<Program>.EmployeeEmail, CustomWebApplicationFactory<Program>.EmployeePassword);
        var id = await CreateOfferedQuoteAsync(admin, employee);

        // Act
        var invalid = await admin.PutAsJsonAsync($"/B2BQuotes/{id}/accept", new { DeliveryMethod = DeliveryMethodType.Courier, PaymentMethod = 2, CurrencyCode = "EUR" });
        var byEmployee = await employee.PutAsJsonAsync($"/B2BQuotes/{id}/accept", new { DeliveryMethod = DeliveryMethodType.StorePickup, PaymentMethod = 2, CurrencyCode = "EUR" });
        var accept = await admin.PutAsJsonAsync($"/B2BQuotes/{id}/accept", new { DeliveryMethod = DeliveryMethodType.StorePickup, PaymentMethod = 2, CurrencyCode = "EUR" });
        var orderId = (await accept.Content.ReadFromJsonAsync<Dictionary<string, int>>())!["orderId"];
        var acceptAgain = await admin.PutAsJsonAsync($"/B2BQuotes/{id}/accept", new { DeliveryMethod = DeliveryMethodType.StorePickup, PaymentMethod = 2, CurrencyCode = "EUR" });
        var order = await admin.GetFromJsonAsync<GetOrderByIdQueryDto>($"/Orders/{orderId}");
        var quote = await admin.GetFromJsonAsync<GetB2BQuoteByIdQueryDto>($"/B2BQuotes/{id}");
        var edit = await admin.PutAsJsonAsync($"/Orders/{orderId}", new
        {
            DeliveryMethod = DeliveryMethodType.StorePickup,
            Items = new[] { new { order!.Items[0].Id, order.Items[0].Product.ProductId, Quantity = 1m } }
        });
        var confirm = await employee.PutAsJsonAsync($"/Orders/{orderId}/change-status", new { NewStatus = OrderStatusType.Confirmed });

        // Assert
        Assert.Equal(HttpStatusCode.BadRequest, invalid.StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, byEmployee.StatusCode);
        Assert.Equal(HttpStatusCode.OK, accept.StatusCode);
        Assert.Equal(HttpStatusCode.Conflict, acceptAgain.StatusCode);
        Assert.Equal(OrderStatusType.Draft, order.Status);
        Assert.Equal(id, order.B2BQuoteId);
        Assert.Equal(0m, order.DeliveryPrice);
        Assert.Equal(quote!.TotalAmount, order.TotalAmount);
        Assert.Equal("EUR", order.Payment!.CurrencyCode);
        Assert.Equal(0.12m, Assert.Single(order.Items).DiscountPercent);
        Assert.Equal(B2BQuoteStatus.Accepted, quote.Status);
        Assert.Equal(orderId, quote.OrderId);
        Assert.Equal(HttpStatusCode.Conflict, edit.StatusCode);
        Assert.Equal(HttpStatusCode.NoContent, confirm.StatusCode);
    }

    [Fact]
    public async Task Decline_ClosesTheOffer()
    {
        // Arrange
        var admin = await _factory.GetAuthenticatedClientAsync();
        var employee = await _factory.GetAuthenticatedClientAsync(
            CustomWebApplicationFactory<Program>.EmployeeEmail, CustomWebApplicationFactory<Program>.EmployeePassword);
        var id = await CreateOfferedQuoteAsync(admin, employee);

        // Act
        var decline = await admin.PutAsJsonAsync($"/B2BQuotes/{id}/decline", new { Note = "Predskupo" });
        var acceptAfter = await admin.PutAsJsonAsync($"/B2BQuotes/{id}/accept", new { DeliveryMethod = DeliveryMethodType.StorePickup, PaymentMethod = 2, CurrencyCode = "EUR" });
        var quote = await admin.GetFromJsonAsync<GetB2BQuoteByIdQueryDto>($"/B2BQuotes/{id}");

        // Assert
        Assert.Equal(HttpStatusCode.NoContent, decline.StatusCode);
        Assert.Equal(HttpStatusCode.Conflict, acceptAfter.StatusCode);
        Assert.Equal(B2BQuoteStatus.Declined, quote!.Status);
        Assert.Equal("Predskupo", quote.StatusHistory[^1].Note);
        Assert.Null(quote.OrderId);
    }
}
