using Market.Domain.Entities.B2B;

namespace Market.Application.Modules.B2B.B2BQuotes.Commands.Create;

public sealed class CreateB2BQuoteCommandValidator : AbstractValidator<CreateB2BQuoteCommand>
{
    public CreateB2BQuoteCommandValidator()
    {
        RuleFor(x => x.CompanyName)
            .NotEmpty().WithMessage("Naziv firme je obavezan.")
            .MaximumLength(B2BQuoteEntity.Constraints.CompanyNameMaxLength)
                .WithMessage($"Naziv firme može imati najviše {B2BQuoteEntity.Constraints.CompanyNameMaxLength} znakova.");

        RuleFor(x => x.CompanyIdNumber)
            .NotEmpty().WithMessage("ID broj firme je obavezan.")
            .Matches($"^[0-9]{{{B2BQuoteEntity.Constraints.CompanyIdNumberLength}}}$")
                .WithMessage($"ID broj firme mora imati tačno {B2BQuoteEntity.Constraints.CompanyIdNumberLength} cifara.");

        RuleFor(x => x.ContactName)
            .NotEmpty().WithMessage("Kontakt osoba je obavezna.")
            .MaximumLength(B2BQuoteEntity.Constraints.ContactNameMaxLength)
                .WithMessage($"Kontakt osoba može imati najviše {B2BQuoteEntity.Constraints.ContactNameMaxLength} znakova.");

        RuleFor(x => x.ContactPhone)
            .NotEmpty().WithMessage("Telefon je obavezan.")
            .MaximumLength(B2BQuoteEntity.Constraints.ContactPhoneMaxLength)
                .WithMessage($"Telefon može imati najviše {B2BQuoteEntity.Constraints.ContactPhoneMaxLength} znakova.");

        RuleFor(x => x.Note)
            .MaximumLength(B2BQuoteEntity.Constraints.NoteMaxLength)
                .WithMessage($"Napomena može imati najviše {B2BQuoteEntity.Constraints.NoteMaxLength} znakova.");

        // Cascade Stop: only the first problem is reported, so the rules below never get a null item.
        RuleFor(x => x.Items)
            .Cascade(CascadeMode.Stop)
            .NotEmpty().WithMessage("Zahtjev mora imati bar jednu stavku.")
            .Must(items => items.All(i => i is not null)).WithMessage("Stavka ne može biti prazna.")
            .Must(items => items.Count <= B2BQuoteEntity.Constraints.MaxItems)
                .WithMessage($"Zahtjev može imati najviše {B2BQuoteEntity.Constraints.MaxItems} stavki.")
            .Must(items => items.Select(i => new { i.ProductId, i.VariantId }).Distinct().Count() == items.Count)
                .WithMessage("Isti proizvod s istom opcijom se ne može pojaviti više puta u zahtjevu.");

        RuleForEach(x => x.Items).ChildRules(item =>
        {
            item.RuleFor(i => i.ProductId)
                .GreaterThan(0).WithMessage("Proizvod je obavezan.");

            // Null is allowed here; whether the product has options is checked in the handler.
            item.RuleFor(i => i.VariantId)
                .GreaterThan(0).WithMessage("Opcija nije ispravna.");

            item.RuleFor(i => i.Quantity)
                .InclusiveBetween(1, B2BQuoteEntity.Constraints.MaxQuantityPerItem)
                .WithMessage($"Količina mora biti od 1 do {B2BQuoteEntity.Constraints.MaxQuantityPerItem}.");
        });
    }
}
