namespace Market.Application.Modules.Sales.Orders.Commands.RefundPayment;

/// <summary>
/// The admin sends the whole card payment of a cancelled order back to the customer.
/// </summary>
public sealed class RefundOrderPaymentCommand : IRequest<Unit>
{
    [JsonIgnore]
    public int Id { get; set; }
}
