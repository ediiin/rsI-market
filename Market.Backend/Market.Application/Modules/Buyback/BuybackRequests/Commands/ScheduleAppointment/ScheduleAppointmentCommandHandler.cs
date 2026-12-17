using Market.Domain.Entities.Buyback;

namespace Market.Application.Modules.Buyback.BuybackRequests.Commands.ScheduleAppointment;

public sealed class ScheduleAppointmentCommandHandler(IAppDbContext ctx, IAppCurrentUser currentUser, TimeProvider timeProvider)
    : IRequestHandler<ScheduleAppointmentCommand, Unit>
{
    public async Task<Unit> Handle(ScheduleAppointmentCommand request, CancellationToken ct)
    {
        var userId = currentUser.UserId
            ?? throw new MarketUnauthorizedException("Korisnik nije prijavljen.");

        // Only the customer schedules; for everybody else (also the staff) the request does not exist here.
        var buybackRequest = await ctx.BuybackRequests
            .Include(x => x.Appointment)
            .FirstOrDefaultAsync(x => x.Id == request.Id && x.MarketUserId == userId, ct)
            ?? throw new MarketNotFoundException($"Zahtjev za otkup (ID={request.Id}) nije pronađen.");

        // Rule 1: an approved request gets an appointment, a scheduled one can get another time.
        if (buybackRequest.Status != BuybackStatus.PreApproved && buybackRequest.Status != BuybackStatus.AppointmentScheduled)
            throw new MarketBusinessRuleException("buyback.appointment.notAllowed",
                $"Za zahtjev {buybackRequest.ReferenceNumber} se ne može zakazati termin.");

        // The database has UTC, the working hours are by the clock in the store.
        var nowUtc = timeProvider.GetUtcNow().UtcDateTime;
        var startsAtUtc = request.StartsAtUtc.AsUtc();
        var timeZone = TimeZoneInfo.FindSystemTimeZoneById(AppointmentEntity.Constraints.TimeZoneId);
        var startsAtLocal = TimeZoneInfo.ConvertTimeFromUtc(startsAtUtc, timeZone);
        var todayLocal = TimeZoneInfo.ConvertTimeFromUtc(nowUtc, timeZone).Date;

        // Rule 2: in the future, but not too far ahead.
        if (startsAtUtc <= nowUtc)
            throw new MarketBusinessRuleException("appointment.inPast", "Termin mora biti u budućnosti.");

        if (startsAtLocal.Date > todayLocal.AddDays(AppointmentEntity.Constraints.MaxDaysAhead))
            throw new MarketBusinessRuleException("appointment.tooFarAhead",
                $"Termin može biti najviše {AppointmentEntity.Constraints.MaxDaysAhead} dana unaprijed.");

        // Rule 3: Monday to Friday, within the working hours, exactly on the hour or half past.
        if (startsAtLocal.DayOfWeek is DayOfWeek.Saturday or DayOfWeek.Sunday
            || startsAtLocal.Hour < AppointmentEntity.Constraints.OpeningHour
            || startsAtLocal.Hour >= AppointmentEntity.Constraints.ClosingHour
            || startsAtLocal.TimeOfDay.TotalMinutes % AppointmentEntity.Constraints.DurationMinutes != 0)
        {
            throw new MarketBusinessRuleException("appointment.outsideWorkingHours",
                $"Termini su od ponedjeljka do petka, od {AppointmentEntity.Constraints.OpeningHour}:00 do "
                + $"{AppointmentEntity.Constraints.ClosingHour}:00, svakih {AppointmentEntity.Constraints.DurationMinutes} minuta.");
        }

        // Rule 4: nobody else has this time. The unique index stops two customers who choose it at the same moment.
        var isTaken = await ctx.Appointments.AnyAsync(x => x.StartsAtUtc == startsAtUtc
            && x.Status == AppointmentStatus.Scheduled
            && x.BuybackRequestId != buybackRequest.Id, ct);

        if (isTaken)
            throw new MarketConflictException("Termin je već zauzet. Izaberite drugi.");

        if (buybackRequest.Appointment is null)
        {
            buybackRequest.Appointment = new AppointmentEntity 
            { 
                StartsAtUtc = startsAtUtc, 
                Status = AppointmentStatus.Scheduled 
            };
            buybackRequest.Status = BuybackStatus.AppointmentScheduled;
        }
        else if (buybackRequest.Appointment.StartsAtUtc != startsAtUtc)
        {
            buybackRequest.Appointment.StartsAtUtc = startsAtUtc;
        }
        else
        {
            // The same time again: nothing to change.
            return Unit.Value;
        }

        // The appointment keeps only the last time, so every chosen time is written in the history.
        ctx.BuybackStatusHistories.Add(new BuybackStatusHistoryEntity
        {
            BuybackRequestId = buybackRequest.Id,
            Status = BuybackStatus.AppointmentScheduled,
            ChangedAtUtc = nowUtc,
            Note = $"Termin: {startsAtLocal:dd.MM.yyyy. HH:mm}",
            ChangedByUserId = userId
        });

        await ctx.SaveChangesAsync(ct);

        return Unit.Value;
    }
}
