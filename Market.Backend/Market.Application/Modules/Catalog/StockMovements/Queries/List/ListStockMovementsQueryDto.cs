namespace Market.Application.Modules.Catalog.StockMovements.Queries.List;

public sealed class ListStockMovementsQueryDto
{
    public required int Id { get; init; }
    public required StockMovementType Type { get; init; }
    public required int Quantity { get; init; }
    public required int StockAfter { get; init; }
    public required string? Note { get; init; }
    public required DateTime CreatedAtUtc { get; init; }

    /// <summary>"Firstname Lastname" of the user who made the change, or null (seeder/migration).</summary>
    public required string? CreatedByName { get; init; }
}
