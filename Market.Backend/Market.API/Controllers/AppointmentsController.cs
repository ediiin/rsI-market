using Market.Application.Modules.Buyback.Appointments.Queries.List;
using Market.Application.Modules.Buyback.Appointments.Queries.ListFreeSlots;
using Market.Shared.Constants;

namespace Market.API.Controllers;

/// <summary>
/// Appointments for the buyback. Every action needs a login (fallback policy).
/// An appointment is scheduled with <c>PUT /BuybackRequests/{id}/appointment</c>.
/// </summary>
[ApiController]
[Route("[controller]")]
public class AppointmentsController(ISender sender) : ControllerBase
{
    /// <summary>
    /// All free times from now to 30 days ahead, oldest first.
    /// </summary>
    [HttpGet("free-slots")]
    public async Task<List<ListFreeSlotsQueryDto>> ListFreeSlots(CancellationToken ct)
    {
        var result = await sender.Send(new ListFreeSlotsQuery(), ct);
        return result;
    }

    /// <summary>
    /// Schedule for one day, without cancelled appointments.
    /// </summary>
    [HttpGet]
    [Authorize(Policy = PolicyNames.Employee)] // admin or employee
    public async Task<List<ListAppointmentsQueryDto>> List([FromQuery] ListAppointmentsQuery query, CancellationToken ct)
    {
        var result = await sender.Send(query, ct);
        return result;
    }
}
