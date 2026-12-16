using Market.Domain.Common;

namespace Market.Domain.Entities.Buyback;

/// <summary>
/// Time when the customer brings the item to the store. A request has at most one appointment;
/// another time is a change of this row, not a new one.
/// </summary>
public class AppointmentEntity : BaseEntity
{
    public int BuybackRequestId { get; set; }
    public BuybackRequestEntity BuybackRequest { get; set; } = null!;

    /// <summary>
    /// Start of the appointment (UTC). It takes <see cref="Constraints.DurationMinutes"/>.
    /// </summary>
    public DateTime StartsAtUtc { get; set; }

    public AppointmentStatus Status { get; set; }

    /// <summary>
    /// Single source of truth for technical/business constraints.
    /// </summary>
    public static class Constraints
    {
        public const int DurationMinutes = 30;
    }
}
