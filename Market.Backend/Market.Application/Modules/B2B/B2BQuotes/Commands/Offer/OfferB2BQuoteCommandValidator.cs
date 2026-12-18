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

        RuleFor(x => x.Items)
            .NotEmpty().WithMessage("Ponuda mora imati stavke.")
            .Must(items => items.Count <= B2BQuoteEntity.Constraints.MaxItems)
                .WithMessage($"Ponuda može imati najviše {B2BQuoteEntity.Constraints.MaxItems} stavki.");

        RuleFor(x => x.Items)
            .Must(items => items.Select(i => i.ItemId).Distinct().Count() == items.Count)
                .WithMessage("Ista stavka se ne može pojaviti više puta u ponudi.")
            .Must(items => items.Any(i => i.OfferedQuantity > 0))
                .WithMessage("Bar jedna stavka mora biti ponuđena. Ako ne možete ništa ponuditi, odbijte zahtjev.")
            .When(x => x.Items is not null && x.Items.Count > 0);

        RuleForEach(x => x.Items).ChildRules(item =>
        {
            item.RuleFor(i => i.ItemId)
                .GreaterThan(0).WithMessage("Stavka je obavezna.");

            // Whether it is more than requested or more than the stock is checked in the handler (database).
            item.RuleFor(i => i.OfferedQuantity)
                .InclusiveBetween(0, B2BQuoteEntity.Constraints.MaxQuantityPerItem)
                .WithMessage($"Ponuđena količina mora biti od 0 do {B2BQuoteEntity.Constraints.MaxQuantityPerItem}.");

            item.RuleFor(i => i.DiscountPercent)
                .InclusiveBetween(0m, B2BQuoteEntity.Constraints.MaxOfferDiscountPercent)
                .WithMessage($"Popust mora biti od 0 do {B2BQuoteEntity.Constraints.MaxOfferDiscountPercent * 100:0} %.");
        });
    }
}
