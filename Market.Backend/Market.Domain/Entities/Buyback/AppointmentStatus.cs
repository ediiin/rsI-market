namespace Market.Domain.Entities.Buyback;

/// <summary>
/// Status of an appointment in the store.
/// </summary>
public enum AppointmentStatus
{
    /// <summary>
    /// The customer is expected; the time is taken.
    /// </summary>
    Scheduled = 1,

    /// <summary>
    /// The customer came and the item was appraised.
    /// </summary>
    Completed = 2,

    /// <summary>
    /// The request was cancelled; the time is free again.
    /// </summary>
    Cancelled = 3
}
