namespace Market.Application.Modules.Catalog.StockMovements.Commands.Create;

public sealed class CreateStockMovementCommandHandler(IAppDbContext ctx, IAppCurrentUser currentUser)
    : IRequestHandler<CreateStockMovementCommand, int>
{
    public async Task<int> Handle(CreateStockMovementCommand request, CancellationToken ct)
    {
        // Input format (type, quantity, note) is checked by CreateStockMovementCommandValidator.
        // Rules that need the database are checked here: missing product → 404, stock below 0 → 409.
        var product = await ctx.Products
            .Where(x => x.Id == request.ProductId)
            .FirstOrDefaultAsync(ct);

        if (product is null)
            throw new MarketNotFoundException($"Proizvod (ID={request.ProductId}) nije pronađen.");

        var stockAfter = product.StockQuantity + request.Quantity;
        if (stockAfter < 0)
            throw new MarketBusinessRuleException("product.stock.negative",
                $"Zaliha ne može biti negativna (trenutno stanje: {product.StockQuantity}, promjena: {request.Quantity}).");

        // The cached stock on the product and the movement are saved together (one SaveChanges).
        product.StockQuantity = stockAfter;

        var movement = new StockMovementEntity
        {
            ProductId = product.Id,
            Type = request.Type,
            Quantity = request.Quantity,
            StockAfter = stockAfter,
            Note = request.Note.TrimToNull(),
            CreatedByUserId = currentUser.UserId
        };

        ctx.StockMovements.Add(movement);
        await ctx.SaveChangesAsync(ct);

        return movement.Id;
    }
}
