namespace Market.Application.Modules.Sales.Orders.Commands.StartPayment;

public sealed class StartOrderPaymentCommandDto
{
    /// <summary>Stripe page on which the customer enters the card.</summary>
    public required string Url { get; init; }
}
