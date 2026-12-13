namespace Market.Application.Modules.Catalog.Discounts.Commands.Update;

public sealed class UpdateDiscountCommand : IRequest<Unit>
{
    [JsonIgnore]
    public int Id { get; set; }
    public required string Name { get; set; }
    public required int Percent { get; set; }
    public int? ProductId { get; set; }
    public int? CategoryId { get; set; }
    public DateTime StartsAtUtc { get; set; }
    public DateTime? EndsAtUtc { get; set; }
    public required bool IsActive { get; set; }
}
