namespace Market.Application.Modules.Sales.Carts.Commands.AddItem;

/// <summary>
/// Adds a product (or one of its options) to the caller's cart; returns the ID of the cart item.
/// </summary>
public sealed class AddCartItemCommand : IRequest<int>
{
    public int ProductId { get; set; }

    /// <summary>Chosen option. Required when the product has options, otherwise null.</summary>
    public int? VariantId { get; set; }

    public int Quantity { get; set; }
}
