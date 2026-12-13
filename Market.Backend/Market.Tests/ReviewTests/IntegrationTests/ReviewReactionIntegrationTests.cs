using Market.Application.Common;
using Market.Application.Modules.Catalog.Products.Queries.List;
using Market.Application.Modules.Catalog.Reviews.Queries.List;
using System.Net;
using System.Net.Http.Json;

namespace Market.Tests.ReviewTests.IntegrationTests;

/// <summary>
/// Uses the seeded review that Nina wrote for the Lenovo laptop (see DynamicDataSeeder).
/// </summary>
[Collection(IntegrationTestCollection.Name)]
public class ReviewReactionIntegrationTests
{
    private readonly CustomWebApplicationFactory<Program> _factory;

    public ReviewReactionIntegrationTests(CustomWebApplicationFactory<Program> factory)
    {
        _factory = factory;
    }

    private static async Task<ListReviewsQueryDto> GetNinasReviewAsync(HttpClient client)
    {
        var products = await client.GetFromJsonAsync<PageResult<ListProductsQueryDto>>("/Products?search=Lenovo ThinkPad X1");
        var reviews = await client.GetFromJsonAsync<PageResult<ListReviewsQueryDto>>($"/Reviews?productId={products!.Items[0].Id}");

        return reviews!.Items.Single(x => x.AuthorName == "Nina B.");
    }

    [Fact]
    public async Task Reaction_LikeDislikeRemove_ChangesCounts()
    {
        // Arrange
        var edin = await _factory.GetAuthenticatedClientAsync("edin@market.local", "Edin123!");
        var before = await GetNinasReviewAsync(edin);

        // Act
        var like = await edin.PutAsJsonAsync($"/Reviews/{before.Id}/reaction", new { IsLike = true });
        var afterLike = await GetNinasReviewAsync(edin);
        var visitorView = await GetNinasReviewAsync(_factory.CreateClient());
        var dislike = await edin.PutAsJsonAsync($"/Reviews/{before.Id}/reaction", new { IsLike = false });
        var afterDislike = await GetNinasReviewAsync(edin);
        var remove = await edin.DeleteAsync($"/Reviews/{before.Id}/reaction");
        var afterRemove = await GetNinasReviewAsync(edin);

        // Assert
        Assert.Null(before.MyReaction);

        Assert.Equal(HttpStatusCode.NoContent, like.StatusCode);
        Assert.True(afterLike.MyReaction);
        Assert.Equal(before.LikeCount + 1, afterLike.LikeCount);
        Assert.Equal(before.DislikeCount, afterLike.DislikeCount);

        // A visitor sees the counts, but has no reaction of their own.
        Assert.Equal(afterLike.LikeCount, visitorView.LikeCount);
        Assert.Null(visitorView.MyReaction);

        Assert.Equal(HttpStatusCode.NoContent, dislike.StatusCode);
        Assert.False(afterDislike.MyReaction);
        Assert.Equal(before.LikeCount, afterDislike.LikeCount);
        Assert.Equal(before.DislikeCount + 1, afterDislike.DislikeCount);

        Assert.Equal(HttpStatusCode.NoContent, remove.StatusCode);
        Assert.Null(afterRemove.MyReaction);
        Assert.Equal(before.DislikeCount, afterRemove.DislikeCount);
    }

    [Fact]
    public async Task Reaction_InvalidRequests_AreRejected()
    {
        // Arrange
        var nina = await _factory.GetAuthenticatedClientAsync("nina.bijedic@email.com", "Customer123!");
        var edin = await _factory.GetAuthenticatedClientAsync("edin@market.local", "Edin123!");
        var anonymous = _factory.CreateClient();
        var review = await GetNinasReviewAsync(nina);

        // Act
        var ownReview = await nina.PutAsJsonAsync($"/Reviews/{review.Id}/reaction", new { IsLike = true });
        var withoutValue = await edin.PutAsJsonAsync($"/Reviews/{review.Id}/reaction", new { });
        var missingReview = await edin.PutAsJsonAsync("/Reviews/999999/reaction", new { IsLike = true });
        var notLoggedIn = await anonymous.PutAsJsonAsync($"/Reviews/{review.Id}/reaction", new { IsLike = true });

        // Assert
        Assert.Equal(HttpStatusCode.Conflict, ownReview.StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, withoutValue.StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, missingReview.StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, notLoggedIn.StatusCode);
    }
}
