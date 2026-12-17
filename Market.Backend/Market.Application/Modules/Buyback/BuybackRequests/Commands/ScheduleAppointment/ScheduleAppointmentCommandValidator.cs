namespace Market.Application.Modules.Buyback.BuybackRequests.Commands.ScheduleAppointment;

public sealed class ScheduleAppointmentCommandValidator : AbstractValidator<ScheduleAppointmentCommand>
{
    public ScheduleAppointmentCommandValidator()
    {
        RuleFor(x => x.Id).GreaterThan(0);

        RuleFor(x => x.StartsAtUtc)
            .NotEmpty().WithMessage("Vrijeme termina je obavezno.");
    }
}
