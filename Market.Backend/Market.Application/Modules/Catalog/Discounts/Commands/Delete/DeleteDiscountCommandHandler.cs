namespace Market.Application.Modules.Catalog.Discounts.Commands.Delete;

public sealed class DeleteDiscountCommandHandler(IAppDbContext ctx) : IRequestHandler<DeleteDiscountCommand, Unit>
{
    public async Task<Unit> Handle(DeleteDiscountCommand request, CancellationToken ct)
    {
        // Rule: the discount must exist → 404.
        var discount = await ctx.Discounts
            .FirstOrDefaultAsync(x => x.Id == request.Id, ct);

        if (discount is null)
            throw new MarketNotFoundException($"Popust (ID={request.Id}) nije pronađen.");

        // No other checks: an order keeps its own copy of the discount amount, so old orders do not change.
        ctx.Discounts.Remove(discount);
        await ctx.SaveChangesAsync(ct);

        return Unit.Value;
    }
}
