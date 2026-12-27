using Market.Domain.Entities.Sales;

namespace Market.Application.Modules.B2B.B2BQuotes.Commands.Accept;

public sealed class AcceptB2BQuoteCommandValidator : AbstractValidator<AcceptB2BQuoteCommand>
{
    public AcceptB2BQuoteCommandValidator()
    {
        RuleFor(x => x.Id).GreaterThan(0);

        RuleFor(x => x.Note)
            .MaximumLength(OrderEntity.Constraints.NoteMaxLength)
                .WithMessage($"Napomena može imati najviše {OrderEntity.Constraints.NoteMaxLength} znakova.");

        // The same delivery rules as for a normal order.
        RuleFor(x => x.DeliveryMethod)
            .NotNull().WithMessage("Način dostave je obavezan.")
            .IsInEnum().WithMessage("Način dostave nije ispravan.");

        // Whether the address exists and belongs to the customer is checked in the handler.
        RuleFor(x => x.AddressId)
            .NotNull().WithMessage("Adresa je obavezna za kurirsku dostavu.")
            .GreaterThan(0).WithMessage("Adresa nije ispravna.")
            .When(x => x.DeliveryMethod == DeliveryMethodType.Courier);

        RuleFor(x => x.AddressId)
            .Null().WithMessage("Adresa se bira samo za kurirsku dostavu.")
            .When(x => x.DeliveryMethod != DeliveryMethodType.Courier);

        // The same payment rules as for a normal order.
        RuleFor(x => x.PaymentMethod)
            .NotNull().WithMessage("Način plaćanja je obavezan.")
            .IsInEnum().WithMessage("Način plaćanja nije ispravan.");

        RuleFor(x => x.CurrencyCode)
            .Must(code => code == PaymentEntity.Constraints.BaseCurrencyCode || code == PaymentEntity.Constraints.EurCurrencyCode)
                .WithMessage("Valuta mora biti BAM ili EUR.");

        RuleFor(x => x.CurrencyCode)
            .Equal(PaymentEntity.Constraints.BaseCurrencyCode).WithMessage("Pouzeće se plaća samo u KM.")
            .When(x => x.PaymentMethod == PaymentMethodType.CashOnDelivery);
    }
}
