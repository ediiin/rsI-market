namespace Market.Application.Modules.Catalog.Discounts.Commands.Create;

/// <summary>
/// Creates a discount for one product, one category or the whole shop (both ids empty). Returns its id.
/// </summary>
public sealed class CreateDiscountCommand : IRequest<int>
{
    public required string Name { get; set; }
    public required int Percent{ get; set; }
    public int? ProductId { get; set; }
    public int? CategoryId { get; set; }
    public DateTime StartsAtUtc { get; set; }
    public DateTime? EndsAtUtc { get; set; }

    /// <summary>
    /// New discounts are active unless the client sends <c>false</c>.
    /// </summary>
    public bool IsActive { get; set; } = true;
}
