namespace Market.Application.Modules.Sales.Carts.Commands.UpdateItem;

/// <summary>
/// Changes the quantity of a cart item, saves it for later or returns it to the cart.
/// </summary>
public sealed class UpdateCartItemCommand : IRequest<Unit>
{
    [JsonIgnore]
    public int Id { get; set; }

    public int Quantity { get; set; }

    /// <summary>Required (nullable, so a missing value gives an error and does not move the item by mistake).</summary>
    public bool? IsSavedForLater { get; set; }
}
