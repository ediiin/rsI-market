using Market.Application.Abstractions;
using Market.Application.Common.Exceptions;
using Market.Application.Modules.Buyback.BuybackRequests.Commands.Complete;
using Market.Application.Modules.Buyback.BuybackRequests.Queries.GetById;
using Market.Domain.Entities.Buyback;
using Market.Domain.Entities.Catalog;
using Market.Domain.Entities.Identity;
using Microsoft.Extensions.Time.Testing;

namespace Market.Tests.BuybackTests.UnitTests;

/// <summary>
/// Completing a buyback in the store: only the staff, only a scheduled request, never their own.
/// </summary>
public class BuybackCompleteUnitTests
{
    private const int EmployeeId = 100;

    private static readonly DateTime StartsAtUtc = new(2026, 12, 18, 9, 0, 0, DateTimeKind.Utc);

    // The day before the appointment: the customer can come earlier.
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

    private async Task<BuybackRequestEntity> AddRequestAsync(BuybackStatus status = BuybackStatus.AppointmentScheduled)
    {
        await using var context = NewContext();
        var request = new BuybackRequestEntity
        {
            ReferenceNumber = "BUY-TEST-1", DeviceName = "PlayStation 5", Description = "Ispravno", CustomerConditionGrade = 5, Status = status,
            MarketUser = new MarketUserEntity { Firstname = "Nina", Lastname = "Kupac", Email = "nina@test.local", PasswordHash = "x" },
            ProductCategory = new ProductCategoryEntity { Name = "Konzole", IsEnabled = true },
            Appointment = new AppointmentEntity { StartsAtUtc = StartsAtUtc, Status = AppointmentStatus.Scheduled }
        };
        context.BuybackRequests.Add(request);
        await context.SaveChangesAsync();

        return request;
    }

    private async Task CompleteAsync(int id, FakeUser user)
    {
        await using var context = NewContext();
        await new CompleteBuybackRequestCommandHandler(context, user, _clock).Handle(new CompleteBuybackRequestCommand
        {
            Id = id, ConditionGrade = 4, FinalPrice = 350m, PayoutMethod = PayoutMethod.Cash, Note = " Ogrebotina na kućištu "
        }, CancellationToken.None);
    }

    [Fact]
    public async Task Complete_SavesAppraisalStatusesAndHistory()
    {
        // Arrange
        var request = await AddRequestAsync();

        // Act
        await CompleteAsync(request.Id, new FakeUser(EmployeeId));

        // Assert
        await using var context = NewContext();
        var saved = await context.BuybackRequests
            .Include(x => x.Appointment).Include(x => x.Appraisal).Include(x => x.StatusHistory).SingleAsync();
        Assert.Equal(BuybackStatus.Completed, saved.Status);
        Assert.Equal(AppointmentStatus.Completed, saved.Appointment!.Status);
        Assert.Equal(4, saved.Appraisal!.ConditionGrade);
        Assert.Equal(350m, saved.Appraisal.FinalPrice);
        Assert.Equal(PayoutMethod.Cash, saved.Appraisal.PayoutMethod);
        Assert.Equal("Ogrebotina na kućištu", saved.Appraisal.Note);
        Assert.Equal(EmployeeId, saved.Appraisal.AppraisedByUserId);
        var history = Assert.Single(saved.StatusHistory);
        Assert.Equal(BuybackStatus.Completed, history.Status);
        Assert.Equal(_clock.GetUtcNow().UtcDateTime, history.ChangedAtUtc);
        Assert.Equal(EmployeeId, history.ChangedByUserId);
    }

    [Fact]
    public async Task Complete_CustomerSeesPriceAndNote()
    {
        // Arrange
        var request = await AddRequestAsync();
        await CompleteAsync(request.Id, new FakeUser(EmployeeId));
        await using var context = NewContext();

        // Act
        var dto = await new GetBuybackRequestByIdQueryHandler(context, new FakeUser(request.MarketUserId, isEmployee: false))
            .Handle(new GetBuybackRequestByIdQuery { Id = request.Id }, CancellationToken.None);

        // Assert
        Assert.Equal(350m, dto.Appraisal!.FinalPrice);
        Assert.Equal(PayoutMethod.Cash, dto.Appraisal.PayoutMethod);
        Assert.Equal("Ogrebotina na kućištu", dto.Appraisal.Note);
    }

    [Theory]
    [InlineData(BuybackStatus.Submitted)]
    [InlineData(BuybackStatus.PreApproved)]
    [InlineData(BuybackStatus.Rejected)]
    [InlineData(BuybackStatus.Completed)]
    [InlineData(BuybackStatus.Listed)]
    [InlineData(BuybackStatus.Cancelled)]
    public async Task Complete_NotScheduled_Throws(BuybackStatus status)
    {
        // Arrange
        var request = await AddRequestAsync(status);

        // Act
        var ex = await Assert.ThrowsAsync<MarketBusinessRuleException>(() => CompleteAsync(request.Id, new FakeUser(EmployeeId)));

        // Assert
        Assert.Equal("buyback.complete.notScheduled", ex.Code);
        await using var context = NewContext();
        Assert.False(await context.BuybackAppraisals.AnyAsync());
    }

    [Fact]
    public async Task Complete_OwnRequestCustomerOrUnknownId_Throws()
    {
        // Arrange
        var request = await AddRequestAsync();

        // Act + Assert
        var own = await Assert.ThrowsAsync<MarketBusinessRuleException>(() => CompleteAsync(request.Id, new FakeUser(request.MarketUserId)));
        Assert.Equal("buyback.complete.ownRequest", own.Code);
        await Assert.ThrowsAsync<MarketForbiddenException>(() => CompleteAsync(request.Id, new FakeUser(EmployeeId, isEmployee: false)));
        await Assert.ThrowsAsync<MarketNotFoundException>(() => CompleteAsync(999, new FakeUser(EmployeeId)));
    }

    [Theory]
    [InlineData(0, 350, 1, 0, "ConditionGrade")]
    [InlineData(6, 350, 1, 0, "ConditionGrade")]
    [InlineData(4, 0, 1, 0, "FinalPrice")]
    [InlineData(4, -1, 1, 0, "FinalPrice")]
    [InlineData(4, 350, 0, 0, "PayoutMethod")]
    [InlineData(4, 350, 3, 0, "PayoutMethod")]
    [InlineData(4, 350, 1, 1001, "Note")]
    [InlineData(1, 350, 2, 1000, null)]
    [InlineData(5, 350, 1, 0, null)]
    public void Validator_ChecksEveryField(int grade, int price, int payoutMethod, int noteLength, string? invalidField)
    {
        // Arrange
        var command = new CompleteBuybackRequestCommand
        {
            Id = 1, ConditionGrade = grade, FinalPrice = price, PayoutMethod = (PayoutMethod)payoutMethod, Note = new string('a', noteLength)
        };

        // Act
        var result = new CompleteBuybackRequestCommandValidator().Validate(command);

        // Assert
        Assert.Equal(invalidField, result.Errors.SingleOrDefault()?.PropertyName);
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
