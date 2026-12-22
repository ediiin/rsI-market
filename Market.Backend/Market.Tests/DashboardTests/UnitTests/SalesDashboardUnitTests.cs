using Market.Application.Modules.Dashboard.Queries.GetSales;
using Market.Domain.Entities.Catalog;
using Market.Domain.Entities.Identity;
using Market.Domain.Entities.Sales;
using Microsoft.Extensions.Time.Testing;

namespace Market.Tests.DashboardTests.UnitTests;

/// <summary>
/// Sales numbers of the dashboard: what counts as a sale, the three periods, the comparison and the lists.
/// </summary>
public class SalesDashboardUnitTests
{
    /// <summary>December 22nd 2026, 13:00 in the store.</summary>
    private static readonly DateTime Now = Utc(2026, 12, 22, 12);

    // Starts early, because a fake clock can only go forward (customers are created at different times).
    private readonly FakeTimeProvider _clock = new(new DateTimeOffset(2025, 1, 1, 0, 0, 0, TimeSpan.Zero));

    // One database per test; every context below is a new request to the same database.
    private readonly string _databaseName = Guid.NewGuid().ToString();

    private DatabaseContext NewContext()
    {
        var options = new DbContextOptionsBuilder<DatabaseContext>()
            .UseInMemoryDatabase(_databaseName)
            .Options;

        return new DatabaseContext(options, _clock);
    }

    private static DateTime Utc(int year, int month, int day, int hour = 12, int minute = 0)
        => new(year, month, day, hour, minute, 0, DateTimeKind.Utc);

    private async Task<int> AddProductAsync(string name, string category = "Periferija", string? mainCategory = null)
    {
        await using var context = NewContext();
        var main = mainCategory is null
            ? null
            : await context.ProductCategories.FirstOrDefaultAsync(x => x.Name == mainCategory)
                ?? new ProductCategoryEntity { Name = mainCategory, IsEnabled = true };
        var product = new ProductEntity
        {
            Name = name, Sku = name, Price = 1m, IsEnabled = true,
            Category = await context.ProductCategories.FirstOrDefaultAsync(x => x.Name == category)
                ?? new ProductCategoryEntity { Name = category, IsEnabled = true, ParentCategory = main }
        };
        context.Products.Add(product);
        await context.SaveChangesAsync();
        return product.Id;
    }

    /// <summary>An order with one item; <paramref name="paidAtUtc"/> is null for an order that is not paid.</summary>
    private async Task AddOrderAsync(DateTime? paidAtUtc, int productId, decimal total, decimal quantity = 1m,
        OrderStatusType status = OrderStatusType.Completed, decimal deliveryPrice = 0m)
    {
        await using var context = NewContext();
        var order = new OrderEntity
        {
            ReferenceNumber = Guid.NewGuid().ToString("N")[..20], MarketUserId = 1, OrderedAtUtc = Now, PaidAtUtc = paidAtUtc,
            Status = status, DeliveryPrice = deliveryPrice, TotalAmount = total + deliveryPrice
        };
        context.OrderItems.Add(new OrderItemEntity
        {
            Order = order, ProductId = productId, Quantity = quantity, UnitPrice = total / quantity,
            Subtotal = total, DiscountAmount = null, DiscountPercent = null, Total = total
        });
        await context.SaveChangesAsync();
    }

    private async Task<GetSalesDashboardQueryDto> GetAsync(DashboardPeriod period)
    {
        _clock.SetUtcNow(Now);
        await using var context = NewContext();
        return await new GetSalesDashboardQueryHandler(context, _clock)
            .Handle(new GetSalesDashboardQuery { Period = period }, CancellationToken.None);
    }

