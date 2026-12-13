using Market.Application.Common;
using Market.Application.Modules.Catalog.Discounts.Queries.GetById;
using Market.Application.Modules.Catalog.Discounts.Queries.List;
using Market.Application.Modules.Catalog.ProductCategories.Queries.List;
using System.Net;
using System.Net.Http.Json;

namespace Market.Tests.DiscountTests.IntegrationTests;

[Collection(IntegrationTestCollection.Name)]
public class DiscountIntegrationTests
{
    private static readonly DateTime Start = new(2026, 12, 20, 0, 0, 0, DateTimeKind.Utc);
    private static readonly DateTime End = new(2026, 12, 31, 0, 0, 0, DateTimeKind.Utc);

    private readonly CustomWebApplicationFactory<Program> _factory;

    public DiscountIntegrationTests(CustomWebApplicationFactory<Program> factory)
    {
        _factory = factory;
    }

    // The discounts are switched off, so they cannot change prices in other tests that share the database.
    private static async Task<int> CreateDiscountAsync(HttpClient admin, string name, int? categoryId = null)
    {
        var response = await admin.PostAsJsonAsync("/Discounts", new
        {
            Name = name,
            Percent = 10,
            CategoryId = categoryId,
            StartsAtUtc = Start,
            EndsAtUtc = End,
            IsActive = false
        });
        Assert.Equal(HttpStatusCode.Created, response.StatusCode);

        var result = await response.Content.ReadFromJsonAsync<Dictionary<string, int>>();
        return result!["id"];
    }

    [Fact]
    public async Task Discount_CreateUpdateDelete_WorksEndToEnd()
    {
        // Arrange
        var admin = await _factory.GetAuthenticatedClientAsync();
        var categories = await admin.GetFromJsonAsync<PageResult<ListProductCategoriesQueryDto>>("/ProductCategories?onlyEnabled=true");
        var category = categories!.Items[0];
        var id = await CreateDiscountAsync(admin, "Akcija", category.Id);

        // Act
        var afterCreate = await admin.GetFromJsonAsync<GetDiscountByIdQueryDto>($"/Discounts/{id}");
        var update = await admin.PutAsJsonAsync($"/Discounts/{id}", new
        {
            Name = "Nova akcija",
            Percent = 25,
            StartsAtUtc = Start,
            EndsAtUtc = End.AddDays(5),
            IsActive = false
        });
        var afterUpdate = await admin.GetFromJsonAsync<GetDiscountByIdQueryDto>($"/Discounts/{id}");
        var delete = await admin.DeleteAsync($"/Discounts/{id}");
        var afterDelete = await admin.GetAsync($"/Discounts/{id}");

        // Assert
        Assert.Equal(category.Name, afterCreate!.CategoryName);
        Assert.Null(afterCreate.ProductName);
        Assert.Equal(HttpStatusCode.NoContent, update.StatusCode);
        Assert.Equal("Nova akcija", afterUpdate!.Name);
        Assert.Equal(25, afterUpdate.Percent);
        Assert.Null(afterUpdate.CategoryId);
        Assert.Equal(End.AddDays(5), afterUpdate.EndsAtUtc);
        Assert.Equal(HttpStatusCode.NoContent, delete.StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, afterDelete.StatusCode);
    }

    [Fact]
    public async Task Put_InvalidPercent_ShouldReturnBadRequest()
    {
        // Arrange
        var admin = await _factory.GetAuthenticatedClientAsync();
        var id = await CreateDiscountAsync(admin, "Akcija");

        // Act: goes through the whole pipeline, so it also proves that a validator is registered for Update
        var response = await admin.PutAsJsonAsync($"/Discounts/{id}", new { Name = "Akcija", Percent = 500, StartsAtUtc = Start, IsActive = false });

        // Assert
        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [Fact]
    public async Task List_SearchAndIsActive_FilterOnServer()
    {
        // Arrange
        var admin = await _factory.GetAuthenticatedClientAsync();
        var name = $"Search {Guid.NewGuid():N}";
        var id = await CreateDiscountAsync(admin, name);

        // Act
        var switchedOff = await admin.GetFromJsonAsync<PageResult<ListDiscountsQueryDto>>($"/Discounts?search={name.ToUpper()}&isActive=false");
        var switchedOn = await admin.GetFromJsonAsync<PageResult<ListDiscountsQueryDto>>($"/Discounts?search={name}&isActive=true");

        // Assert
        Assert.Equal(id, Assert.Single(switchedOff!.Items).Id);
        Assert.Empty(switchedOn!.Items);
    }

    [Fact]
    public async Task List_WithoutAdminRole_IsRejected()
    {
        // Arrange
        var anonymous = _factory.CreateClient();
        var employee = await _factory.GetAuthenticatedClientAsync(
            CustomWebApplicationFactory<Program>.EmployeeEmail, CustomWebApplicationFactory<Program>.EmployeePassword);

        // Act
        var anonymousResponse = await anonymous.GetAsync("/Discounts");
        var employeeResponse = await employee.GetAsync("/Discounts");

        // Assert
        Assert.Equal(HttpStatusCode.Unauthorized, anonymousResponse.StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, employeeResponse.StatusCode);
    }
}
