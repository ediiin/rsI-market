namespace Market.Application.Modules.B2B.B2BQuotes.Commands.Reject;

/// <summary>
/// An employee rejects the request. The decision is final.
/// </summary>
public sealed class RejectB2BQuoteCommand : IRequest<Unit>
{
    [JsonIgnore]
    public int Id { get; set; }

    /// <summary>Why the request is rejected. The company sees it in the status history.</summary>
    public string Reason { get; set; } = string.Empty;
}
