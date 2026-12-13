namespace Market.Application.Modules.Catalog.Discounts.Queries.GetById;

public sealed class GetDiscountByIdQueryDto
{
    public required int Id { get; init; }
    public required string Name { get; init; }
    public required int Percent { get; init; }

    /// <summary>Null when the discount is not for one product.</summary>
    public required int? ProductId { get; init; }
    public required string? ProductName { get; init; }

    /// <summary>Null when the discount is not for one category.</summary>
    public required int? CategoryId { get; init; }
    public required string? CategoryName { get; init; }

    public required DateTime StartsAtUtc { get; init; }
    public required DateTime? EndsAtUtc { get; init; }
    public required bool IsActive { get; init; }
}