using Market.Application.Abstractions;
using Market.Application.Common.Exceptions;
using Market.Application.Modules.Buyback.BuybackRequests.Commands.Cancel;
using Market.Application.Modules.Buyback.BuybackRequests.Commands.Create;
using Market.Application.Modules.Buyback.BuybackRequests.Queries.GetById;
using Market.Application.Modules.Buyback.BuybackRequests.Queries.List;
using Market.Domain.Entities.Buyback;
using Market.Domain.Entities.Catalog;
using Market.Domain.Entities.Identity;
using Microsoft.Extensions.Time.Testing;

namespace Market.Tests.BuybackTests.UnitTests;

/// <summary>
/// Customer side of the buyback: a request needs 4 to 8 real photos, a customer sees only their own requests
/// and can cancel only before the appraisal.
/// </summary>
public class BuybackRequestUnitTests
{
    private static readonly byte[] Png = [0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A, 0x00];

    private readonly FakeTimeProvider _clock = new(new DateTimeOffset(2026, 12, 16, 12, 0, 0, TimeSpan.Zero));

    // One database per test; every context below is a new request to the same database.
    private readonly string _databaseName = Guid.NewGuid().ToString();

    private readonly FakeFileStorage _storage = new();

    private int _customerId;
    private int _otherCustomerId;
    private int _employeeId;
    private int _categoryId;

    private DatabaseContext NewContext()
    {
        var options = new DbContextOptionsBuilder<DatabaseContext>()
            .UseInMemoryDatabase(_databaseName)
            .Options;

        return new DatabaseContext(options, _clock);
    }

    private async Task AddUsersAndCategoryAsync(bool isCategoryEnabled = true)
    {
        await using var context = NewContext();
        var customer = new MarketUserEntity { Firstname = "Nina", Lastname = "Kupac", Email = "nina@test.local", PasswordHash = "x" };
        var other = new MarketUserEntity { Firstname = "Iris", Lastname = "Kupac", Email = "iris@test.local", PasswordHash = "x" };
        var employee = new MarketUserEntity { Firstname = "Emir", Lastname = "Radnik", Email = "emir@test.local", PasswordHash = "x" };
        var category = new ProductCategoryEntity { Name = "Konzole", IsEnabled = isCategoryEnabled };
        context.AddRange(customer, other, employee, category);
        await context.SaveChangesAsync();

        (_customerId, _otherCustomerId, _employeeId, _categoryId) = (customer.Id, other.Id, employee.Id, category.Id);
    }

    private CreateBuybackRequestCommand NewCommand(int photoCount = 4)
    {
        return new CreateBuybackRequestCommand
        {
            ProductCategoryId = _categoryId,
            DeviceName = " PlayStation 5 ",
            Brand = " ",
            Description = "Ispravno",
            CustomerConditionGrade = 4,
            ExpectedPrice = 500m,
            Photos = Enumerable.Range(0, photoCount)
                .Select(_ => new CreateBuybackRequestCommandPhoto { Content = Png, ContentType = "image/png" })
                .ToList()
        };
    }

    private async Task<int> CreateAsync(int userId)
    {
        await using var context = NewContext();
        return await new CreateBuybackRequestCommandHandler(context, new FakeUser(userId), _storage, _clock)
            .Handle(NewCommand(), CancellationToken.None);
    }

    private async Task CancelAsync(int id, FakeUser user, string? note = null)
    {
        await using var context = NewContext();
        await new CancelBuybackRequestCommandHandler(context, user, _clock)
            .Handle(new CancelBuybackRequestCommand { Id = id, Note = note }, CancellationToken.None);
    }

    [Theory]
    [InlineData(3, false)]
    [InlineData(4, true)]
    [InlineData(8, true)]
    [InlineData(9, false)]
    public void CreateValidator_PhotoCount_MustBeFourToEight(int count, bool isValid)
    {
        // Arrange
        _categoryId = 1;

        // Act
        var result = new CreateBuybackRequestCommandValidator().Validate(NewCommand(count));

        // Assert
        Assert.Equal(isValid, result.IsValid);
        Assert.All(result.Errors, e => Assert.Equal("Photos", e.PropertyName));
    }

    [Fact]
    public void CreateValidator_OnePhotoIsNotAnImage_IsInvalid()
    {
        // Arrange: a text file declared as PNG
        _categoryId = 1;
        var command = NewCommand();
        command.Photos[2].Content = "this is text"u8.ToArray();

        // Act
        var result = new CreateBuybackRequestCommandValidator().Validate(command);

        // Assert
        Assert.Equal("Sve slike moraju biti ispravne JPEG, PNG ili WEBP slike.", Assert.Single(result.Errors).ErrorMessage);
    }

