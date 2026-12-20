using Market.Domain.Entities.Sales;

namespace Market.Application.Modules.Sales.Orders.Commands.Create;

public class CreateOrderCommand : IRequest<int>
{
    public string? Note { get; set; }

    /// <summary>1 = courier, 2 = store pickup. Required (nullable, so a missing value gives a clear error).</summary>
    public DeliveryMethodType? DeliveryMethod { get; set; }

    /// <summary>One of the customer's own addresses. Required for a courier, otherwise null.</summary>
    public int? AddressId { get; set; }

    /// <summary>1 = cash on delivery, 2 = card. Required (nullable, so a missing value gives a clear error).</summary>
    public PaymentMethodType? PaymentMethod { get; set; }

    /// <summary>Currency of the payment: "BAM" or "EUR". Cash on delivery is only in BAM.</summary>
    public string? CurrencyCode { get; set; }

    public List<CreateOrderCommandItem> Items { get; set; } = [];
}

public class CreateOrderCommandItem
{
    public int ProductId { get; set; }

    /// <summary>Chosen option. Required when the product has options, otherwise null.</summary>
    public int? VariantId { get; set; }

    public decimal Quantity { get; set; }
}