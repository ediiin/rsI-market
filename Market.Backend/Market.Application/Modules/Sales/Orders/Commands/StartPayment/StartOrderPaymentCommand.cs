namespace Market.Application.Modules.Sales.Orders.Commands.StartPayment;

/// <summary>
/// The customer wants to pay a confirmed order by card. Returns the address of the payment page.
/// </summary>
public sealed class StartOrderPaymentCommand : IRequest<StartOrderPaymentCommandDto>
{
    [JsonIgnore]
    public int Id { get; set; }
}
