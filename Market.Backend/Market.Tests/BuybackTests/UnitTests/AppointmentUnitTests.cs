using Market.Application.Abstractions;
using Market.Application.Common.Exceptions;
using Market.Application.Modules.Buyback.Appointments.Queries.List;
using Market.Application.Modules.Buyback.Appointments.Queries.ListFreeSlots;
using Market.Application.Modules.Buyback.BuybackRequests.Commands.RejectAfterAppointment;
using Market.Application.Modules.Buyback.BuybackRequests.Commands.ScheduleAppointment;
using Market.Domain.Entities.Buyback;
using Market.Domain.Entities.Catalog;
using Market.Domain.Entities.Identity;
using Microsoft.Extensions.Time.Testing;

namespace Market.Tests.BuybackTests.UnitTests;

/// <summary>
/// Appointments: free times, scheduling, a change of time and rejecting once the appointment has started.
/// </summary>
public class AppointmentUnitTests
{
    private const int EmployeeId = 100;

    // Friday, 10:00 in the store (winter time, UTC+1).
    private static readonly DateTime FridayAtTen = new(2026, 12, 18, 9, 0, 0, DateTimeKind.Utc);

    // Now: Thursday 17.12.2026, 13:00 in the store.
    private readonly FakeTimeProvider _clock = new(new DateTimeOffset(2026, 12, 17, 12, 0, 0, TimeSpan.Zero));

    // One database per test; every context below is a new request to the same database.
    private readonly string _databaseName = Guid.NewGuid().ToString();

    private DatabaseContext NewContext()
    {
        var options = new DbContextOptionsBuilder<DatabaseContext>()
            .UseInMemoryDatabase(_databaseName)
            .Options;

        return new DatabaseContext(options, _clock);
    }

    private async Task<BuybackRequestEntity> AddRequestAsync(BuybackStatus status = BuybackStatus.PreApproved,
        DateTime? startsAtUtc = null, AppointmentStatus appointmentStatus = AppointmentStatus.Scheduled)
    {
        await using var context = NewContext();
        var number = $"BUY-{await context.BuybackRequests.CountAsync() + 1}";

        var request = new BuybackRequestEntity
        {
            ReferenceNumber = number, DeviceName = "PlayStation 5", Description = "Ispravno", CustomerConditionGrade = 4, Status = status,
            MarketUser = new MarketUserEntity { Firstname = "Nina", Lastname = "Kupac", Email = $"{number}@test.local", PasswordHash = "x" },
            ProductCategory = new ProductCategoryEntity { Name = "Konzole", IsEnabled = true },
            Appointment = startsAtUtc is null ? null : new AppointmentEntity { StartsAtUtc = startsAtUtc.Value, Status = appointmentStatus }
        };
        context.BuybackRequests.Add(request);
        await context.SaveChangesAsync();

        return request;
    }

    private async Task<List<DateTime>> FreeSlotsAsync()
    {
        await using var context = NewContext();
        var slots = await new ListFreeSlotsQueryHandler(context, _clock).Handle(new ListFreeSlotsQuery(), CancellationToken.None);
        return slots.Select(x => x.StartsAtUtc).ToList();
    }

    private async Task ScheduleAsync(int id, int userId, DateTime startsAtUtc)
    {
        await using var context = NewContext();
        await new ScheduleAppointmentCommandHandler(context, new FakeUser(userId, isEmployee: false), _clock).Handle(
            new ScheduleAppointmentCommand { Id = id, StartsAtUtc = startsAtUtc }, CancellationToken.None);
    }

    private async Task RejectAsync(int id, FakeUser user)
    {
        await using var context = NewContext();
        await new RejectAfterAppointmentCommandHandler(context, user, _clock).Handle(
            new RejectAfterAppointmentCommand { Id = id, Reason = " Kupac nije došao " }, CancellationToken.None);
    }

