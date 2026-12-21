using Market.Domain.Common;
using Market.Domain.Entities.Finance;

namespace Market.Domain.Entities.Sales;

/// <summary>
/// Payment of one order: how the customer pays, in which currency and with which rate.
/// The order itself is always in KM (<see cref="OrderEntity.TotalAmount"/>).
/// </summary>
public class PaymentEntity : BaseEntity
{
    public int OrderId { get; set; }
    public OrderEntity Order { get; set; } = null!;

    public PaymentMethodType Method { get; set; }

    public PaymentStatusType Status { get; set; }

    public int CurrencyId { get; set; }
    public CurrencyEntity Currency { get; set; } = null!;

    /// <summary>
    /// Order total converted to <see cref="Currency"/>.
    /// </summary>
    public decimal Amount { get; set; }

    /// <summary>
    /// Copy of the applied rate: how many KM one unit of the currency is worth, e.g. 1.95583 for EUR and 1 for KM.
    /// </summary>
    public decimal ExchangeRate { get; set; }

    /// <summary>
    /// Id of the last Stripe payment page. Null for cash and until the customer opens the page.
    /// </summary>
    public string? StripeSessionId { get; set; }

    /// <summary>
    /// Id of the finished payment at Stripe, needed for a refund. Null until a card is paid.
    /// </summary>
    public string? StripePaymentIntentId { get; set; }

    /// <summary>
    /// When the money went back to the card. Null until a refund.
    /// </summary>
    public DateTime? RefundedAtUtc { get; set; }

    /// <summary>
    /// Id of the refund at Stripe, to find it in the Stripe Dashboard. Null until a refund.
    /// </summary>
    public string? StripeRefundId { get; set; }

    /// <summary>
    /// Single source of truth for technical/business constraints.
    /// Used in validators and handlers.
    /// </summary>
    public static class Constraints
    {
        /// <summary>Currency of all prices and orders, and the only one for cash on delivery.</summary>
        public const string BaseCurrencyCode = "BAM";

        /// <summary>The second currency a card can be charged in.</summary>
        public const string EurCurrencyCode = "EUR";

        /// <summary>The longest id Stripe can send.</summary>
        public const int StripeIdMaxLength = 255;
    }
}
