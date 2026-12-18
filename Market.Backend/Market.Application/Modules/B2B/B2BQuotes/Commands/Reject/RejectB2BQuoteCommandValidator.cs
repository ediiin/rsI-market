using Market.Domain.Entities.B2B;

namespace Market.Application.Modules.B2B.B2BQuotes.Commands.Reject;

public sealed class RejectB2BQuoteCommandValidator : AbstractValidator<RejectB2BQuoteCommand>
{
    public RejectB2BQuoteCommandValidator()
    {
        RuleFor(x => x.Id).GreaterThan(0);

        RuleFor(x => x.Reason)
            .NotEmpty().WithMessage("Razlog odbijanja je obavezan.")
            .MaximumLength(B2BQuoteStatusHistoryEntity.Constraints.NoteMaxLength)
                .WithMessage($"Razlog može imati najviše {B2BQuoteStatusHistoryEntity.Constraints.NoteMaxLength} znakova.");
    }
}
