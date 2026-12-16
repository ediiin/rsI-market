namespace Market.Domain.Entities.Sales;

/// <summary>
/// How the customer gets the ordered products.
/// </summary>
public enum DeliveryMethodType
{
    /// <summary>
    /// A courier brings the order to the customer's address.
    /// </summary>
    Courier = 1,

    /// <summary>
    /// The customer picks up the order in the store.
    /// </summary>
    StorePickup = 2
}
