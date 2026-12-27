using Market.Domain.Entities.Sales;

namespace Market.Application.Modules.Sales.Orders.Commands.Create;

public sealed class CreateOrderCommandValidator : AbstractValidator<CreateOrderCommand>
{
    public CreateOrderCommandValidator()
    {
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

        RuleFor(x => x.PaymentMethod)
            .NotNull().WithMessage("Način plaćanja je obavezan.")
            .IsInEnum().WithMessage("Način plaćanja nije ispravan.");

        RuleFor(x => x.CurrencyCode)
            .Must(code => code == PaymentEntity.Constraints.BaseCurrencyCode || code == PaymentEntity.Constraints.EurCurrencyCode)
                .WithMessage("Valuta mora biti BAM ili EUR.");

        RuleFor(x => x.CurrencyCode)
            .Equal(PaymentEntity.Constraints.BaseCurrencyCode).WithMessage("Pouzeće se plaća samo u KM.")
            .When(x => x.PaymentMethod == PaymentMethodType.CashOnDelivery);

        RuleFor(x => x.Note)
            .MaximumLength(OrderEntity.Constraints.NoteMaxLength)
                .WithMessage($"Napomena može imati najviše {OrderEntity.Constraints.NoteMaxLength} znakova.");

        // Cascade Stop: only the first problem is reported, so the rules below never get a null item.
        RuleFor(x => x.Items)
            .Cascade(CascadeMode.Stop)
            .NotEmpty().WithMessage("Narudžba mora imati bar jednu stavku.")
            .Must(items => items.All(i => i is not null)).WithMessage("Stavka ne može biti prazna.")
            .Must(items => items.Select(i => new { i.ProductId, i.VariantId }).Distinct().Count() == items.Count)
                .WithMessage("Isti proizvod s istom opcijom se ne može pojaviti više puta u narudžbi.");

        RuleForEach(x => x.Items).ChildRules(item =>
        {
            item.RuleFor(i => i.ProductId)
                .GreaterThan(0).WithMessage("Proizvod je obavezan.");

            // Null is allowed here; whether the product has options is checked in the handler.
            item.RuleFor(i => i.VariantId)
                .GreaterThan(0).WithMessage("Opcija nije ispravna.");

            item.RuleFor(i => i.Quantity)
                .GreaterThan(0).WithMessage("Količina mora biti veća od 0.")
                .Must(q => q == decimal.Truncate(q)).WithMessage("Količina mora biti cijeli broj.");
        });
    }
}
