using Market.Application.Common;
using Market.Application.Modules.Catalog.ProductCategories.Queries.List;
using Market.Application.Modules.Catalog.Products.Queries.GetById;
using Market.Application.Modules.Catalog.Products.Queries.List;
using Market.Application.Modules.Catalog.Reviews.Queries.List;
using Market.Domain.Entities.Sales;
using System.Net;
using System.Net.Http.Json;

namespace Market.Tests.ReviewTests.IntegrationTests;

[Collection(IntegrationTestCollection.Name)]
public class ReviewIntegrationTests
{
    // Seeded customers (see DynamicDataSeeder)
    private const string EdinEmail = "edin@market.local";
    private const string EdinPassword = "Edin123!";
    private const string NinaEmail = "nina.bijedic@email.com";
    private const string NinaPassword = "Customer123!";

    private readonly CustomWebApplicationFactory<Program> _factory;

    public ReviewIntegrationTests(CustomWebApplicationFactory<Program> factory)
    {
        _factory = factory;
    }

    private static async Task<int> CreateProductAsync(HttpClient admin, string name)
    {
        var categories = await admin.GetFromJsonAsync<PageResult<ListProductCategoriesQueryDto>>("/ProductCategories?onlyEnabled=true");
        var response = await admin.PostAsJsonAsync("/Products", new
        {
            Name = name,
            Sku = $"REV-{Guid.NewGuid():N}",
            Price = 10m,
            StockQuantity = 10,
            CategoryId = categories!.Items[0].Id
        });
        Assert.Equal(HttpStatusCode.Created, response.StatusCode);

        var result = await response.Content.ReadFromJsonAsync<Dictionary<string, int>>();
        return result!["id"];
    }

    /// <summary>
    /// The customer orders the product and the administrator takes the order through all statuses to Completed.
    /// </summary>
    private static async Task BuyProductAsync(HttpClient admin, HttpClient customer, int productId)
    {
        var response = await customer.PostAsJsonAsync("/Orders", new { DeliveryMethod = 2, PaymentMethod = 2, CurrencyCode = "BAM", Items = new[] { new { ProductId = productId, Quantity = 1 } } });
        response.EnsureSuccessStatusCode();
        var order = await response.Content.ReadFromJsonAsync<Dictionary<string, int>>();

        foreach (var status in new[] { OrderStatusType.Confirmed, OrderStatusType.Paid, OrderStatusType.Completed })
        {
            var change = await admin.PutAsJsonAsync($"/Orders/{order!["id"]}/change-status", new { NewStatus = (int)status });
            change.EnsureSuccessStatusCode();
        }
    }

    [Fact]
    public async Task Review_CreateUpdateDelete_WorksEndToEnd()
    {
        // Arrange
        var admin = await _factory.GetAuthenticatedClientAsync();
        var edin = await _factory.GetAuthenticatedClientAsync(EdinEmail, EdinPassword);
        var productId = await CreateProductAsync(admin, "Review product");
        var body = new { ProductId = productId, Rating = 4, Comment = "Dobro" };

        // Act
        var beforeBuying = await edin.PostAsJsonAsync("/Reviews", body);
        await BuyProductAsync(admin, edin, productId);
        var create = await edin.PostAsJsonAsync("/Reviews", body);
        var duplicate = await edin.PostAsJsonAsync("/Reviews", body);
        var id = (await create.Content.ReadFromJsonAsync<Dictionary<string, int>>())!["id"];
        var invalidUpdate = await edin.PutAsJsonAsync($"/Reviews/{id}", new { Rating = 6 });
        var update = await edin.PutAsJsonAsync($"/Reviews/{id}", new { Rating = 2, Comment = "Pokvarilo se" });
        var afterUpdate = await edin.GetFromJsonAsync<PageResult<ListReviewsQueryDto>>($"/Reviews?productId={productId}");
        var delete = await edin.DeleteAsync($"/Reviews/{id}");
        var afterDelete = await edin.GetFromJsonAsync<PageResult<ListReviewsQueryDto>>($"/Reviews?productId={productId}");

        // Assert
        Assert.Equal(HttpStatusCode.Conflict, beforeBuying.StatusCode);
        Assert.Equal(HttpStatusCode.Created, create.StatusCode);
        Assert.Equal(HttpStatusCode.Conflict, duplicate.StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, invalidUpdate.StatusCode);
        Assert.Equal(HttpStatusCode.NoContent, update.StatusCode);
        var review = Assert.Single(afterUpdate!.Items);
        Assert.Equal(2, review.Rating);
        Assert.Equal("Pokvarilo se", review.Comment);
        Assert.Equal("Edin A.", review.AuthorName);
        Assert.True(review.IsMine);
        Assert.Equal(HttpStatusCode.NoContent, delete.StatusCode);
        Assert.Empty(afterDelete!.Items);
    }

