namespace Market.Application.Modules.Buyback.BuybackRequests.Commands.RejectAfterAppointment;

/// <summary>
/// An employee closes a scheduled request: the customer did not come, or the item is not as described.
/// The decision is final.
/// </summary>
public sealed class RejectAfterAppointmentCommand : IRequest<Unit>
{
    [JsonIgnore]
    public int Id { get; set; }

    /// <summary>Why the request is rejected. The customer sees it in the status history.</summary>
    public string Reason { get; set; } = string.Empty;
}
