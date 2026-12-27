namespace Market.Application.Modules.Dashboard.Queries.ListSalesByProduct;

public sealed class ListSalesByProductQueryDto
{
    public required int ProductId { get; init; }
    public required string ProductName { get; init; }
    public required string Sku { get; init; }
    public required string CategoryName { get; init; }

    /// <summary>All options of the product together.</summary>
    public required decimal Quantity { get; init; }

    public required decimal Revenue { get; init; }
}
