namespace Market.Application.Modules.Buyback.BuybackRequests.Commands.PreApprove;

/// <summary>
/// An employee accepts the request from the photos; the customer can then choose an appointment.
/// </summary>
public sealed class PreApproveBuybackRequestCommand : IRequest<Unit>
{
    [JsonIgnore]
    public int Id { get; set; }

    /// <summary>Approximate price. The final price is offered after the check in the store.</summary>
    public decimal EstimatedPrice { get; set; }

    /// <summary>Message to the customer, e.g. "Ponesite i punjač". (optional)</summary>
    public string? Note { get; set; }
}
