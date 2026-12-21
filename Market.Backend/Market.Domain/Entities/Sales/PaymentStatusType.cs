namespace Market.Domain.Entities.Sales;

/// <summary>
/// State of a payment.
/// </summary>
public enum PaymentStatusType
{
    /// <summary>
    /// The shop waits for the money.
    /// </summary>
    Pending = 1,

    /// <summary>
    /// The money has arrived; amount, currency and rate do not change any more.
    /// </summary>
    Paid = 2,

    /// <summary>
    /// The order was cancelled before it was paid.
    /// </summary>
    Cancelled = 3,

    /// <summary>
    /// The order was cancelled after it was paid, and the whole amount went back to the card.
    /// </summary>
    Refunded = 4
}
