namespace Market.Application.Modules.Buyback.Appointments.Queries.ListFreeSlots;

/// <summary>
/// All free times from now to 30 days ahead, so the page can color the whole calendar with one call.
/// There is no paging: the calendar needs every time, and there are at most about 370 of them.
/// </summary>
public sealed class ListFreeSlotsQuery : IRequest<List<ListFreeSlotsQueryDto>>
{
}
