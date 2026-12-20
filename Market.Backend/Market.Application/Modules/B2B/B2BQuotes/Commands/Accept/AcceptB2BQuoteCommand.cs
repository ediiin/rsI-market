using Market.Domain.Entities.Sales;

namespace Market.Application.Modules.B2B.B2BQuotes.Commands.Accept;

/// <summary>
/// The company accepts the offer. An order with the agreed prices is created; returns its ID.
/// </summary>
public sealed class AcceptB2BQuoteCommand : IRequest<int>
{
    [JsonIgnore]
    public int Id { get; set; }

    /// <summary>1 = courier, 2 = store pickup. Required (nullable, so a missing value gives a clear error).</summary>
    public DeliveryMethodType? DeliveryMethod { get; set; }

    /// <summary>One of the customer's own addresses. Required for a courier, otherwise null.</summary>
    public int? AddressId { get; set; }

    /// <summary>1 = cash on delivery, 2 = card. Required (nullable, so a missing value gives a clear error).</summary>
    public PaymentMethodType? PaymentMethod { get; set; }

    /// <summary>Currency of the payment: "BAM" or "EUR". Cash on delivery is only in BAM.</summary>
    public string? CurrencyCode { get; set; }

    /// <summary>Note for the order. (optional)</summary>
    public string? Note { get; set; }
}
