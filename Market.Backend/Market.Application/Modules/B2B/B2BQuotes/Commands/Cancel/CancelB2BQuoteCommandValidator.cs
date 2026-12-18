using Market.Domain.Entities.B2B;

namespace Market.Application.Modules.B2B.B2BQuotes.Commands.Cancel;

public sealed class CancelB2BQuoteCommandValidator : AbstractValidator<CancelB2BQuoteCommand>
{
    public CancelB2BQuoteCommandValidator()
    {
        RuleFor(x => x.Id).GreaterThan(0);

        RuleFor(x => x.Note)
            .MaximumLength(B2BQuoteStatusHistoryEntity.Constraints.NoteMaxLength)
                .WithMessage($"Razlog može imati najviše {B2BQuoteStatusHistoryEntity.Constraints.NoteMaxLength} znakova.");
    }
}
