using Market.Domain.Entities.Buyback;

namespace Market.Application.Modules.Buyback.BuybackRequests.Commands.Cancel;

public sealed class CancelBuybackRequestCommandValidator : AbstractValidator<CancelBuybackRequestCommand>
{
    public CancelBuybackRequestCommandValidator()
    {
        RuleFor(x => x.Id).GreaterThan(0);

        RuleFor(x => x.Note)
            .MaximumLength(BuybackStatusHistoryEntity.Constraints.NoteMaxLength)
                .WithMessage($"Razlog može imati najviše {BuybackStatusHistoryEntity.Constraints.NoteMaxLength} znakova.");
    }
}
