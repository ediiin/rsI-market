using Market.Domain.Entities.Sales;

namespace Market.Application.Modules.Sales.Orders.Commands.Update;

public class UpdateOrderCommand : IRequest<int>
{
    [JsonIgnore]
    public int Id { get; set; }
    public string? Note { get; set; }

    /// <summary>1 = courier, 2 = store pickup. Null leaves the delivery of the order as it is.</summary>
    public DeliveryMethodType? DeliveryMethod { get; set; }

    /// <summary>One of the customer's own addresses. Required for a courier, otherwise null.</summary>
    public int? AddressId { get; set; }

    public List<UpdateOrderCommandItem> Items { get; set; } = [];
}

public class UpdateOrderCommandItem
{
    public int Id { get; set; }
    public int ProductId { get; set; }

    /// <summary>Chosen option. Required when the product has options, otherwise null.</summary>
    public int? VariantId { get; set; }

    public decimal Quantity { get; set; }
}