    [Fact]
    public async Task FreeSlots_ReturnsWorkingDaysForNext30Days()
    {
        // Act
        var slots = await FreeSlotsAsync();

        // Assert: today from 13:30 (7 times) and 21 working days with 16 times each
        Assert.Equal(7 + 21 * 16, slots.Count);
        Assert.Equal(new DateTime(2026, 12, 17, 12, 30, 0, DateTimeKind.Utc), slots[0]);  // today 13:30
        Assert.Equal(new DateTime(2026, 12, 18, 8, 0, 0, DateTimeKind.Utc), slots[7]);    // tomorrow 9:00
        Assert.Equal(new DateTime(2027, 1, 15, 15, 30, 0, DateTimeKind.Utc), slots[^1]);  // 15.1. 16:30, because 16.1. is Saturday
        Assert.DoesNotContain(slots, x => x.DayOfWeek is DayOfWeek.Saturday or DayOfWeek.Sunday);
        Assert.Equal(slots.Order(), slots);
    }

    [Fact]
    public async Task FreeSlots_WithoutTakenTimes_CancelledTimeIsFree()
    {
        // Arrange: 10:00 is taken, the appointment at 10:30 was cancelled
        await AddRequestAsync(BuybackStatus.AppointmentScheduled, FridayAtTen);
        await AddRequestAsync(BuybackStatus.Cancelled, FridayAtTen.AddMinutes(30), AppointmentStatus.Cancelled);

        // Act
        var slots = await FreeSlotsAsync();

        // Assert
        Assert.DoesNotContain(FridayAtTen, slots);
        Assert.Contains(FridayAtTen.AddMinutes(30), slots);
    }

    [Fact]
    public async Task FreeSlots_ClockChange_UsesStoreTime()
    {
        // Arrange: summer time starts on Sunday 28.3.2027
        _clock.SetUtcNow(new DateTimeOffset(2027, 3, 25, 20, 0, 0, TimeSpan.Zero));

        // Act
        var slots = await FreeSlotsAsync();

        // Assert: 9:00 in the store is 8:00 UTC in winter and 7:00 UTC in summer
        Assert.Equal(new DateTime(2027, 3, 26, 8, 0, 0, DateTimeKind.Utc), slots[0]);
        Assert.Equal(new DateTime(2027, 3, 29, 7, 0, 0, DateTimeKind.Utc), slots[16]);
    }

    [Fact]
    public async Task FreeSlots_FirstAndLastTime_CanBeScheduled()
    {
        // Arrange
        var request = await AddRequestAsync();
        var slots = await FreeSlotsAsync();

        // Act: the first and the last free time
        await ScheduleAsync(request.Id, request.MarketUserId, slots[0]);
        await ScheduleAsync(request.Id, request.MarketUserId, slots[^1]);

        // Assert
        Assert.DoesNotContain(slots[^1], await FreeSlotsAsync());
    }

    [Fact]
    public async Task Schedule_ThenChangeTime_KeepsOneAppointmentAndWholeHistory()
    {
        // Arrange
        var request = await AddRequestAsync();

        // Act: schedule, choose another time, send the same time again
        await ScheduleAsync(request.Id, request.MarketUserId, FridayAtTen);
        await ScheduleAsync(request.Id, request.MarketUserId, FridayAtTen.AddHours(1));
        await ScheduleAsync(request.Id, request.MarketUserId, FridayAtTen.AddHours(1));

        // Assert
        await using var context = NewContext();
        var saved = await context.BuybackRequests.Include(x => x.StatusHistory).SingleAsync();
        var appointment = await context.Appointments.SingleAsync();
        Assert.Equal(BuybackStatus.AppointmentScheduled, saved.Status);
        Assert.Equal(AppointmentStatus.Scheduled, appointment.Status);
        Assert.Equal(FridayAtTen.AddHours(1), appointment.StartsAtUtc);
        Assert.Equal(["Termin: 18.12.2026. 10:00", "Termin: 18.12.2026. 11:00"],
            saved.StatusHistory.OrderBy(x => x.Id).Select(x => x.Note!));
    }

    [Fact]
    public async Task Schedule_MissedAppointment_CanGetNewTime()
    {
        // Arrange: the customer did not come yesterday
        var request = await AddRequestAsync(BuybackStatus.AppointmentScheduled, FridayAtTen.AddDays(-2));

        // Act
        await ScheduleAsync(request.Id, request.MarketUserId, FridayAtTen);

        // Assert
        await using var context = NewContext();
        Assert.Equal(FridayAtTen, (await context.Appointments.SingleAsync()).StartsAtUtc);
    }

