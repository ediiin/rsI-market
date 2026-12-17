namespace Market.Application.Modules.Buyback.Appointments.Queries.ListFreeSlots;

public sealed class ListFreeSlotsQueryDto
{
    /// <summary>Start of the appointment (UTC). The same value is sent when the customer schedules it.</summary>
    public required DateTime StartsAtUtc { get; init; }
}
