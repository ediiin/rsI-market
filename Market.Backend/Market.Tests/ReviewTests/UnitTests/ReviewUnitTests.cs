using Market.Application.Abstractions;
using Market.Application.Common.Exceptions;
using Market.Application.Modules.Catalog.Reviews.Commands.Create;
using Market.Application.Modules.Catalog.Reviews.Commands.Delete;
using Market.Application.Modules.Catalog.Reviews.Commands.Update;
using Market.Domain.Entities.Catalog;
using Market.Domain.Entities.Sales;
using Microsoft.Extensions.Time.Testing;

namespace Market.Tests.ReviewTests.UnitTests;

/// <summary>
/// Review rules: only a buyer can review, once per product; only the author can change a review,
/// and the author or an administrator can delete it.
/// </summary>
public class ReviewUnitTests
{
    private const int BuyerId = 7;
    private const int OtherUserId = 8;

    private static DatabaseContext GetInMemoryDbContext()
    {
        var options = new DbContextOptionsBuilder<DatabaseContext>()
            .UseInMemoryDatabase(Guid.NewGuid().ToString()) // Each test gets a new database
            .Options;

        return new DatabaseContext(options, new FakeTimeProvider());
    }

    /// <summary>
    /// Adds a product and an order of the buyer that contains it. Returns the product id.
    /// </summary>
    private static async Task<int> AddOrderedProductAsync(DatabaseContext context, OrderStatusType orderStatus)
    {
        var category = new ProductCategoryEntity { Name = "Test", IsEnabled = true };
        var product = new ProductEntity { Name = "Test", Sku = "T-1", Price = 10m, Category = category, IsEnabled = true };
        context.Products.Add(product);
        await context.SaveChangesAsync();

        var order = new OrderEntity
        {
            ReferenceNumber = "T-1",
            MarketUserId = BuyerId,
            OrderedAtUtc = DateTime.UtcNow,
            Status = orderStatus,
            TotalAmount = 10m
        };
        context.OrderItems.Add(new OrderItemEntity
        {
            Order = order,
            ProductId = product.Id,
            Quantity = 1,
            UnitPrice = 10m,
            Subtotal = 10m,
            DiscountAmount = null,
            DiscountPercent = null,
            Total = 10m
        });
        await context.SaveChangesAsync();

        return product.Id;
    }

    private static async Task<ReviewEntity> AddReviewAsync(DatabaseContext context)
    {
        var review = new ReviewEntity { ProductId = 1, MarketUserId = BuyerId, Rating = 4, Comment = "Dobro" };
        context.Reviews.Add(review);
        await context.SaveChangesAsync();

        return review;
    }

    [Fact]
    public async Task Create_Buyer_SavesReviewWithTrimmedComment()
    {
        // Arrange
        await using var context = GetInMemoryDbContext();
        var productId = await AddOrderedProductAsync(context, OrderStatusType.Completed);
        var handler = new CreateReviewCommandHandler(context, new FakeCurrentUser(BuyerId));

        // Act
        var id = await handler.Handle(
            new CreateReviewCommand { ProductId = productId, Rating = 5, Comment = " Odlično " }, CancellationToken.None);

        // Assert
        var saved = await context.Reviews.AsNoTracking().SingleAsync(x => x.Id == id);
        Assert.Equal(productId, saved.ProductId);
        Assert.Equal(BuyerId, saved.MarketUserId);
        Assert.Equal(5, saved.Rating);
        Assert.Equal("Odlično", saved.Comment);
    }

    [Theory]
    [InlineData(OrderStatusType.Draft)]
    [InlineData(OrderStatusType.Confirmed)]
    [InlineData(OrderStatusType.Paid)]
    [InlineData(OrderStatusType.Cancelled)]
    public async Task Create_OrderNotCompleted_ThrowsBusinessRule(OrderStatusType orderStatus)
    {
        // Arrange
        await using var context = GetInMemoryDbContext();
        var productId = await AddOrderedProductAsync(context, orderStatus);
        var handler = new CreateReviewCommandHandler(context, new FakeCurrentUser(BuyerId));

        // Act
        var ex = await Assert.ThrowsAsync<MarketBusinessRuleException>(() => handler.Handle(
            new CreateReviewCommand { ProductId = productId, Rating = 5 }, CancellationToken.None));

        // Assert
        Assert.Equal("review.product.notBought", ex.Code);
    }

    [Fact]
    public async Task Create_SomeoneElseBoughtIt_ThrowsBusinessRule()
    {
        // Arrange
        await using var context = GetInMemoryDbContext();
        var productId = await AddOrderedProductAsync(context, OrderStatusType.Completed);
        var handler = new CreateReviewCommandHandler(context, new FakeCurrentUser(OtherUserId));

        // Act + Assert
        await Assert.ThrowsAsync<MarketBusinessRuleException>(() => handler.Handle(
            new CreateReviewCommand { ProductId = productId, Rating = 5 }, CancellationToken.None));
    }

