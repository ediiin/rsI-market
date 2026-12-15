namespace Market.Application.Modules.Catalog.StockMovements.Queries.List;

public sealed class ListStockMovementsQueryHandler(IAppDbContext ctx)
    : IRequestHandler<ListStockMovementsQuery, PageResult<ListStockMovementsQueryDto>>
{
    public async Task<PageResult<ListStockMovementsQueryDto>> Handle(ListStockMovementsQuery request, CancellationToken ct)
    {
        if (!await ctx.Products.AnyAsync(x => x.Id == request.ProductId, ct))
            throw new MarketNotFoundException($"Proizvod (ID={request.ProductId}) nije pronađen.");

        var q = ctx.StockMovements
            .AsNoTracking()
            .Where(x => x.ProductId == request.ProductId);

        if (request.Type is not null)
        {
            q = q.Where(x => x.Type == request.Type);
        }

        // Newest first; ThenBy(Id) keeps the order stable when two movements have the same time.
        var projectedQuery = q
            .OrderByDescending(x => x.CreatedAtUtc)
            .ThenByDescending(x => x.Id)
            .Select(x => new ListStockMovementsQueryDto
            {
                Id = x.Id,
                Type = x.Type,
                Quantity = x.Quantity,
                StockAfter = x.StockAfter,
                VariantName = x.ProductVariant == null ? null : x.ProductVariant.Name,
                OrderReferenceNumber = x.Order == null ? null : x.Order.ReferenceNumber,
                Note = x.Note,
                CreatedAtUtc = x.CreatedAtUtc,
                CreatedByName = x.CreatedByUser == null ? null : x.CreatedByUser.Firstname + " " + x.CreatedByUser.Lastname
            });

        return await PageResult<ListStockMovementsQueryDto>.FromQueryableAsync(projectedQuery, request.Paging, ct);
    }
}
