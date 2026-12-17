using Market.Domain.Entities.Buyback;

namespace Market.Application.Modules.Buyback.Appointments.Queries.ListFreeSlots;

public sealed class ListFreeSlotsQueryHandler(IAppDbContext ctx, TimeProvider timeProvider)
    : IRequestHandler<ListFreeSlotsQuery, List<ListFreeSlotsQueryDto>>
{
    public async Task<List<ListFreeSlotsQueryDto>> Handle(ListFreeSlotsQuery request, CancellationToken ct)
    {
        var nowUtc = timeProvider.GetUtcNow().UtcDateTime;

        var taken = await ctx.Appointments
            .AsNoTracking()
            .Where(x => x.Status == AppointmentStatus.Scheduled && x.StartsAtUtc > nowUtc)
            .Select(x => x.StartsAtUtc)
            .ToListAsync(ct);

        // The working hours are by the clock in the store, the database has UTC.
        var timeZone = TimeZoneInfo.FindSystemTimeZoneById(AppointmentEntity.Constraints.TimeZoneId);
        var today = TimeZoneInfo.ConvertTimeFromUtc(nowUtc, timeZone).Date;

        var freeSlots = new List<ListFreeSlotsQueryDto>();

        // Every day from today to the last allowed one...
        for (var day = today; day <= today.AddDays(AppointmentEntity.Constraints.MaxDaysAhead); day = day.AddDays(1))
        {
            if (day.DayOfWeek is DayOfWeek.Saturday or DayOfWeek.Sunday)
                continue;

            // ...and every time of that day: 9:00, 9:30 ... 16:30.
            var startsAt = day.AddHours(AppointmentEntity.Constraints.OpeningHour);
            var closesAt = day.AddHours(AppointmentEntity.Constraints.ClosingHour);

            while (startsAt < closesAt)
            {
                var startsAtUtc = TimeZoneInfo.ConvertTimeToUtc(startsAt, timeZone);

                if (startsAtUtc > nowUtc && !taken.Contains(startsAtUtc))
                    freeSlots.Add(new ListFreeSlotsQueryDto { StartsAtUtc = startsAtUtc });

                startsAt = startsAt.AddMinutes(AppointmentEntity.Constraints.DurationMinutes);
            }
        }

        return freeSlots;
    }
}
