using Market.Application.Abstractions;
using Market.Application.Common;
using Market.Application.Modules.Buyback.BuybackRequests.Queries.GetById;
using Market.Application.Modules.Buyback.BuybackRequests.Queries.List;
using Market.Application.Modules.Catalog.ProductCategories.Queries.List;
using Market.Application.Modules.Catalog.Products.Queries.GetById;
using Market.Domain.Entities.Buyback;
using Market.Domain.Entities.Catalog;
using Microsoft.Extensions.DependencyInjection;
using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;

namespace Market.Tests.BuybackTests.IntegrationTests;

[Collection(IntegrationTestCollection.Name)]
public class BuybackRequestIntegrationTests
{
    // Smallest valid PNG: 1×1 transparent pixel.
    private static readonly byte[] OnePixelPng = Convert.FromBase64String(
        "iVBORw0KGgoAAAANSUhEUgAAAAEAAAABCAYAAAAfFcSJAAAADUlEQVR42mNkYPhfDwAChwGA60e6kgAAAABJRU5ErkJggg==");

    private readonly CustomWebApplicationFactory<Program> _factory;

    public BuybackRequestIntegrationTests(CustomWebApplicationFactory<Program> factory)
    {
        _factory = factory;
    }

    private static async Task<MultipartFormDataContent> NewFormAsync(HttpClient client, int photoCount)
    {
        var categories = await client.GetFromJsonAsync<PageResult<ListProductCategoriesQueryDto>>("/ProductCategories?onlyEnabled=true");

        var form = new MultipartFormDataContent
        {
            { new StringContent(categories!.Items[0].Id.ToString()), "productCategoryId" },
            { new StringContent("PlayStation 5"), "deviceName" },
            { new StringContent("Ispravno"), "description" },
            { new StringContent("4"), "customerConditionGrade" },
            { new StringContent("450.50"), "expectedPrice" }
        };

        for (var i = 0; i < photoCount; i++)
        {
            var file = new ByteArrayContent(OnePixelPng);
            file.Headers.ContentType = new MediaTypeHeaderValue("image/png");
            form.Add(file, "photos", $"photo{i}.png");
        }

        return form;
    }

    [Fact]
    public async Task Request_SubmitListReadAndCancel_Works()
    {
        // Arrange
        var customer = await _factory.GetAuthenticatedClientAsync("edin@market.local", "Edin123!");
        var employee = await _factory.GetAuthenticatedClientAsync(
            CustomWebApplicationFactory<Program>.EmployeeEmail, CustomWebApplicationFactory<Program>.EmployeePassword);
        using var form = await NewFormAsync(customer, photoCount: 4);

        // Act
        var createResponse = await customer.PostAsync("/BuybackRequests", form);
        Assert.Equal(HttpStatusCode.Created, createResponse.StatusCode);
        var id = (await createResponse.Content.ReadFromJsonAsync<Dictionary<string, int>>())!["id"];
        var created = await customer.GetFromJsonAsync<GetBuybackRequestByIdQueryDto>($"/BuybackRequests/{id}");
        var photoResponse = await customer.GetAsync(created!.PhotoUrls[0]);
        var customerList = await customer.GetFromJsonAsync<PageResult<ListBuybackRequestsQueryDto>>("/BuybackRequests");
        var employeeList = await employee.GetFromJsonAsync<PageResult<ListBuybackRequestsQueryDto>>("/BuybackRequests");
        var employeeCancel = await employee.PutAsJsonAsync($"/BuybackRequests/{id}/cancel", new { });
        var cancel = await customer.PutAsJsonAsync($"/BuybackRequests/{id}/cancel", new { Note = "Predomislio sam se" });
        var cancelAgain = await customer.PutAsJsonAsync($"/BuybackRequests/{id}/cancel", new { });
        var cancelled = await customer.GetFromJsonAsync<GetBuybackRequestByIdQueryDto>($"/BuybackRequests/{id}");

        // The photos are real files in wwwroot/uploads, so the test removes them.
        var storage = _factory.Services.GetRequiredService<IFileStorage>();
        foreach (var url in created.PhotoUrls)
            await storage.DeleteAsync(url);

        // Assert
        Assert.Equal(450.50m, created.ExpectedPrice);
        Assert.Equal(4, created.PhotoUrls.Count);
        Assert.Equal(HttpStatusCode.OK, photoResponse.StatusCode);
        Assert.Equal(id, Assert.Single(customerList!.Items).Id);
        Assert.Equal(4, employeeList!.Items.Count); // 3 seeded requests + this one
        Assert.Equal(HttpStatusCode.NotFound, employeeCancel.StatusCode);
        Assert.Equal(HttpStatusCode.NoContent, cancel.StatusCode);
        Assert.Equal(HttpStatusCode.Conflict, cancelAgain.StatusCode);
        Assert.Equal(BuybackStatus.Cancelled, cancelled!.Status);
        Assert.Equal(2, cancelled.StatusHistory.Count);
    }