    [Fact]
    public async Task Create_SecondReview_ThrowsConflict_ButIsAllowedAfterDelete()
    {
        // Arrange
        await using var context = GetInMemoryDbContext();
        var productId = await AddOrderedProductAsync(context, OrderStatusType.Completed);
        var buyer = new FakeCurrentUser(BuyerId);
        var create = new CreateReviewCommandHandler(context, buyer);
        var command = new CreateReviewCommand { ProductId = productId, Rating = 5 };
        var firstId = await create.Handle(command, CancellationToken.None);

        // Act + Assert
        await Assert.ThrowsAsync<MarketConflictException>(() => create.Handle(command, CancellationToken.None));

        await new DeleteReviewCommandHandler(context, buyer)
            .Handle(new DeleteReviewCommand { Id = firstId }, CancellationToken.None);
        var secondId = await create.Handle(command, CancellationToken.None);

        Assert.NotEqual(firstId, secondId);
        Assert.Equal(1, await context.Reviews.CountAsync());
    }

    [Fact]
    public async Task Create_MissingProduct_ThrowsNotFound()
    {
        // Arrange
        await using var context = GetInMemoryDbContext();
        var handler = new CreateReviewCommandHandler(context, new FakeCurrentUser(BuyerId));

        // Act + Assert
        await Assert.ThrowsAsync<MarketNotFoundException>(() => handler.Handle(
            new CreateReviewCommand { ProductId = 999, Rating = 5 }, CancellationToken.None));
    }

    [Fact]
    public async Task Update_Author_ChangesRatingAndComment()
    {
        // Arrange
        await using var context = GetInMemoryDbContext();
        var review = await AddReviewAsync(context);
        var handler = new UpdateReviewCommandHandler(context, new FakeCurrentUser(BuyerId));

        // Act: an empty comment is stored as null
        await handler.Handle(new UpdateReviewCommand { Id = review.Id, Rating = 2, Comment = " " }, CancellationToken.None);

        // Assert
        var saved = await context.Reviews.AsNoTracking().SingleAsync();
        Assert.Equal(2, saved.Rating);
        Assert.Null(saved.Comment);
    }

    [Theory]
    [InlineData(OtherUserId, false)]
    [InlineData(1, true)] // the administrator cannot put words in a customer's mouth either
    public async Task Update_NotAuthor_ThrowsForbidden(int userId, bool isAdmin)
    {
        // Arrange
        await using var context = GetInMemoryDbContext();
        var review = await AddReviewAsync(context);
        var handler = new UpdateReviewCommandHandler(context, new FakeCurrentUser(userId, isAdmin));

        // Act + Assert
        await Assert.ThrowsAsync<MarketForbiddenException>(() => handler.Handle(
            new UpdateReviewCommand { Id = review.Id, Rating = 1 }, CancellationToken.None));
    }

    [Fact]
    public async Task Delete_OtherCustomer_ThrowsForbidden()
    {
        // Arrange
        await using var context = GetInMemoryDbContext();
        var review = await AddReviewAsync(context);
        var handler = new DeleteReviewCommandHandler(context, new FakeCurrentUser(OtherUserId));

        // Act + Assert
        await Assert.ThrowsAsync<MarketForbiddenException>(() => handler.Handle(
            new DeleteReviewCommand { Id = review.Id }, CancellationToken.None));
    }

    [Theory]
    [InlineData(BuyerId, false)]
    [InlineData(1, true)]
    public async Task Delete_AuthorOrAdmin_DeletesReview(int userId, bool isAdmin)
    {
        // Arrange
        await using var context = GetInMemoryDbContext();
        var review = await AddReviewAsync(context);
        var handler = new DeleteReviewCommandHandler(context, new FakeCurrentUser(userId, isAdmin));

        // Act
        await handler.Handle(new DeleteReviewCommand { Id = review.Id }, CancellationToken.None);

        // Assert
        Assert.False(await context.Reviews.AnyAsync());
    }

    [Theory]
    [InlineData(0, false)]
    [InlineData(1, true)]
    [InlineData(5, true)]
    [InlineData(6, false)]
    public void Validators_Rating_MustBeBetween1And5(int rating, bool isValid)
    {
        // Act + Assert
        Assert.Equal(isValid, new CreateReviewCommandValidator().Validate(new CreateReviewCommand { ProductId = 1, Rating = rating }).IsValid);
        Assert.Equal(isValid, new UpdateReviewCommandValidator().Validate(new UpdateReviewCommand { Id = 1, Rating = rating }).IsValid);
    }

    private sealed class FakeCurrentUser(int userId, bool isAdmin = false) : IAppCurrentUser
    {
        public int? UserId => userId;
        public string? Email => null;
        public bool IsAuthenticated => true;
        public bool IsAdmin => isAdmin;
        public bool IsManager => false;
        public bool IsEmployee => false;
    }
}
