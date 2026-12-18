using Market.Domain.Entities.B2B;

namespace Market.Application.Modules.B2B.B2BQuotes.Queries.List;

public sealed class ListB2BQuotesQueryDto
{
    public required int Id { get; init; }
    public required string ReferenceNumber { get; init; }
    public required string CompanyName { get; init; }

    /// <summary>"Firstname Lastname" of the user who sent the request.</summary>
    public required string CustomerName { get; init; }
    public required B2BQuoteStatus Status { get; init; }
    public required int ItemCount { get; init; }
    public required decimal TotalAmount { get; init; }

    /// <summary>Null until an offer is made.</summary>
    public required DateTime? ValidUntilUtc { get; init; }
    public required DateTime CreatedAtUtc { get; init; }
}
