using Market.Domain.Entities.Buyback;

namespace Market.Application.Modules.Buyback.BuybackRequests.Commands.RejectAfterAppointment;

public sealed class RejectAfterAppointmentCommandValidator : AbstractValidator<RejectAfterAppointmentCommand>
{
    public RejectAfterAppointmentCommandValidator()
    {
        RuleFor(x => x.Id).GreaterThan(0);

        RuleFor(x => x.Reason)
            .NotEmpty().WithMessage("Razlog odbijanja je obavezan.")
            .MaximumLength(BuybackStatusHistoryEntity.Constraints.NoteMaxLength)
                .WithMessage($"Razlog može imati najviše {BuybackStatusHistoryEntity.Constraints.NoteMaxLength} znakova.");
    }
}
