using Market.Domain.Entities.Sales;

namespace Market.Application.Modules.Sales.Orders.Commands.ChangePayment;

/// <summary>
/// The customer chooses another payment method or currency before the order is paid.
/// </summary>
public sealed class ChangeOrderPaymentCommand : IRequest<Unit>
{
    [JsonIgnore]
    public int Id { get; set; }

    /// <summary>1 = cash on delivery, 2 = card. Required (nullable, so a missing value gives a clear error).</summary>
    public PaymentMethodType? PaymentMethod { get; set; }

    /// <summary>Currency of the payment: "BAM" or "EUR". Cash on delivery is only in BAM.</summary>
    public string? CurrencyCode { get; set; }
}