    [Fact]
    public async Task Review_EmployeeApprovesSeededRequest_OnlyOnce()
    {
        // Arrange: BUY-0001 from the seeder waits for a review
        var customer = await _factory.GetAuthenticatedClientAsync("edin@market.local", "Edin123!");
        var employee = await _factory.GetAuthenticatedClientAsync(
            CustomWebApplicationFactory<Program>.EmployeeEmail, CustomWebApplicationFactory<Program>.EmployeePassword);
        var list = await employee.GetFromJsonAsync<PageResult<ListBuybackRequestsQueryDto>>("/BuybackRequests?search=buy-0001");
        var id = Assert.Single(list!.Items).Id;

        // Act
        var byCustomer = await customer.PutAsJsonAsync($"/BuybackRequests/{id}/pre-approve", new { EstimatedPrice = 100 });
        var withoutReason = await employee.PutAsJsonAsync($"/BuybackRequests/{id}/reject", new { });
        var approve = await employee.PutAsJsonAsync($"/BuybackRequests/{id}/pre-approve", new { EstimatedPrice = 100, Note = "Ponesite i punjač" });
        var rejectAfter = await employee.PutAsJsonAsync($"/BuybackRequests/{id}/reject", new { Reason = "Predomislili smo se" });
        var request = await employee.GetFromJsonAsync<GetBuybackRequestByIdQueryDto>($"/BuybackRequests/{id}");

        // Assert
        Assert.Equal(HttpStatusCode.Forbidden, byCustomer.StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, withoutReason.StatusCode);
        Assert.Equal(HttpStatusCode.NoContent, approve.StatusCode);
        Assert.Equal(HttpStatusCode.Conflict, rejectAfter.StatusCode);
        Assert.Equal(BuybackStatus.PreApproved, request!.Status);
        Assert.Equal(100m, request.EstimatedPrice);
        Assert.Equal("Ponesite i punjač", request.StatusHistory[^1].Note);
    }

    [Fact]
    public async Task CreateProduct_FromSeededCompletedRequest_OnlyOnce()
    {
        // Arrange: BUY-0003 from the seeder is bought, but not yet in the catalog
        var customer = await _factory.GetAuthenticatedClientAsync("edin@market.local", "Edin123!");
        var employee = await _factory.GetAuthenticatedClientAsync(
            CustomWebApplicationFactory<Program>.EmployeeEmail, CustomWebApplicationFactory<Program>.EmployeePassword);
        var list = await employee.GetFromJsonAsync<PageResult<ListBuybackRequestsQueryDto>>("/BuybackRequests?search=buy-0003");
        var id = Assert.Single(list!.Items).Id;
        MultipartFormDataContent NewProductForm(int photoCount)
        {
            var form = new MultipartFormDataContent
            {
                { new StringContent("Razer BlackWidow V3"), "name" },
                { new StringContent("119.90"), "price" },
                { new StringContent("6"), "warrantyMonths" }
            };
            for (var i = 0; i < photoCount; i++)
            {
                var file = new ByteArrayContent(OnePixelPng);
                file.Headers.ContentType = new MediaTypeHeaderValue("image/png");
                form.Add(file, "photos", $"photo{i}.png");
            }
            return form;
        }

        // Act
        var byCustomer = await customer.PostAsync($"/BuybackRequests/{id}/product", NewProductForm(1));
        var withoutPhotos = await employee.PostAsync($"/BuybackRequests/{id}/product", NewProductForm(0));
        var create = await employee.PostAsync($"/BuybackRequests/{id}/product", NewProductForm(2));
        Assert.Equal(HttpStatusCode.Created, create.StatusCode);
        var productId = (await create.Content.ReadFromJsonAsync<Dictionary<string, int>>())!["id"];
        var createAgain = await employee.PostAsync($"/BuybackRequests/{id}/product", NewProductForm(1));
        var product = await _factory.CreateClient().GetFromJsonAsync<GetProductByIdQueryDto>(create.Headers.Location);
        var request = await employee.GetFromJsonAsync<GetBuybackRequestByIdQueryDto>($"/BuybackRequests/{id}");

        // The photos are real files in wwwroot/uploads, so the test removes them.
        var storage = _factory.Services.GetRequiredService<IFileStorage>();
        foreach (var image in product!.Images)
            await storage.DeleteAsync(image.ImageUrl);

        // Assert
        Assert.Equal(HttpStatusCode.Forbidden, byCustomer.StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, withoutPhotos.StatusCode);
        Assert.Contains("Potrebno je od 1 do 8 slika.", await withoutPhotos.Content.ReadAsStringAsync());
        Assert.Equal(HttpStatusCode.Conflict, createAgain.StatusCode);
        Assert.Equal(productId, product.Id);
        Assert.Equal(119.90m, product.Price);
        Assert.Equal("BUY-0003", product.Sku);
        Assert.Equal(ProductCondition.Used, product.Condition);
        Assert.Equal(1, product.StockQuantity);
        Assert.Equal(2, product.Images.Count);
        Assert.Equal(BuybackStatus.Listed, request!.Status);
        Assert.Equal(productId, request.ProductId);
    }

    [Fact]
    public async Task Post_ThreePhotos_ReturnsErrorOnPhotos()
    {
        // Arrange
        var customer = await _factory.GetAuthenticatedClientAsync("edin@market.local", "Edin123!");
        using var form = await NewFormAsync(customer, photoCount: 3);

        // Act
        var response = await customer.PostAsync("/BuybackRequests", form);
        var body = await response.Content.ReadAsStringAsync();

        // Assert
        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Contains("\"photos\"", body);
        Assert.Contains("Potrebno je od 4 do 8 slika.", body);
    }

    [Fact]
    public async Task Post_WithoutLogin_Returns401()
    {
        // Arrange
        var anonymous = _factory.CreateClient();
        using var form = new MultipartFormDataContent { { new StringContent("PlayStation 5"), "deviceName" } };

        // Act
        var response = await anonymous.PostAsync("/BuybackRequests", form);

        // Assert
        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }
}
