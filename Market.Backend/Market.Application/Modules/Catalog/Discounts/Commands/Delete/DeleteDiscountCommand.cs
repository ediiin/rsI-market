namespace Market.Application.Modules.Catalog.Discounts.Commands.Delete;

/// <summary>
/// Deletes a discount (soft delete).
/// </summary>
public sealed class DeleteDiscountCommand : IRequest<Unit>
{
    public required int Id { get; set; }
}
