namespace Market.Application.Modules.Catalog.StockMovements.Commands.Create;

/// <summary>
/// Manual stock change by staff: restock (goods in) or correction (after a stock count, damage, loss).
/// </summary>
public sealed class CreateStockMovementCommand : IRequest<int>
{
    [JsonIgnore]
    public int ProductId { get; set; }

    /// <summary>
    /// Option whose stock changes. Required when goods are added to a product that has options.
    /// </summary>
    public int? VariantId { get; set; }

    public StockMovementType Type { get; set; }

    /// <summary>
    /// Positive for goods in, negative for goods out (only a correction can be negative).
    /// </summary>
    public int Quantity { get; set; }

    public string? Note { get; set; }
}
