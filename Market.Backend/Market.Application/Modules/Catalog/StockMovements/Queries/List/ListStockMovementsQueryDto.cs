namespace Market.Application.Modules.Catalog.StockMovements.Queries.List;

public sealed class ListStockMovementsQueryDto
{
    public required int Id { get; init; }
    public required StockMovementType Type { get; init; }
    public required int Quantity { get; init; }

    /// <summary>Total product stock after the movement.</summary>
    public required int StockAfter { get; init; }

    /// <summary>Name of the option whose stock changed, or null (no option, or the option was deleted).</summary>
    public required string? VariantName { get; init; }

    /// <summary>Order that took or returned the stock, e.g. ORD-20261019-1A2B3C4D, or null.</summary>
    public required string? OrderReferenceNumber { get; init; }
    public required string? Note { get; init; }
    public required DateTime CreatedAtUtc { get; init; }

    /// <summary>"Firstname Lastname" of the user who made the change, or null (seeder/migration).</summary>
    public required string? CreatedByName { get; init; }
}
