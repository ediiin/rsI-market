using Market.Domain.Entities.B2B;

namespace Market.Application.Modules.B2B.B2BQuotes.Commands.Offer;

public sealed class OfferB2BQuoteCommandValidator : AbstractValidator<OfferB2BQuoteCommand>
{
    public OfferB2BQuoteCommandValidator()
    {
        RuleFor(x => x.Id).GreaterThan(0);

        RuleFor(x => x.ValidDays)
            .InclusiveBetween(1, B2BQuoteEntity.Constraints.MaxOfferValidDays)
            .WithMessage($"Ponuda može važiti od 1 do {B2BQuoteEntity.Constraints.MaxOfferValidDays} dana.");

        RuleFor(x => x.Note)
            .MaximumLength(B2BQuoteStatusHistoryEntity.Constraints.NoteMaxLength)
                .WithMessage($"Napomena može imati najviše {B2BQuoteStatusHistoryEntity.Constraints.NoteMaxLength} znakova.");

        // Cascade Stop: only the first problem is reported, so the rules below never get a null item.
        RuleFor(x => x.Items)
            .Cascade(CascadeMode.Stop)
            .NotEmpty().WithMessage("Ponuda mora imati stavke.")
            .Must(items => items.All(i => i is not null)).WithMessage("Stavka ne može biti prazna.")
            .Must(items => items.Count <= B2BQuoteEntity.Constraints.MaxItems)
                .WithMessage($"Ponuda može imati najviše {B2BQuoteEntity.Constraints.MaxItems} stavki.")
            .Must(items => items.Select(i => i.ItemId).Distinct().Count() == items.Count)
                .WithMessage("Ista stavka se ne može pojaviti više puta u ponudi.")
            .Must(items => items.Any(i => i.OfferedQuantity > 0))
                .WithMessage("Bar jedna stavka mora biti ponuđena. Ako ne možete ništa ponuditi, odbijte zahtjev.");

        RuleForEach(x => x.Items).ChildRules(item =>
        {
            item.RuleFor(i => i.ItemId)
                .GreaterThan(0).WithMessage("Stavka je obavezna.");

            // Whether it is more than requested or more than the stock is checked in the handler (database).
            item.RuleFor(i => i.OfferedQuantity)
                .InclusiveBetween(0, B2BQuoteEntity.Constraints.MaxQuantityPerItem)
                .WithMessage($"Ponuđena količina mora biti od 0 do {B2BQuoteEntity.Constraints.MaxQuantityPerItem}.");

            // The column has 2 decimals: 0.125 would be calculated as 12.5 % but saved as 13 %.
            item.RuleFor(i => i.DiscountPercent)
                .InclusiveBetween(0m, B2BQuoteEntity.Constraints.MaxOfferDiscountPercent)
                .WithMessage($"Popust mora biti od 0 do {B2BQuoteEntity.Constraints.MaxOfferDiscountPercent * 100:0} %.")
                .PrecisionScale(18, 2, ignoreTrailingZeros: true)
                .WithMessage("Popust mora biti cijeli broj procenata (npr. 0.15 za 15 %).");
        });
    }
}
