namespace Market.Application.Modules.Sales.Orders.Commands.Create;

public class CreateOrderCommand : IRequest<int>
{
    public string? Note { get; set; }

    public List<CreateOrderCommandItem> Items { get; set; } = [];
}

public class CreateOrderCommandItem
{
    public int ProductId { get; set; }

    /// <summary>Chosen option. Required when the product has options, otherwise null.</summary>
    public int? VariantId { get; set; }

    public decimal Quantity { get; set; }
}