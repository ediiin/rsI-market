namespace Market.Application.Modules.Buyback.BuybackRequests.Commands.Reject;

/// <summary>
/// An employee rejects the request. The decision is final.
/// </summary>
public sealed class RejectBuybackRequestCommand : IRequest<Unit>
{
    [JsonIgnore]
    public int Id { get; set; }

    /// <summary>Why the request is rejected. The customer sees it in the status history.</summary>
    public string Reason { get; set; } = string.Empty;
}
