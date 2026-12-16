using Market.Domain.Entities.Buyback;

namespace Market.Application.Modules.Buyback.BuybackRequests.Queries.List;

public sealed class ListBuybackRequestsQueryDto
{
    public required int Id { get; init; }
    public required string ReferenceNumber { get; init; }

    /// <summary>"Firstname Lastname" of the customer.</summary>
    public required string CustomerName { get; init; }
    public required string DeviceName { get; init; }
    public required string ProductCategoryName { get; init; }
    public required BuybackStatus Status { get; init; }
    public required decimal? ExpectedPrice { get; init; }
    public required decimal? EstimatedPrice { get; init; }

    /// <summary>First photo, or null for a demo request without photos.</summary>
    public required string? PhotoUrl { get; init; }
    public required DateTime CreatedAtUtc { get; init; }
}
