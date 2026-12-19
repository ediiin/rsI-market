using Market.Domain.Entities.Sales;

namespace Market.Application.Modules.B2B.B2BQuotes.Commands.Accept;

public sealed class AcceptB2BQuoteCommandValidator : AbstractValidator<AcceptB2BQuoteCommand>
{
    public AcceptB2BQuoteCommandValidator()
    {
        RuleFor(x => x.Id).GreaterThan(0);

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
    }
}
