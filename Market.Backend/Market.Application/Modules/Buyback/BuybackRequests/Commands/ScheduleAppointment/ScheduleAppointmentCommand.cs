namespace Market.Application.Modules.Buyback.BuybackRequests.Commands.ScheduleAppointment;

/// <summary>
/// The customer chooses when to bring the item. If the request already has an appointment, its time is changed.
/// </summary>
public sealed class ScheduleAppointmentCommand : IRequest<Unit>
{
    /// <summary>Id of the buyback request.</summary>
    [JsonIgnore]
    public int Id { get; set; }

    /// <summary>One of the times from <c>GET /Appointments/free-slots</c>.</summary>
    public DateTime StartsAtUtc { get; set; }
}