    [Fact]
    public async Task Product_ShowsAverageRatingAndCount_WithoutDeletedReviews()
    {
        // Arrange
        var admin = await _factory.GetAuthenticatedClientAsync();
        var edin = await _factory.GetAuthenticatedClientAsync(EdinEmail, EdinPassword);
        var nina = await _factory.GetAuthenticatedClientAsync(NinaEmail, NinaPassword);
        var name = $"Rating {Guid.NewGuid():N}";
        var productId = await CreateProductAsync(admin, name);
        await BuyProductAsync(admin, edin, productId);
        await BuyProductAsync(admin, nina, productId);

        // Act
        var noReviews = await edin.GetFromJsonAsync<GetProductByIdQueryDto>($"/Products/{productId}");
        var create = await edin.PostAsJsonAsync("/Reviews", new { ProductId = productId, Rating = 5 });
        await nina.PostAsJsonAsync("/Reviews", new { ProductId = productId, Rating = 2 });
        var twoReviews = await edin.GetFromJsonAsync<GetProductByIdQueryDto>($"/Products/{productId}");
        var list = await edin.GetFromJsonAsync<PageResult<ListProductsQueryDto>>($"/Products?search={name}");
        var onlyFive = await nina.GetFromJsonAsync<PageResult<ListReviewsQueryDto>>($"/Reviews?productId={productId}&rating=5");

        var id = (await create.Content.ReadFromJsonAsync<Dictionary<string, int>>())!["id"];
        var ninaUpdatesEdins = await nina.PutAsJsonAsync($"/Reviews/{id}", new { Rating = 1 });
        var adminDelete = await admin.DeleteAsync($"/Reviews/{id}");
        var afterDelete = await edin.GetFromJsonAsync<GetProductByIdQueryDto>($"/Products/{productId}");

        // Assert
        Assert.Null(noReviews!.AverageRating);
        Assert.Equal(0, noReviews.ReviewCount);
        Assert.Equal(3.5, twoReviews!.AverageRating);
        Assert.Equal(2, twoReviews.ReviewCount);
        Assert.Equal(3.5, Assert.Single(list!.Items).AverageRating);
        Assert.False(Assert.Single(onlyFive!.Items).IsMine);
        Assert.Equal(HttpStatusCode.Forbidden, ninaUpdatesEdins.StatusCode);
        Assert.Equal(HttpStatusCode.NoContent, adminDelete.StatusCode);
        Assert.Equal(2, afterDelete!.AverageRating);
        Assert.Equal(1, afterDelete.ReviewCount);
    }

    [Fact]
    public async Task Visitor_CanReadButNotWrite()
    {
        // Arrange
        var admin = await _factory.GetAuthenticatedClientAsync();
        var productId = await CreateProductAsync(admin, "Visitor product");
        var anonymous = _factory.CreateClient();

        // Act
        var read = await anonymous.GetAsync($"/Reviews?productId={productId}");
        var unknownProduct = await anonymous.GetAsync("/Reviews?productId=999999");
        var write = await anonymous.PostAsJsonAsync("/Reviews", new { ProductId = productId, Rating = 5 });

        // Assert
        Assert.Equal(HttpStatusCode.OK, read.StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, unknownProduct.StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, write.StatusCode);
    }
}
