using Market.Domain.Entities.Buyback;

namespace Market.Application.Modules.Buyback.Appointments.Queries.List;

public sealed class ListAppointmentsQueryHandler(IAppDbContext ctx, IAppCurrentUser currentUser)
    : IRequestHandler<ListAppointmentsQuery, List<ListAppointmentsQueryDto>>
{
    public async Task<List<ListAppointmentsQueryDto>> Handle(ListAppointmentsQuery request, CancellationToken ct)
    {
        // Defense in depth: the endpoint is already protected by the "Employee" policy (admin or employee).
        if (!currentUser.IsAdmin && !currentUser.IsEmployee)
            throw new MarketForbiddenException("Samo administrator ili radnik može vidjeti raspored termina.");

        // The day starts and ends by the clock in the store, the database has UTC.
        var timeZone = TimeZoneInfo.FindSystemTimeZoneById(AppointmentEntity.Constraints.TimeZoneId);
        var fromUtc = TimeZoneInfo.ConvertTimeToUtc(request.Date.ToDateTime(TimeOnly.MinValue), timeZone);
        var toUtc = TimeZoneInfo.ConvertTimeToUtc(request.Date.ToDateTime(TimeOnly.MaxValue), timeZone);

        return await ctx.Appointments
            .AsNoTracking()
            .Where(x => x.StartsAtUtc >= fromUtc && x.StartsAtUtc <= toUtc && x.Status != AppointmentStatus.Cancelled)
            .OrderBy(x => x.StartsAtUtc)
            .ThenBy(x => x.Id)
            .Select(x => new ListAppointmentsQueryDto
            {
                Id = x.Id,
                StartsAtUtc = x.StartsAtUtc,
                Status = x.Status,
                BuybackRequestId = x.BuybackRequestId,
                ReferenceNumber = x.BuybackRequest.ReferenceNumber,
                CustomerName = x.BuybackRequest.MarketUser.Firstname + " " + x.BuybackRequest.MarketUser.Lastname,
                DeviceName = x.BuybackRequest.DeviceName,
                EstimatedPrice = x.BuybackRequest.EstimatedPrice
            })
            .ToListAsync(ct);
    }
}