    [Fact]
    public async Task Schedule_TakenTime_Throws_CancelledTimeIsFree()
    {
        // Arrange
        await AddRequestAsync(BuybackStatus.AppointmentScheduled, FridayAtTen);
        await AddRequestAsync(BuybackStatus.Cancelled, FridayAtTen.AddHours(1), AppointmentStatus.Cancelled);
        var request = await AddRequestAsync();

        // Act + Assert
        await Assert.ThrowsAsync<MarketConflictException>(() => ScheduleAsync(request.Id, request.MarketUserId, FridayAtTen));
        await ScheduleAsync(request.Id, request.MarketUserId, FridayAtTen.AddHours(1));
    }

    [Theory]
    [InlineData("2026-12-17T11:30:00Z", "appointment.inPast")]              // today at 12:30
    [InlineData("2027-01-18T09:00:00Z", "appointment.tooFarAhead")]
    [InlineData("2026-12-19T09:00:00Z", "appointment.outsideWorkingHours")] // Saturday
    [InlineData("2026-12-18T07:30:00Z", "appointment.outsideWorkingHours")] // 8:30
    [InlineData("2026-12-18T16:00:00Z", "appointment.outsideWorkingHours")] // 17:00
    [InlineData("2026-12-18T09:15:00Z", "appointment.outsideWorkingHours")] // 10:15
    public async Task Schedule_WrongTime_Throws(string startsAtUtc, string code)
    {
        // Arrange
        var request = await AddRequestAsync();

        // Act
        var ex = await Assert.ThrowsAsync<MarketBusinessRuleException>(() =>
            ScheduleAsync(request.Id, request.MarketUserId, DateTimeOffset.Parse(startsAtUtc).UtcDateTime));

        // Assert
        Assert.Equal(code, ex.Code);
    }

    [Theory]
    [InlineData(BuybackStatus.Submitted)]
    [InlineData(BuybackStatus.Rejected)]
    [InlineData(BuybackStatus.Completed)]
    [InlineData(BuybackStatus.Cancelled)]
    public async Task Schedule_WrongStatus_Throws(BuybackStatus status)
    {
        // Arrange
        var request = await AddRequestAsync(status);

        // Act
        var ex = await Assert.ThrowsAsync<MarketBusinessRuleException>(() => ScheduleAsync(request.Id, request.MarketUserId, FridayAtTen));

        // Assert
        Assert.Equal("buyback.appointment.notAllowed", ex.Code);
    }

    [Fact]
    public async Task Schedule_SomebodyElsesRequest_ThrowsNotFound()
    {
        // Arrange
        var request = await AddRequestAsync();

        // Act + Assert
        await Assert.ThrowsAsync<MarketNotFoundException>(() => ScheduleAsync(request.Id, request.MarketUserId + 1, FridayAtTen));
    }

    [Fact]
    public async Task RejectAfterAppointment_OnlyOnceItHasStarted()
    {
        // Arrange
        var request = await AddRequestAsync(BuybackStatus.AppointmentScheduled, FridayAtTen);

        // Act: one minute before the appointment, then at its start
        _clock.SetUtcNow(FridayAtTen.AddMinutes(-1));
        var tooEarly = await Assert.ThrowsAsync<MarketBusinessRuleException>(() => RejectAsync(request.Id, new FakeUser(EmployeeId)));
        _clock.SetUtcNow(FridayAtTen);
        await RejectAsync(request.Id, new FakeUser(EmployeeId));

        // Assert
        await using var context = NewContext();
        var saved = await context.BuybackRequests.Include(x => x.Appointment).Include(x => x.StatusHistory).SingleAsync();
        Assert.Equal("buyback.rejectAfterAppointment.notStarted", tooEarly.Code);
        Assert.Equal(BuybackStatus.Rejected, saved.Status);
        Assert.Equal(AppointmentStatus.Cancelled, saved.Appointment!.Status);
        var history = Assert.Single(saved.StatusHistory);
        Assert.Equal(BuybackStatus.Rejected, history.Status);
        Assert.Equal("Kupac nije došao", history.Note);
        Assert.Equal(EmployeeId, history.ChangedByUserId);
    }

