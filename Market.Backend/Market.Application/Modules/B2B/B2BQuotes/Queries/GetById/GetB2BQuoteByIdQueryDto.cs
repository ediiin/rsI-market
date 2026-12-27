using Market.Domain.Entities.B2B;

namespace Market.Application.Modules.B2B.B2BQuotes.Queries.GetById;

public sealed class GetB2BQuoteByIdQueryDto
{
    public required int Id { get; init; }
    public required string ReferenceNumber { get; init; }

    /// <summary>"Firstname Lastname" of the user who sent the request.</summary>
    public required string CustomerName { get; init; }
    public required string CompanyName { get; init; }
    public required string CompanyIdNumber { get; init; }
    public required string ContactName { get; init; }
    public required string ContactPhone { get; init; }
    public required string? Note { get; init; }
    public required B2BQuoteStatus Status { get; init; }

    /// <summary>Total after the discounts, without delivery.</summary>
    public required decimal TotalAmount { get; init; }

    /// <summary>Null until an offer is made.</summary>
    public required DateTime? ValidUntilUtc { get; init; }
    public required DateTime CreatedAtUtc { get; init; }

    /// <summary>Order created when the offer was accepted, otherwise null.</summary>
    public required int? OrderId { get; init; }
    public required List<GetB2BQuoteByIdQueryDtoItem> Items { get; init; }

    /// <summary>All statuses of the request, oldest first.</summary>
    public required List<GetB2BQuoteByIdQueryDtoStatus> StatusHistory { get; init; }
}

public sealed class GetB2BQuoteByIdQueryDtoItem
{
    public required int Id { get; init; }
    public required int ProductId { get; init; }
    public required string ProductName { get; init; }
    public required int? VariantId { get; init; }
    public required string? VariantName { get; init; }
    public required int RequestedQuantity { get; init; }

    /// <summary>Null until an offer is made.</summary>
    public required int? OfferedQuantity { get; init; }

    /// <summary>
    /// Current stock of the product, or of the option if one was chosen; the offer cannot be bigger than this.
    /// Only for the staff (admin or employee), always null for the customer.
    /// </summary>
    public required int? AvailableStock { get; init; }
    public required decimal UnitPrice { get; init; }

    /// <summary>As a fraction: 0.10 = 10 %. Null = no discount.</summary>
    public required decimal? DiscountPercent { get; init; }

    /// <summary>Total of the item after the discount, for the offered quantity (or the requested one before the offer).</summary>
    public decimal Total { get; set; }
}

public sealed class GetB2BQuoteByIdQueryDtoStatus
{
    public required B2BQuoteStatus Status { get; init; }
    public required DateTime ChangedAtUtc { get; init; }
    public required string? Note { get; init; }

    /// <summary>"Firstname Lastname". Only for the staff (admin or employee), always null for the customer.</summary>
    public required string? ChangedByName { get; init; }
}
