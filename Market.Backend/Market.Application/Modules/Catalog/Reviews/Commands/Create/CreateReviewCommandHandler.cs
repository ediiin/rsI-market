using Market.Domain.Entities.Sales;

namespace Market.Application.Modules.Catalog.Reviews.Commands.Create;

public sealed class CreateReviewCommandHandler(IAppDbContext ctx, IAppCurrentUser currentUser)
    : IRequestHandler<CreateReviewCommand, int>
{
    public async Task<int> Handle(CreateReviewCommand request, CancellationToken ct)
    {
        var userId = currentUser.UserId
            ?? throw new MarketUnauthorizedException("Korisnik nije prijavljen.");

        // Rule 1: the product must exist → 404.
        var productExists = await ctx.Products.AnyAsync(x => x.Id == request.ProductId, ct);

        if (!productExists)
            throw new MarketNotFoundException($"Proizvod (ID={request.ProductId}) nije pronađen.");

        // Rule 2: only a customer who has received the product (completed order) can review it → 409.
        var hasBought = await ctx.OrderItems.AnyAsync(x =>
            x.ProductId == request.ProductId &&
            x.Order!.MarketUserId == userId &&
            x.Order.Status == OrderStatusType.Completed, ct);

        if (!hasBought)
            throw new MarketBusinessRuleException("review.product.notBought",
                "Recenziju možete ostaviti samo za proizvod koji ste kupili i čija je narudžba završena.");

        // Rule 3: one review per customer and product → 409 (the unique index is the last line of defense).
        var alreadyReviewed = await ctx.Reviews
            .AnyAsync(x => x.ProductId == request.ProductId && x.MarketUserId == userId, ct);

        if (alreadyReviewed)
            throw new MarketConflictException("Već ste ostavili recenziju za ovaj proizvod.");

        var review = new ReviewEntity
        {
            ProductId = request.ProductId,
            MarketUserId = userId,
            Rating = request.Rating,
            Comment = request.Comment.TrimToNull()
        };

        ctx.Reviews.Add(review);
        await ctx.SaveChangesAsync(ct);

        return review.Id;
    }
}
