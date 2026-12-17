using Market.Application.Abstractions;
using Market.Application.Common.Exceptions;
using Market.Application.Modules.Buyback.BuybackRequests.Commands.PreApprove;
using Market.Application.Modules.Buyback.BuybackRequests.Commands.Reject;
using Market.Application.Modules.Buyback.BuybackRequests.Queries.List;
using Market.Domain.Entities.Buyback;
using Market.Domain.Entities.Catalog;
using Market.Domain.Entities.Identity;
using Microsoft.Extensions.Time.Testing;

namespace Market.Tests.BuybackTests.UnitTests;

/// <summary>
/// Review of a buyback request: only the staff, only a submitted request, never their own.
/// </summary>
public class BuybackReviewUnitTests
{
    private const int EmployeeId = 100;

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

    private async Task<int> AddRequestAsync(BuybackStatus status = BuybackStatus.Submitted, string deviceName = "PlayStation 5",
        string referenceNumber = "BUY-TEST-1", ProductCategoryEntity? category = null)
    {
        await using var context = NewContext();
        if (category is not null)
            context.Attach(category);

        var request = new BuybackRequestEntity
        {
            ReferenceNumber = referenceNumber, DeviceName = deviceName, Description = "Ispravno", CustomerConditionGrade = 4, Status = status,
            MarketUser = new MarketUserEntity { Firstname = "Nina", Lastname = "Kupac", Email = $"{referenceNumber}@test.local", PasswordHash = "x" },
            ProductCategory = category ?? new ProductCategoryEntity { Name = "Konzole", IsEnabled = true }
        };
        context.BuybackRequests.Add(request);
        await context.SaveChangesAsync();

        return request.Id;
    }

    private async Task PreApproveAsync(int id, FakeUser user)
    {
        await using var context = NewContext();
        await new PreApproveBuybackRequestCommandHandler(context, user, _clock).Handle(
            new PreApproveBuybackRequestCommand { Id = id, EstimatedPrice = 400m, Note = " Ponesite i punjač " }, CancellationToken.None);
    }

    private async Task RejectAsync(int id, FakeUser user)
    {
        await using var context = NewContext();
        await new RejectBuybackRequestCommandHandler(context, user, _clock).Handle(
            new RejectBuybackRequestCommand { Id = id, Reason = " Uređaj je prestar " }, CancellationToken.None);
    }

    [Fact]
    public async Task PreApprove_SavesPriceStatusAndMessage()
    {
        // Arrange
        var id = await AddRequestAsync();

        // Act
        await PreApproveAsync(id, new FakeUser(EmployeeId));

        // Assert
        await using var context = NewContext();
        var request = await context.BuybackRequests.Include(x => x.StatusHistory).SingleAsync();
        Assert.Equal(BuybackStatus.PreApproved, request.Status);
        Assert.Equal(400m, request.EstimatedPrice);
        var history = Assert.Single(request.StatusHistory);
        Assert.Equal(BuybackStatus.PreApproved, history.Status);
        Assert.Equal("Ponesite i punjač", history.Note);
        Assert.Equal(EmployeeId, history.ChangedByUserId);
    }

    [Fact]
    public async Task Reject_SavesStatusAndReason_WithoutPrice()
    {
        // Arrange
        var id = await AddRequestAsync();

        // Act
        await RejectAsync(id, new FakeUser(EmployeeId));

        // Assert
        await using var context = NewContext();
        var request = await context.BuybackRequests.Include(x => x.StatusHistory).SingleAsync();
        Assert.Equal(BuybackStatus.Rejected, request.Status);
        Assert.Null(request.EstimatedPrice);
        Assert.Equal("Uređaj je prestar", Assert.Single(request.StatusHistory).Note);
    }

    [Theory]
    [InlineData(BuybackStatus.PreApproved)]
    [InlineData(BuybackStatus.Rejected)]
    [InlineData(BuybackStatus.AppointmentScheduled)]
    [InlineData(BuybackStatus.Completed)]
    [InlineData(BuybackStatus.Cancelled)]
    public async Task Review_NotSubmitted_Throws(BuybackStatus status)
    {
        // Arrange
        var id = await AddRequestAsync(status);

        // Act
        var approve = await Assert.ThrowsAsync<MarketBusinessRuleException>(() => PreApproveAsync(id, new FakeUser(EmployeeId)));
        var reject = await Assert.ThrowsAsync<MarketBusinessRuleException>(() => RejectAsync(id, new FakeUser(EmployeeId)));

        // Assert
        Assert.Equal("buyback.review.notSubmitted", approve.Code);
        Assert.Equal("buyback.review.notSubmitted", reject.Code);
    }

