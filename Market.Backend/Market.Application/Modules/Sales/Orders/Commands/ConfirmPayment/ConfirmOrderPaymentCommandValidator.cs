namespace Market.Application.Modules.Sales.Orders.Commands.ConfirmPayment;

public sealed class ConfirmOrderPaymentCommandValidator : AbstractValidator<ConfirmOrderPaymentCommand>
{
    public ConfirmOrderPaymentCommandValidator()
    {
        RuleFor(x => x.Payload)
            .NotEmpty().WithMessage("Poruka je prazna.");

        RuleFor(x => x.Signature)
            .NotEmpty().WithMessage("Potpis je obavezan.");
    }
}