    [Theory]
    [InlineData(BuybackStatus.Submitted)]
    [InlineData(BuybackStatus.PreApproved)]
    [InlineData(BuybackStatus.Completed)]
    [InlineData(BuybackStatus.Cancelled)]
    public async Task RejectAfterAppointment_NotScheduled_Throws(BuybackStatus status)
    {
        // Arrange
        var request = await AddRequestAsync(status);

        // Act
        var ex = await Assert.ThrowsAsync<MarketBusinessRuleException>(() => RejectAsync(request.Id, new FakeUser(EmployeeId)));

        // Assert
        Assert.Equal("buyback.rejectAfterAppointment.notScheduled", ex.Code);
    }

    [Fact]
    public async Task RejectAfterAppointment_OwnRequestOrCustomer_Throws()
    {
        // Arrange
        var request = await AddRequestAsync(BuybackStatus.AppointmentScheduled, FridayAtTen.AddDays(-2));

        // Act + Assert
        var own = await Assert.ThrowsAsync<MarketBusinessRuleException>(() => RejectAsync(request.Id, new FakeUser(request.MarketUserId)));
        Assert.Equal("buyback.review.ownRequest", own.Code);
        await Assert.ThrowsAsync<MarketForbiddenException>(() => RejectAsync(request.Id, new FakeUser(EmployeeId, isEmployee: false)));
        await Assert.ThrowsAsync<MarketNotFoundException>(() => RejectAsync(999, new FakeUser(EmployeeId)));
    }

    [Fact]
    public async Task Appointment_TimeChangedInTheMeantime_SaveFails()
    {
        // Arrange: an employee has already read the missed appointment
        var request = await AddRequestAsync(BuybackStatus.AppointmentScheduled, FridayAtTen.AddDays(-2));
        await using var employeeContext = NewContext();
        var appointment = await employeeContext.Appointments.SingleAsync();

        // Act: the customer is faster and chooses a new time
        await ScheduleAsync(request.Id, request.MarketUserId, FridayAtTen);
        appointment.Status = AppointmentStatus.Cancelled;

        // Assert
        await Assert.ThrowsAsync<DbUpdateConcurrencyException>(() => employeeContext.SaveChangesAsync());
    }

    [Fact]
    public async Task List_ReturnsOneDayByTime_WithoutCancelled()
    {
        // Arrange
        await AddRequestAsync(BuybackStatus.AppointmentScheduled, FridayAtTen.AddHours(2));
        await AddRequestAsync(BuybackStatus.Completed, FridayAtTen, AppointmentStatus.Completed);
        await AddRequestAsync(BuybackStatus.Cancelled, FridayAtTen.AddHours(1), AppointmentStatus.Cancelled);
        await AddRequestAsync(BuybackStatus.AppointmentScheduled, FridayAtTen.AddDays(3));
        await using var context = NewContext();
        var query = new ListAppointmentsQuery { Date = new DateOnly(2026, 12, 18) };

        // Act
        var list = await new ListAppointmentsQueryHandler(context, new FakeUser(EmployeeId)).Handle(query, CancellationToken.None);

        // Assert
        Assert.Equal(["BUY-2", "BUY-1"], list.Select(x => x.ReferenceNumber));
        Assert.Equal("Nina Kupac", list[0].CustomerName);
        await Assert.ThrowsAsync<MarketForbiddenException>(() =>
            new ListAppointmentsQueryHandler(context, new FakeUser(EmployeeId, isEmployee: false)).Handle(query, CancellationToken.None));
    }

    [Fact]
    public void Validators_MissingValues_AreInvalid()
    {
        Assert.Equal("Date", Assert.Single(new ListAppointmentsQueryValidator().Validate(new ListAppointmentsQuery()).Errors).PropertyName);
        Assert.Equal("StartsAtUtc", Assert.Single(
            new ScheduleAppointmentCommandValidator().Validate(new ScheduleAppointmentCommand { Id = 1 }).Errors).PropertyName);
        Assert.Equal("Reason", Assert.Single(
            new RejectAfterAppointmentCommandValidator().Validate(new RejectAfterAppointmentCommand { Id = 1, Reason = " " }).Errors).PropertyName);
    }

    private sealed class FakeUser(int userId, bool isEmployee = true) : IAppCurrentUser
    {
        public int? UserId => userId;
        public string? Email => null;
        public bool IsAuthenticated => true;
        public bool IsAdmin => false;
        public bool IsManager => false;
        public bool IsEmployee => isEmployee;
    }
}