    [Fact]
    public void CreateValidator_OnePhotoIsTooBig_IsInvalid()
    {
        // Arrange
        _categoryId = 1;
        var command = NewCommand();
        command.Photos[0].Content = [.. Png, .. new byte[CreateBuybackRequestCommand.MaxPhotoSizeBytes]];

        // Act
        var result = new CreateBuybackRequestCommandValidator().Validate(command);

        // Assert
        Assert.Equal("Svaka slika može imati najviše 2 MB.", Assert.Single(result.Errors).ErrorMessage);
    }

    [Fact]
    public async Task Create_SavesRequestPhotosAndFirstStatus()
    {
        // Arrange
        await AddUsersAndCategoryAsync();

        // Act
        var id = await CreateAsync(_customerId);

        // Assert
        await using var context = NewContext();
        var request = await context.BuybackRequests.Include(x => x.Photos).Include(x => x.StatusHistory).SingleAsync(x => x.Id == id);
        Assert.Equal(_customerId, request.MarketUserId);
        Assert.Equal("PlayStation 5", request.DeviceName);
        Assert.Null(request.Brand);
        Assert.StartsWith("BUY-20261216-", request.ReferenceNumber);
        Assert.Equal(4, request.Photos.Count);
        Assert.Equal(BuybackStatus.Submitted, request.Status);
        Assert.Equal(BuybackStatus.Submitted, Assert.Single(request.StatusHistory).Status);
    }

    [Fact]
    public async Task Create_DisabledCategory_ThrowsAndSavesNoPhotos()
    {
        // Arrange
        await AddUsersAndCategoryAsync(isCategoryEnabled: false);

        // Act + Assert
        await Assert.ThrowsAsync<MarketBusinessRuleException>(() => CreateAsync(_customerId));
        Assert.Empty(_storage.Files);
    }

    [Fact]
    public async Task Create_MissingCategory_ThrowsNotFound()
    {
        // Arrange
        await AddUsersAndCategoryAsync();
        _categoryId = 999;

        // Act + Assert
        await Assert.ThrowsAsync<MarketNotFoundException>(() => CreateAsync(_customerId));
    }

    [Fact]
    public async Task Create_ThirdPhotoFails_DeletesTheFirstTwoAndSavesNothing()
    {
        // Arrange
        await AddUsersAndCategoryAsync();
        _storage.FailOnSave = 3;

        // Act + Assert
        await Assert.ThrowsAsync<IOException>(() => CreateAsync(_customerId));
        Assert.Empty(_storage.Files);
        Assert.Equal(2, _storage.DeletedCount);

        await using var context = NewContext();
        Assert.False(await context.BuybackRequests.AnyAsync());
    }

    [Fact]
    public async Task Cancel_ScheduledRequest_FreesTheAppointmentAndSavesTheReason()
    {
        // Arrange
        await AddUsersAndCategoryAsync();
        var id = await CreateAsync(_customerId);
        await using (var context = NewContext())
        {
            var request = await context.BuybackRequests.SingleAsync();
            request.Status = BuybackStatus.AppointmentScheduled;
            context.Appointments.Add(new AppointmentEntity
            {
                BuybackRequestId = id, StartsAtUtc = new DateTime(2026, 12, 18, 9, 0, 0), Status = AppointmentStatus.Scheduled
            });
            await context.SaveChangesAsync();
        }

        // Act
        await CancelAsync(id, new FakeUser(_customerId), " Predomislila sam se ");

        // Assert
        await using var check = NewContext();
        Assert.Equal(BuybackStatus.Cancelled, (await check.BuybackRequests.SingleAsync()).Status);
        Assert.Equal(AppointmentStatus.Cancelled, (await check.Appointments.SingleAsync()).Status);
        var history = await check.BuybackStatusHistories.SingleAsync(x => x.Status == BuybackStatus.Cancelled);
        Assert.Equal("Predomislila sam se", history.Note);
        Assert.Equal(_customerId, history.ChangedByUserId);
    }

    [Theory]
    [InlineData(BuybackStatus.Rejected)]
    [InlineData(BuybackStatus.Appraised)]
    [InlineData(BuybackStatus.Accepted)]
    [InlineData(BuybackStatus.Declined)]
    [InlineData(BuybackStatus.Completed)]
    [InlineData(BuybackStatus.Listed)]
    [InlineData(BuybackStatus.Cancelled)]
    public async Task Cancel_TooLate_Throws(BuybackStatus status)
    {
        // Arrange
        await AddUsersAndCategoryAsync();
        var id = await CreateAsync(_customerId);
        await using (var context = NewContext())
        {
            (await context.BuybackRequests.SingleAsync()).Status = status;
            await context.SaveChangesAsync();
        }

        // Act + Assert
        await Assert.ThrowsAsync<MarketBusinessRuleException>(() => CancelAsync(id, new FakeUser(_customerId)));
    }

