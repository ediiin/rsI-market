namespace Market.Application.Modules.Buyback.BuybackRequests.Commands.Cancel;

/// <summary>
/// The customer gives up. Allowed only before the item is sold to the shop.
/// </summary>
public sealed class CancelBuybackRequestCommand : IRequest<Unit>
{
    [JsonIgnore]
    public int Id { get; set; }

    /// <summary>Why the request is cancelled. (optional)</summary>
    public string? Note { get; set; }
}
