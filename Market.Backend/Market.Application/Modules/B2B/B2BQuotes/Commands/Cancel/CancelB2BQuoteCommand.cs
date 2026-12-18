namespace Market.Application.Modules.B2B.B2BQuotes.Commands.Cancel;

/// <summary>
/// The company gives up. Allowed only before it gets an offer.
/// </summary>
public sealed class CancelB2BQuoteCommand : IRequest<Unit>
{
    [JsonIgnore]
    public int Id { get; set; }

    /// <summary>Why the request is cancelled. (optional)</summary>
    public string? Note { get; set; }
}
