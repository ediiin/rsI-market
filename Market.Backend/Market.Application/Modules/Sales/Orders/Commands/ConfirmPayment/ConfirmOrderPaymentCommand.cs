namespace Market.Application.Modules.Sales.Orders.Commands.ConfirmPayment;

/// <summary>
/// Webhook message from Stripe. A finished payment marks the order as paid.
/// </summary>
public sealed class ConfirmOrderPaymentCommand : IRequest<Unit>
{
    /// <summary>The body exactly as received; a single changed character makes the signature invalid.</summary>
    public required string Payload { get; init; }

    /// <summary>Value of the "Stripe-Signature" header.</summary>
    public required string Signature { get; init; }
}
