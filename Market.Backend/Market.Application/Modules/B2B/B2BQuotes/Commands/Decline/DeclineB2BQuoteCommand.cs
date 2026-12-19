namespace Market.Application.Modules.B2B.B2BQuotes.Commands.Decline;

/// <summary>
/// The company does not accept the offer. The decision is final.
/// </summary>
public sealed class DeclineB2BQuoteCommand : IRequest<Unit>
{
    [JsonIgnore]
    public int Id { get; set; }

    /// <summary>Why the offer is declined. (optional)</summary>
    public string? Note { get; set; }
}