    [Fact]
    public async Task OnlyPaidOrdersThatAreNotCancelled_AreSales_AndDeliveryIsNotRevenue()
    {
        // Arrange
        var productId = await AddProductAsync("Miš");
        await AddOrderAsync(Utc(2026, 12, 20), productId, 100.01m, deliveryPrice: 10m);
        await AddOrderAsync(Utc(2026, 12, 21), productId, 50m, status: OrderStatusType.Paid);
        await AddOrderAsync(Utc(2026, 12, 21), productId, 999m, status: OrderStatusType.Cancelled); // refunded, or it will be
        await AddOrderAsync(null, productId, 888m, status: OrderStatusType.Confirmed);

        // Act
        var result = await GetAsync(DashboardPeriod.Last7Days);

        // Assert
        Assert.Equal(150.01m, result.Revenue.Current);
        Assert.Equal(2, result.SalesCount.Current);
        Assert.Equal(75.01m, result.AverageSale.Current); // 75.005 is rounded up, like all other prices
        Assert.Equal(150.01m, result.RevenueChart.Sum(x => x.Revenue));
        Assert.Equal(150.01m, Assert.Single(result.TopProducts).Revenue);
        Assert.Equal(150.01m, Assert.Single(result.RevenueByCategory).Revenue);
    }

    [Fact]
    public async Task Numbers_AreComparedWithTheSamePeriodBefore()
    {
        // Arrange: 7 days are 16.12. - 22.12., the period before is 9.12. - 15.12. (up to 13:00)
        var productId = await AddProductAsync("Miš");
        await AddOrderAsync(Utc(2026, 12, 16), productId, 59m);
        await AddOrderAsync(Utc(2026, 12, 9), productId, 30m);
        await AddOrderAsync(Utc(2026, 12, 15, 11), productId, 20m);
        await AddOrderAsync(Utc(2026, 12, 15, 14), productId, 500m); // later than 13:00, today is not that far yet
        await AddOrderAsync(Utc(2026, 12, 8), productId, 700m); // too old

        // Act
        var result = await GetAsync(DashboardPeriod.Last7Days);

        // Assert
        Assert.Equal((new DateOnly(2026, 12, 16), new DateOnly(2026, 12, 22)), (result.From, result.To));
        Assert.Equal((new DateOnly(2026, 12, 9), new DateOnly(2026, 12, 15)), (result.PreviousFrom, result.PreviousTo));
        Assert.Equal((59m, 50m, 18m), (result.Revenue.Current, result.Revenue.Previous, result.Revenue.ChangePercent));
        Assert.Equal((1m, 2m, -50m), (result.SalesCount.Current, result.SalesCount.Previous, result.SalesCount.ChangePercent));
        Assert.Equal((59m, 25m, 136m), (result.AverageSale.Current, result.AverageSale.Previous, result.AverageSale.ChangePercent));
    }

    [Theory]
    [InlineData(DashboardPeriod.Last7Days, 7)]
    [InlineData(DashboardPeriod.Last30Days, 30)]
    [InlineData(DashboardPeriod.ThisYear, 12)]
    public async Task WithoutSales_EverythingIsZero_AndThereIsNoPercent(DashboardPeriod period, int points)
    {
        // Act
        var result = await GetAsync(period);

        // Assert
        Assert.Equal((0m, 0m), (result.Revenue.Current, result.AverageSale.Current));
        Assert.Null(result.Revenue.ChangePercent);
        Assert.Equal(points, result.RevenueChart.Count);
        Assert.All(result.RevenueChart, x => Assert.Equal(0m, x.Revenue));
        Assert.Empty(result.TopProducts);
        Assert.Empty(result.RevenueByCategory);
    }

    [Fact]
    public async Task Chart_CountsDaysByTheClockInTheStore()
    {
        // Arrange: 23:30 UTC is already half past midnight in the store
        var productId = await AddProductAsync("Miš");
        await AddOrderAsync(Utc(2026, 12, 20, 23, 30), productId, 40m);
        await AddOrderAsync(Utc(2026, 11, 22, 23, 30), productId, 60m); // 23.11. in the store, the first of the 30 days
        await AddOrderAsync(Utc(2026, 11, 22, 22, 30), productId, 500m); // still 22.11.

        // Act
        var result = await GetAsync(DashboardPeriod.Last30Days);

        // Assert
        Assert.Equal(new DateOnly(2026, 11, 23), result.RevenueChart[0].Date);
        Assert.Equal(60m, result.RevenueChart[0].Revenue);
        Assert.Equal(40m, result.RevenueChart.Single(x => x.Date == new DateOnly(2026, 12, 21)).Revenue);
        Assert.Equal(100m, result.Revenue.Current);
    }

