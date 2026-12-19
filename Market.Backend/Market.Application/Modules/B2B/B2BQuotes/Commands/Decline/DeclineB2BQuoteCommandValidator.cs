using Market.Domain.Entities.B2B;

namespace Market.Application.Modules.B2B.B2BQuotes.Commands.Decline;

public sealed class DeclineB2BQuoteCommandValidator : AbstractValidator<DeclineB2BQuoteCommand>
{
    public DeclineB2BQuoteCommandValidator()
    {
        RuleFor(x => x.Id).GreaterThan(0);

        RuleFor(x => x.Note)
            .MaximumLength(B2BQuoteStatusHistoryEntity.Constraints.NoteMaxLength)
                .WithMessage($"Razlog može imati najviše {B2BQuoteStatusHistoryEntity.Constraints.NoteMaxLength} znakova.");
    }
}
