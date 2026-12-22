using Market.Domain.Entities.Buyback;

namespace Market.Application.Modules.Buyback.BuybackRequests.Commands.PreApprove;

public sealed class PreApproveBuybackRequestCommandValidator : AbstractValidator<PreApproveBuybackRequestCommand>
{
    public PreApproveBuybackRequestCommandValidator()
    {
        RuleFor(x => x.Id).GreaterThan(0);

        // A missing price arrives as 0, so this rule also makes the price required.
        RuleFor(x => x.EstimatedPrice)
            .GreaterThan(0).WithMessage("Okvirna cijena je obavezna i mora biti veća od 0.")
            .PrecisionScale(18, 2, ignoreTrailingZeros: true)
                .WithMessage("Okvirna cijena može imati najviše 2 decimale i 16 cifara prije zareza.");

        RuleFor(x => x.Note)
            .MaximumLength(BuybackStatusHistoryEntity.Constraints.NoteMaxLength)
                .WithMessage($"Poruka može imati najviše {BuybackStatusHistoryEntity.Constraints.NoteMaxLength} znakova.");
    }
}