    [Fact]
    public async Task ThisYear_HasOnePointPerMonth_AndIsComparedWithLastYearUpToTheSameDay()
    {
        // Arrange
        var productId = await AddProductAsync("Miš");
        await AddOrderAsync(Utc(2026, 1, 1, 0), productId, 100m);
        await AddOrderAsync(Utc(2026, 7, 31, 21, 59), productId, 20m); // 23:59 in the store (summer time)
        await AddOrderAsync(Utc(2026, 7, 31, 22, 1), productId, 30m); // August in the store
        await AddOrderAsync(Utc(2025, 12, 22, 11), productId, 300m);
        await AddOrderAsync(Utc(2025, 12, 23), productId, 900m); // later than today a year ago

        // Act
        var result = await GetAsync(DashboardPeriod.ThisYear);

        // Assert
        Assert.Equal(Enumerable.Range(1, 12).Select(x => new DateOnly(2026, x, 1)), result.RevenueChart.Select(x => x.Date));
        Assert.Equal((100m, 20m, 30m), (result.RevenueChart[0].Revenue, result.RevenueChart[6].Revenue, result.RevenueChart[7].Revenue));
        Assert.Equal((150m, 300m, -50m), (result.Revenue.Current, result.Revenue.Previous, result.Revenue.ChangePercent));
        Assert.Equal((new DateOnly(2025, 1, 1), new DateOnly(2025, 12, 22)), (result.PreviousFrom, result.PreviousTo));
    }

    [Fact]
    public async Task TopProducts_AreTheFiveWithTheMostPieces_AndCategoriesAreMainOnes()
    {
        // Arrange
        var mouse = await AddProductAsync("Miš", "Miševi", "Periferija");
        var keyboard = await AddProductAsync("Tastatura", "Periferija");
        var others = new List<int>();
        for (var i = 1; i <= 4; i++)
            others.Add(await AddProductAsync($"Disk {i}", "Komponente"));

        await AddOrderAsync(Utc(2026, 12, 20), mouse, 60m, quantity: 2);
        await AddOrderAsync(Utc(2026, 12, 21), mouse, 90m, quantity: 3);
        await AddOrderAsync(Utc(2026, 12, 21), keyboard, 200m, quantity: 4);
        foreach (var disk in others)
            await AddOrderAsync(Utc(2026, 12, 21), disk, 300m + disk); // one piece each, the last one is the most expensive

        // Act
        var result = await GetAsync(DashboardPeriod.Last7Days);

        // Assert
        Assert.Equal(["Miš", "Tastatura", "Disk 4", "Disk 3", "Disk 2"], result.TopProducts.Select(x => x.ProductName));
        Assert.Equal((5m, 150m), (result.TopProducts[0].Quantity, result.TopProducts[0].Revenue));
        Assert.Equal(["Komponente", "Periferija"], result.RevenueByCategory.Select(x => x.CategoryName));
        Assert.Equal(350m, result.RevenueByCategory[1].Revenue);
        Assert.Equal(result.Revenue.Current, result.RevenueByCategory.Sum(x => x.Revenue));
    }

    [Fact]
    public async Task NewCustomers_DoNotIncludeTheStaff()
    {
        // Arrange
        async Task AddUserAsync(DateTime createdAtUtc, bool isEmployee = false, bool isAdmin = false)
        {
            _clock.SetUtcNow(createdAtUtc); // the database sets CreatedAtUtc from the clock
            await using var context = NewContext();
            context.Users.Add(new MarketUserEntity { Email = Guid.NewGuid().ToString(), IsEmployee = isEmployee, IsAdmin = isAdmin });
            await context.SaveChangesAsync();
        }

        await AddUserAsync(Utc(2026, 12, 10));
        await AddUserAsync(Utc(2026, 12, 18));
        await AddUserAsync(Utc(2026, 12, 19));
        await AddUserAsync(Utc(2026, 12, 19), isEmployee: true);
        await AddUserAsync(Utc(2026, 12, 19), isAdmin: true);

        // Act
        var result = await GetAsync(DashboardPeriod.Last7Days);

        // Assert
        Assert.Equal((2m, 1m, 100m), (result.NewCustomers.Current, result.NewCustomers.Previous, result.NewCustomers.ChangePercent));
    }
}
