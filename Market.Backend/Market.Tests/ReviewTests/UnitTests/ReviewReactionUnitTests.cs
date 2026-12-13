using Market.Application.Abstractions;
using Market.Application.Common.Exceptions;
using Market.Application.Modules.Catalog.ReviewReactions.Commands.Delete;
using Market.Application.Modules.Catalog.ReviewReactions.Commands.Set;
using Market.Application.Modules.Catalog.Reviews.Commands.Delete;
using Market.Domain.Entities.Catalog;
using Microsoft.Extensions.Time.Testing;

namespace Market.Tests.ReviewTests.UnitTests;

/// <summary>
/// Reaction rules: at most one reaction per user and review, and never on the user's own review.
/// </summary>
public class ReviewReactionUnitTests
{
    private const int AuthorId = 7;
    private const int ReaderId = 8;

    private static DatabaseContext GetInMemoryDbContext()
    {
        var options = new DbContextOptionsBuilder<DatabaseContext>()
            .UseInMemoryDatabase(Guid.NewGuid().ToString()) // Each test gets a new database
            .Options;

        return new DatabaseContext(options, new FakeTimeProvider());
    }

    private static async Task<int> AddReviewAsync(DatabaseContext context)
    {
        var review = new ReviewEntity { ProductId = 1, MarketUserId = AuthorId, Rating = 4 };
        context.Reviews.Add(review);
        await context.SaveChangesAsync();

        return review.Id;
    }

    [Fact]
    public async Task Set_LikeThenDislike_ChangesTheSameRow()
    {
        // Arrange
        await using var context = GetInMemoryDbContext();
        var reviewId = await AddReviewAsync(context);
        var handler = new SetReviewReactionCommandHandler(context, new FakeCurrentUser(ReaderId));

        // Act + Assert
        await handler.Handle(new SetReviewReactionCommand { ReviewId = reviewId, IsLike = true }, CancellationToken.None);
        var like = await context.ReviewReactions.AsNoTracking().SingleAsync();
        Assert.Equal(reviewId, like.ReviewId);
        Assert.Equal(ReaderId, like.MarketUserId);
        Assert.True(like.IsLike);

        await handler.Handle(new SetReviewReactionCommand { ReviewId = reviewId, IsLike = false }, CancellationToken.None);
        var dislike = await context.ReviewReactions.AsNoTracking().SingleAsync();
        Assert.Equal(like.Id, dislike.Id);
        Assert.False(dislike.IsLike);
    }

    [Fact]
    public async Task Set_SameReactionTwice_KeepsOneRow()
    {
        // Arrange
        await using var context = GetInMemoryDbContext();
        var reviewId = await AddReviewAsync(context);
        var handler = new SetReviewReactionCommandHandler(context, new FakeCurrentUser(ReaderId));
        var command = new SetReviewReactionCommand { ReviewId = reviewId, IsLike = true };

        // Act
        await handler.Handle(command, CancellationToken.None);
        await handler.Handle(command, CancellationToken.None);

        // Assert
        Assert.True((await context.ReviewReactions.SingleAsync()).IsLike);
    }

    [Fact]
    public async Task Set_OwnReview_ThrowsBusinessRule()
    {
        // Arrange
        await using var context = GetInMemoryDbContext();
        var reviewId = await AddReviewAsync(context);
        var handler = new SetReviewReactionCommandHandler(context, new FakeCurrentUser(AuthorId));

        // Act
        var ex = await Assert.ThrowsAsync<MarketBusinessRuleException>(() => handler.Handle(
            new SetReviewReactionCommand { ReviewId = reviewId, IsLike = true }, CancellationToken.None));

        // Assert
        Assert.Equal("review.reaction.ownReview", ex.Code);
    }

    [Fact]
    public async Task Set_MissingReview_ThrowsNotFound()
    {
        // Arrange
        await using var context = GetInMemoryDbContext();
        var handler = new SetReviewReactionCommandHandler(context, new FakeCurrentUser(ReaderId));

        // Act + Assert
        await Assert.ThrowsAsync<MarketNotFoundException>(() => handler.Handle(
            new SetReviewReactionCommand { ReviewId = 999, IsLike = true }, CancellationToken.None));
    }

    [Fact]
    public async Task Delete_RemovesOnlyOwnReaction_AndUserCanReactAgain()
    {
        // Arrange
        await using var context = GetInMemoryDbContext();
        var reviewId = await AddReviewAsync(context);
        var reader = new FakeCurrentUser(ReaderId);
        var otherReader = new FakeCurrentUser(9);
        var like = new SetReviewReactionCommand { ReviewId = reviewId, IsLike = true };
        await new SetReviewReactionCommandHandler(context, reader).Handle(like, CancellationToken.None);
        await new SetReviewReactionCommandHandler(context, otherReader).Handle(like, CancellationToken.None);
        var delete = new DeleteReviewReactionCommandHandler(context, reader);

        // Act + Assert
        await delete.Handle(new DeleteReviewReactionCommand { ReviewId = reviewId }, CancellationToken.None);
        Assert.Equal(9, (await context.ReviewReactions.SingleAsync()).MarketUserId);

        await Assert.ThrowsAsync<MarketNotFoundException>(() => delete.Handle(
            new DeleteReviewReactionCommand { ReviewId = reviewId }, CancellationToken.None));

        await new SetReviewReactionCommandHandler(context, reader).Handle(like, CancellationToken.None);
        Assert.Equal(2, await context.ReviewReactions.CountAsync());
    }

    [Fact]
    public async Task DeleteReview_DeletesOnlyItsOwnReactions()
    {
        // Arrange
        await using var context = GetInMemoryDbContext();
        var reviewId = await AddReviewAsync(context);
        var otherReviewId = await AddReviewAsync(context);
        var set = new SetReviewReactionCommandHandler(context, new FakeCurrentUser(ReaderId));
        await set.Handle(new SetReviewReactionCommand { ReviewId = reviewId, IsLike = true }, CancellationToken.None);
        await set.Handle(new SetReviewReactionCommand { ReviewId = otherReviewId, IsLike = true }, CancellationToken.None);
        var handler = new DeleteReviewCommandHandler(context, new FakeCurrentUser(AuthorId));

        // Act
        await handler.Handle(new DeleteReviewCommand { Id = reviewId }, CancellationToken.None);

        // Assert
        Assert.Equal(otherReviewId, (await context.ReviewReactions.SingleAsync()).ReviewId);
    }

    private sealed class FakeCurrentUser(int userId) : IAppCurrentUser
    {
        public int? UserId => userId;
        public string? Email => null;
        public bool IsAuthenticated => true;
        public bool IsAdmin => false;
        public bool IsManager => false;
        public bool IsEmployee => false;
    }
}
