using Market.Domain.Entities.B2B;

namespace Market.Application.Modules.B2B.B2BQuotes.Queries.Preview;

public sealed class PreviewB2BQuoteQueryValidator : AbstractValidator<PreviewB2BQuoteQuery>
{
    public PreviewB2BQuoteQueryValidator()
    {
        RuleFor(x => x.Items)
            .NotEmpty().WithMessage("Zahtjev mora imati bar jednu stavku.")
            .Must(items => items.Count <= B2BQuoteEntity.Constraints.MaxItems)
                .WithMessage($"Zahtjev može imati najviše {B2BQuoteEntity.Constraints.MaxItems} stavki.");

        RuleFor(x => x.Items)
            .Must(items => items.Select(i => new { i.ProductId, i.VariantId }).Distinct().Count() == items.Count)
            .WithMessage("Isti proizvod s istom opcijom se ne može pojaviti više puta u zahtjevu.")
            .When(x => x.Items is not null);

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
