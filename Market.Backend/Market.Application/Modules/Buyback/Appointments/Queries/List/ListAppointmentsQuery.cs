namespace Market.Application.Modules.Buyback.Appointments.Queries.List;

/// <summary>
/// Schedule of the store for one day. One day has at most 16 appointments, so there is no paging.
/// </summary>
public sealed class ListAppointmentsQuery : IRequest<List<ListAppointmentsQueryDto>>
{
    /// <summary>Day in the store, e.g. 2026-12-18.</summary>
    public DateOnly Date { get; init; }
}