    [Fact]
    public async Task Review_OwnRequest_Throws()
    {
        // Arrange: the employee is the customer of this request
        var id = await AddRequestAsync();
        await using var context = NewContext();
        var ownerId = (await context.BuybackRequests.SingleAsync()).MarketUserId;

        // Act
        var approve = await Assert.ThrowsAsync<MarketBusinessRuleException>(() => PreApproveAsync(id, new FakeUser(ownerId)));
        var reject = await Assert.ThrowsAsync<MarketBusinessRuleException>(() => RejectAsync(id, new FakeUser(ownerId)));

        // Assert
        Assert.Equal("buyback.review.ownRequest", approve.Code);
        Assert.Equal("buyback.review.ownRequest", reject.Code);
    }

    [Fact]
    public async Task Review_ByCustomer_ThrowsForbidden()
    {
        // Arrange
        var id = await AddRequestAsync();

        // Act + Assert
        await Assert.ThrowsAsync<MarketForbiddenException>(() => PreApproveAsync(id, new FakeUser(EmployeeId, isEmployee: false)));
        await Assert.ThrowsAsync<MarketForbiddenException>(() => RejectAsync(id, new FakeUser(EmployeeId, isEmployee: false)));
    }

    [Fact]
    public async Task Review_MissingRequest_ThrowsNotFound()
    {
        await Assert.ThrowsAsync<MarketNotFoundException>(() => PreApproveAsync(999, new FakeUser(EmployeeId)));
        await Assert.ThrowsAsync<MarketNotFoundException>(() => RejectAsync(999, new FakeUser(EmployeeId)));
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-5)]
    public void PreApproveValidator_PriceNotPositive_IsInvalid(int price)
    {
        // Act
        var result = new PreApproveBuybackRequestCommandValidator().Validate(
            new PreApproveBuybackRequestCommand { Id = 1, EstimatedPrice = price });

        // Assert
        Assert.Equal("EstimatedPrice", Assert.Single(result.Errors).PropertyName);
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    public void RejectValidator_WithoutReason_IsInvalid(string reason)
    {
        // Act
        var result = new RejectBuybackRequestCommandValidator().Validate(new RejectBuybackRequestCommand { Id = 1, Reason = reason });

        // Assert
        Assert.Equal("Reason", Assert.Single(result.Errors).PropertyName);
    }

    [Fact]
    public async Task List_SearchAndMainCategory_ReturnMatchingRequests()
    {
        // Arrange: a main category with one subcategory, and another category
        var main = new ProductCategoryEntity { Name = "Komponente", IsEnabled = true };
        var sub = new ProductCategoryEntity { Name = "Grafičke kartice", IsEnabled = true, ParentCategory = main };
        await using (var context = NewContext())
        {
            context.ProductCategories.AddRange(main, sub);
            await context.SaveChangesAsync();
        }

        await AddRequestAsync(deviceName: "Intel i5", referenceNumber: "BUY-A", category: main);
        await AddRequestAsync(deviceName: "RTX 3070", referenceNumber: "BUY-B", category: sub);
        await AddRequestAsync(deviceName: "PlayStation 5", referenceNumber: "BUY-C");

        // Act
        var byMain = await ListAsync(new ListBuybackRequestsQuery { ProductCategoryId = main.Id });
        var bySub = await ListAsync(new ListBuybackRequestsQuery { ProductCategoryId = sub.Id });
        var byName = await ListAsync(new ListBuybackRequestsQuery { Search = " playstation " });
        var byNumber = await ListAsync(new ListBuybackRequestsQuery { Search = "buy-a" });

        // Assert
        Assert.Equal(["BUY-A", "BUY-B"], byMain.Order());
        Assert.Equal(["BUY-B"], bySub);
        Assert.Equal(["BUY-C"], byName);
        Assert.Equal(["BUY-A"], byNumber);
    }

    private async Task<List<string>> ListAsync(ListBuybackRequestsQuery query)
    {
        await using var context = NewContext();
        var page = await new ListBuybackRequestsQueryHandler(context, new FakeUser(EmployeeId)).Handle(query, CancellationToken.None);
        return page.Items.Select(x => x.ReferenceNumber).ToList();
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
