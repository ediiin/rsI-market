using Market.Domain.Entities.Buyback;

namespace Market.Application.Modules.Buyback.BuybackRequests.Commands.Complete;

/// <summary>
/// An employee checked the item in the store, agreed on the price with the customer and paid them.
/// The decision is final.
/// </summary>
public sealed class CompleteBuybackRequestCommand : IRequest<Unit>
{
    [JsonIgnore]
    public int Id { get; set; }

    /// <summary>Real condition, 1 (poor) to 5 (like new).</summary>
    public int ConditionGrade { get; set; }

    /// <summary>Price paid to the customer.</summary>
    public decimal FinalPrice { get; set; }

    /// <summary>1 = cash, 2 = bank transfer.</summary>
    public PayoutMethod PayoutMethod { get; set; }

    /// <summary>What was found at the check. The customer sees it. (optional)</summary>
    public string? Note { get; set; }
}
