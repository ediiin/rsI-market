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

        /// <summary>Time zone of the store; the working hours below are in this zone.</summary>
        public const string TimeZoneId = "Europe/Sarajevo";

        /// <summary>First appointment of the day. The store receives items from Monday to Friday.</summary>
        public const int OpeningHour = 9;

        /// <summary>End of the last appointment of the day.</summary>
        public const int ClosingHour = 17;

        /// <summary>How many days ahead a customer can schedule.</summary>
        public const int MaxDaysAhead = 30;
    }
}
