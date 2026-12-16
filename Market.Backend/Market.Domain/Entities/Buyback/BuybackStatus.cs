namespace Market.Domain.Entities.Buyback;

/// <summary>
/// Steps of a buyback request. The customer or an employee moves the request to the next one.
/// </summary>
public enum BuybackStatus
{
    /// <summary>
    /// The customer sent the request and waits for a review.
    /// </summary>
    Submitted = 1,

    /// <summary>
    /// An employee accepted the request and gave an estimated price; the customer can choose an appointment.
    /// </summary>
    PreApproved = 2,

    /// <summary>
    /// An employee rejected the request. (final)
    /// </summary>
    Rejected = 3,

    /// <summary>
    /// The customer chose when to bring the item to the store.
    /// </summary>
    AppointmentScheduled = 4,

    /// <summary>
    /// An employee checked the item in the store and offered a final price.
    /// </summary>
    Appraised = 5,

    /// <summary>
    /// The customer accepted the offered price and waits for the payout.
    /// </summary>
    Accepted = 6,

    /// <summary>
    /// The customer declined the offered price. (final)
    /// </summary>
    Declined = 7,

    /// <summary>
    /// The customer was paid, the item belongs to the shop.
    /// </summary>
    Completed = 8,

    /// <summary>
    /// The item is in the catalog as a used product. (final)
    /// </summary>
    Listed = 9,

    /// <summary>
    /// The customer gave up before the appraisal. (final)
    /// </summary>
    Cancelled = 10
}
