using Market.Domain.Entities.Buyback;

namespace Market.Application.Modules.Buyback.BuybackRequests.Commands.Complete;

public sealed class CompleteBuybackRequestCommandValidator : AbstractValidator<CompleteBuybackRequestCommand>
{
    public CompleteBuybackRequestCommandValidator()
    {
        RuleFor(x => x.Id).GreaterThan(0);

        // Missing values arrive as 0, so the next three rules also make the fields required.
        RuleFor(x => x.ConditionGrade)
            .InclusiveBetween(BuybackRequestEntity.Constraints.ConditionGradeMin, BuybackRequestEntity.Constraints.ConditionGradeMax)
                .WithMessage($"Stanje je obavezno i mora biti od {BuybackRequestEntity.Constraints.ConditionGradeMin} do {BuybackRequestEntity.Constraints.ConditionGradeMax}.");

        RuleFor(x => x.FinalPrice)
            .GreaterThan(0).WithMessage("Konačna cijena je obavezna i mora biti veća od 0.")
            .PrecisionScale(18, 2, ignoreTrailingZeros: true)
                .WithMessage("Konačna cijena može imati najviše 2 decimale i 16 cifara prije zareza.");

        RuleFor(x => x.PayoutMethod)
            .IsInEnum().WithMessage("Način isplate je obavezan: gotovina ili račun.");

        RuleFor(x => x.Note)
            .MaximumLength(BuybackAppraisalEntity.Constraints.NoteMaxLength)
                .WithMessage($"Napomena može imati najviše {BuybackAppraisalEntity.Constraints.NoteMaxLength} znakova.");
    }
}
