using Market.Domain.Entities.B2B;

namespace Market.Application.Modules.B2B.B2BQuotes.Queries.Preview;

public sealed class PreviewB2BQuoteQueryValidator : AbstractValidator<PreviewB2BQuoteQuery>
{
    public PreviewB2BQuoteQueryValidator()
    {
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
