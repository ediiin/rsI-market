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

        // Scenario 1: VariantId is sent and the option exists  → variant = option, the second "if" is skipped.
        // Scenario 2: VariantId is sent but the option is missing → 404, the code below never runs.
        // Scenario 3: VariantId is not sent → the first "if" is skipped, variant stays null, the second "if" runs.
        ProductVariantEntity? variant = null;

        if (request.VariantId is not null) // scenarios 1 and 2
        {
            variant = await ctx.ProductVariants
                .FirstOrDefaultAsync(x => x.Id == request.VariantId && x.ProductId == request.ProductId, ct);

            // Scenario 2 ends here: the option does not exist or belongs to another product → 404.
            if (variant is null)
                throw new MarketNotFoundException($"Opcija (ID={request.VariantId}) proizvoda (ID={request.ProductId}) nije pronađena.");

            // Scenario 1: the stock of the option must not go below 0 → 409.
            if (variant.StockQuantity + request.Quantity < 0)
                throw new MarketBusinessRuleException("product.variant.stock.negative",
                    $"Zaliha opcije \"{variant.Name}\" ne može biti negativna (trenutno stanje: {variant.StockQuantity}, promjena: {request.Quantity}).");
        }

        // Scenarios 1 and 3: the product total must not go below 0 → 409.
        var stockAfter = product.StockQuantity + request.Quantity;
        if (stockAfter < 0)
            throw new MarketBusinessRuleException("product.stock.negative",
                $"Zaliha ne može biti negativna (trenutno stanje: {product.StockQuantity}, promjena: {request.Quantity}).");

        if (variant is null) // only scenario 3: no option was requested
        {
            var variantStocks = await ctx.ProductVariants
                .Where(x => x.ProductId == request.ProductId)
                .Select(x => x.StockQuantity)
                .ToListAsync(ct);

            // 3a: the product has options and goods are added → 409, an option must be chosen.
            if (variantStocks.Count > 0 && request.Quantity > 0)
                throw new MarketBusinessRuleException("product.stock.variantRequired",
                    "Proizvod ima opcije, pa morate izabrati opciju kojoj se dodaje zaliha.");

            // 3b: more is removed than the unassigned stock → 409.
            if (stockAfter < variantStocks.Sum())
                throw new MarketBusinessRuleException("product.stock.assigned",
                    $"Bez izbora opcije može se skinuti samo neraspoređena zaliha ({product.StockQuantity - variantStocks.Sum()}).");

            // 3c: the product has no options → the list is empty (Sum = 0), both checks pass.
        }

        // Scenarios 1 and 3: all rules passed, the total changes.
        product.StockQuantity = stockAfter;

        // Only scenario 1: the stock of the option changes too.
        if (variant is not null)
            variant.StockQuantity += request.Quantity;

        var movement = new StockMovementEntity
        {
            ProductId = product.Id,
            ProductVariantId = variant?.Id,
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
