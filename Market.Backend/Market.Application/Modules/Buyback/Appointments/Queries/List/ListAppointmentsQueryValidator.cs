namespace Market.Application.Modules.Buyback.Appointments.Queries.List;

public sealed class ListAppointmentsQueryValidator : AbstractValidator<ListAppointmentsQuery>
{
    public ListAppointmentsQueryValidator()
    {
        RuleFor(x => x.Date)
            .NotEmpty().WithMessage("Datum je obavezan.");
    }
}
