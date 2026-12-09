namespace Market.Application.Modules.Catalog.Products.Commands.Update;

public sealed class UpdateProductCommand : IRequest<Unit>
{
    [JsonIgnore]
    public int Id { get; set; }
    public required string Name { get; set; }
    public string? Description { get; set; }
    public decimal Price { get; set; }
    public required int StockQuantity { get; set; }
    public int CategoryId { get; set; }

    public string? Brand { get; set; }
    public required string Sku { get; set; }
    public ProductCondition Condition { get; set; } = ProductCondition.New;

    /// <summary>
    /// 1–5, required for used products and empty for new ones.
    /// </summary>
    public int? ConditionGrade { get; set; }
    public ProductPlatform? Platform { get; set; }
    public int WarrantyMonths { get; set; }
    public required bool IsEnabled { get; set; }
}
