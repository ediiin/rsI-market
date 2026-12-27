using Market.Application.Modules.Dashboard.Queries.GetPerformance;
using Market.Application.Modules.Dashboard.Queries.GetSales;
using Market.Domain.Entities.B2B;
using Market.Domain.Entities.Buyback;
using Market.Domain.Entities.Catalog;
using Market.Domain.Entities.Identity;
using Market.Domain.Entities.Sales;
using Microsoft.Extensions.Time.Testing;

namespace Market.Tests.DashboardTests.UnitTests;

/// <summary>
/// Average times from the status history and the percent of cancelled orders, in the chosen period.
/// </summary>
public class PerformanceDashboardUnitTests
{
    /// <summary>December 22nd 2026, 13:00 in the store. The last 7 days start on December 16th.</summary>
    private static readonly DateTime Now = Utc(12, 22);

    private readonly FakeTimeProvider _clock = new(new DateTimeOffset(Now));

    // One database per test; every context below is a new request to the same database.
    private readonly string _databaseName = Guid.NewGuid().ToString();

    private DatabaseContext NewContext()
    {
        var options = new DbContextOptionsBuilder<DatabaseContext>()
            .UseInMemoryDatabase(_databaseName)
            .Options;

        return new DatabaseContext(options, _clock);
    }

    private static DateTime Utc(int month, int day, int hour = 12, int minute = 0)
        => new(2026, month, day, hour, minute, 0, DateTimeKind.Utc);

    private async Task AddOrderAsync(OrderStatusType status, DateTime orderedAtUtc, params (OrderStatusType Status, DateTime At)[] history)
    {
        await using var context = NewContext();
        var order = new OrderEntity
        {
            ReferenceNumber = Guid.NewGuid().ToString("N")[..20], MarketUserId = 1, OrderedAtUtc = orderedAtUtc, Status = status, TotalAmount = 100m
        };
        context.Orders.Add(order);
        foreach (var step in history)
            context.OrderStatusHistories.Add(new OrderStatusHistoryEntity { Order = order, Status = step.Status, ChangedAtUtc = step.At });
        await context.SaveChangesAsync();
    }

    private async Task AddB2BQuoteAsync(params (B2BQuoteStatus Status, DateTime At)[] history)
    {
        await using var context = NewContext();
        var reference = Guid.NewGuid().ToString("N")[..20];
        var quote = new B2BQuoteEntity
        {
            ReferenceNumber = reference, CompanyName = "Firma", CompanyIdNumber = "4200000000001", ContactName = "Nina", ContactPhone = "061",
            MarketUser = new MarketUserEntity { Firstname = "Nina", Lastname = "Kupac", Email = $"{reference}@test.local", PasswordHash = "x" },
            Status = history[^1].Status
        };
        context.B2BQuotes.Add(quote);
        foreach (var step in history)
            context.B2BQuoteStatusHistories.Add(new B2BQuoteStatusHistoryEntity { B2BQuote = quote, Status = step.Status, ChangedAtUtc = step.At });
        await context.SaveChangesAsync();
    }

    private async Task AddBuybackRequestAsync(params (BuybackStatus Status, DateTime At)[] history)
    {
        await using var context = NewContext();
        var reference = Guid.NewGuid().ToString("N")[..20];
        var request = new BuybackRequestEntity
        {
            ReferenceNumber = reference, DeviceName = "PS5", Description = "Ispravno", CustomerConditionGrade = 4,
            MarketUser = new MarketUserEntity { Firstname = "Nina", Lastname = "Kupac", Email = $"{reference}@test.local", PasswordHash = "x" },
            ProductCategory = new ProductCategoryEntity { Name = reference, IsEnabled = true },
            Status = history[^1].Status
        };
        context.BuybackRequests.Add(request);
        foreach (var step in history)
            context.BuybackStatusHistories.Add(new BuybackStatusHistoryEntity { BuybackRequest = request, Status = step.Status, ChangedAtUtc = step.At });
        await context.SaveChangesAsync();
    }

    private async Task<GetPerformanceDashboardQueryDto> GetAsync(DashboardPeriod period)
    {
        await using var context = NewContext();
        return await new GetPerformanceDashboardQueryHandler(context, _clock)
            .Handle(new GetPerformanceDashboardQuery { Period = period }, CancellationToken.None);
    }

    [Theory]
    [InlineData(DashboardPeriod.Last7Days, 12, 16)]
    [InlineData(DashboardPeriod.Last30Days, 11, 23)]
    [InlineData(DashboardPeriod.ThisYear, 1, 1)]
    public async Task WithoutData_EverythingIsNull(DashboardPeriod period, int month, int day)
    {
        // Act
        var result = await GetAsync(period);

        // Assert
        Assert.Equal((new DateOnly(2026, month, day), new DateOnly(2026, 12, 22)), (result.From, result.To));
        Assert.Null(result.OrderCompletionHours);
        Assert.Null(result.B2BAnswerHours);
        Assert.Null(result.BuybackAnswerHours);
        Assert.Null(result.CancelledOrdersPercent);
    }

