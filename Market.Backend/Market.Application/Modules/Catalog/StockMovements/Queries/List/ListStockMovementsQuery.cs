namespace Market.Application.Modules.Catalog.StockMovements.Queries.List;

/// <summary>
/// Stock history of one product, newest first.
/// </summary>
public sealed class ListStockMovementsQuery : BasePagedQuery<ListStockMovementsQueryDto>
{
    /// <summary>Set from the route (<c>/Products/{id}/stock-movements</c>).</summary>
    public int ProductId { get; set; }

    /// <summary>Only movements of this type. (optional)</summary>
    public StockMovementType? Type { get; init; }
}