    [Fact]
    public async Task Cancel_SomebodyElsesRequest_ThrowsNotFound_AlsoForEmployee()
    {
        // Arrange
        await AddUsersAndCategoryAsync();
        var id = await CreateAsync(_customerId);

        // Act + Assert
        await Assert.ThrowsAsync<MarketNotFoundException>(() => CancelAsync(id, new FakeUser(_otherCustomerId)));
        await Assert.ThrowsAsync<MarketNotFoundException>(() => CancelAsync(id, new FakeUser(_employeeId, isEmployee: true)));
    }

    [Fact]
    public async Task List_CustomerSeesOwnRequests_EmployeeSeesAll()
    {
        // Arrange
        await AddUsersAndCategoryAsync();
        var ownId = await CreateAsync(_customerId);
        await CreateAsync(_otherCustomerId);
        await CancelAsync(ownId, new FakeUser(_customerId));
        await using var context = NewContext();

        // Act
        var own = await new ListBuybackRequestsQueryHandler(context, new FakeUser(_customerId))
            .Handle(new ListBuybackRequestsQuery(), CancellationToken.None);
        var all = await new ListBuybackRequestsQueryHandler(context, new FakeUser(_employeeId, isEmployee: true))
            .Handle(new ListBuybackRequestsQuery(), CancellationToken.None);
        var submitted = await new ListBuybackRequestsQueryHandler(context, new FakeUser(_employeeId, isEmployee: true))
            .Handle(new ListBuybackRequestsQuery { Status = BuybackStatus.Submitted }, CancellationToken.None);

        // Assert
        Assert.Equal(ownId, Assert.Single(own.Items).Id);
        Assert.Equal(2, all.Items.Count);
        Assert.Equal("Iris Kupac", Assert.Single(submitted.Items).CustomerName);
    }

    [Fact]
    public async Task GetById_OnlyEmployeeSeesWhoChangedTheStatus_OtherCustomerGetsNotFound()
    {
        // Arrange
        await AddUsersAndCategoryAsync();
        var id = await CreateAsync(_customerId);
        await using var context = NewContext();
        var query = new GetBuybackRequestByIdQuery { Id = id };

        // Act
        var own = await new GetBuybackRequestByIdQueryHandler(context, new FakeUser(_customerId)).Handle(query, CancellationToken.None);
        var staff = await new GetBuybackRequestByIdQueryHandler(context, new FakeUser(_employeeId, isEmployee: true)).Handle(query, CancellationToken.None);

        // Assert
        Assert.Equal(4, own.PhotoUrls.Count);
        Assert.Null(own.Appointment);
        Assert.Null(own.Appraisal);
        Assert.Null(Assert.Single(own.StatusHistory).ChangedByName);
        Assert.Equal("Nina Kupac", Assert.Single(staff.StatusHistory).ChangedByName);
        await Assert.ThrowsAsync<MarketNotFoundException>(() =>
            new GetBuybackRequestByIdQueryHandler(context, new FakeUser(_otherCustomerId)).Handle(query, CancellationToken.None));
    }

    private sealed class FakeUser(int userId, bool isEmployee = false) : IAppCurrentUser
    {
        public int? UserId => userId;
        public string? Email => null;
        public bool IsAuthenticated => true;
        public bool IsAdmin => false;
        public bool IsManager => false;
        public bool IsEmployee => isEmployee;
    }

    /// <summary>Remembers the files instead of writing them to the disk.</summary>
    private sealed class FakeFileStorage : IFileStorage
    {
        public List<string> Files { get; } = [];
        public int DeletedCount { get; private set; }

        /// <summary>Which save throws, e.g. 3 = the third one. 0 = none.</summary>
        public int FailOnSave { get; set; }

        private int _saveCount;

        public Task<string> SaveAsync(Stream content, string folder, string extension, CancellationToken ct = default)
        {
            _saveCount++;
            if (_saveCount == FailOnSave)
                throw new IOException("Disk is full.");

            var url = $"/uploads/{folder}/{_saveCount}{extension}";
            Files.Add(url);
            return Task.FromResult(url);
        }

        public Task DeleteAsync(string relativeUrl, CancellationToken ct = default)
        {
            Files.Remove(relativeUrl);
            DeletedCount++;
            return Task.CompletedTask;
        }
    }
}