    [Fact]
    public async Task OrderCompletion_IsFromConfirmedToCompleted_InThePeriodItWasCompleted()
    {
        // Arrange: 48 h and 24 h
        await AddOrderAsync(OrderStatusType.Completed, Utc(12, 10),
            (OrderStatusType.Draft, Utc(12, 10)), (OrderStatusType.Confirmed, Utc(12, 14)),
            (OrderStatusType.Shipped, Utc(12, 15)), (OrderStatusType.Completed, Utc(12, 16)));
        await AddOrderAsync(OrderStatusType.Completed, Utc(12, 20),
            (OrderStatusType.Confirmed, Utc(12, 20)), (OrderStatusType.Completed, Utc(12, 21)));

        // Not counted: completed before the period, not completed yet, and old data without the confirmed step.
        await AddOrderAsync(OrderStatusType.Completed, Utc(12, 1), (OrderStatusType.Confirmed, Utc(12, 1)), (OrderStatusType.Completed, Utc(12, 15)));
        await AddOrderAsync(OrderStatusType.Shipped, Utc(12, 17), (OrderStatusType.Confirmed, Utc(12, 17)), (OrderStatusType.Shipped, Utc(12, 18)));
        await AddOrderAsync(OrderStatusType.Completed, Utc(12, 17), (OrderStatusType.Completed, Utc(12, 18)));

        // Act
        var last7Days = await GetAsync(DashboardPeriod.Last7Days);
        var last30Days = await GetAsync(DashboardPeriod.Last30Days);

        // Assert
        Assert.Equal(36, last7Days.OrderCompletionHours);
        Assert.Equal(136, last30Days.OrderCompletionHours); // (48 + 24 + 336) / 3
    }

    [Fact]
    public async Task B2BAnswer_IsAnOfferOrARejection_ButNotWhatTheCompanyDid()
    {
        // Arrange: 6 h and 2 h
        await AddB2BQuoteAsync((B2BQuoteStatus.Submitted, Utc(12, 18, 8)), (B2BQuoteStatus.Offered, Utc(12, 18, 14)), (B2BQuoteStatus.Accepted, Utc(12, 21)));
        await AddB2BQuoteAsync((B2BQuoteStatus.Submitted, Utc(12, 19, 8)), (B2BQuoteStatus.Rejected, Utc(12, 19, 10)));
        await AddB2BQuoteAsync((B2BQuoteStatus.Submitted, Utc(12, 19)), (B2BQuoteStatus.Cancelled, Utc(12, 20)));
        await AddB2BQuoteAsync((B2BQuoteStatus.Submitted, Utc(12, 1)));

        // Act
        var result = await GetAsync(DashboardPeriod.Last7Days);

        // Assert
        Assert.Equal(4, result.B2BAnswerHours);
    }

    [Fact]
    public async Task BuybackAnswer_IsOnlyTheFirstOne()
    {
        // Arrange: 3 h and 5 h; the rejection in the store two days later is not the first answer
        await AddBuybackRequestAsync((BuybackStatus.Submitted, Utc(12, 18, 8)), (BuybackStatus.PreApproved, Utc(12, 18, 11)),
            (BuybackStatus.AppointmentScheduled, Utc(12, 19)), (BuybackStatus.Rejected, Utc(12, 20)));
        await AddBuybackRequestAsync((BuybackStatus.Submitted, Utc(12, 19, 8)), (BuybackStatus.Rejected, Utc(12, 19, 13)));
        await AddBuybackRequestAsync((BuybackStatus.Submitted, Utc(12, 19)), (BuybackStatus.Cancelled, Utc(12, 20)));

        // Act
        var result = await GetAsync(DashboardPeriod.Last7Days);

        // Assert
        Assert.Equal(4, result.BuybackAnswerHours);
    }

    [Fact]
    public async Task CancelledOrders_ArePartOfTheOrdersMadeInThePeriod()
    {
        // Arrange: 1 of 3 in the period; 23:30 UTC on 15.12. is already 16.12. in the store
        await AddOrderAsync(OrderStatusType.Cancelled, Utc(12, 15, 23, 30));
        await AddOrderAsync(OrderStatusType.Draft, Utc(12, 20));
        await AddOrderAsync(OrderStatusType.Completed, Utc(12, 21));
        await AddOrderAsync(OrderStatusType.Cancelled, Utc(12, 15, 22, 30));

        // Act
        var last7Days = await GetAsync(DashboardPeriod.Last7Days);
        var last30Days = await GetAsync(DashboardPeriod.Last30Days);

        // Assert
        Assert.Equal(33.3, last7Days.CancelledOrdersPercent);
        Assert.Equal(50, last30Days.CancelledOrdersPercent);
    }
}
