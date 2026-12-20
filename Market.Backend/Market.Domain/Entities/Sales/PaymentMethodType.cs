namespace Market.Domain.Entities.Sales;

/// <summary>
/// How the customer pays for an order.
/// </summary>
public enum PaymentMethodType
{
    /// <summary>
    /// Cash to the courier, or in the store when the order is picked up.
    /// </summary>
    CashOnDelivery = 1,

    /// <summary>
    /// Payment card, before the order is shipped or picked up.
    /// </summary>
    Card = 2
}
