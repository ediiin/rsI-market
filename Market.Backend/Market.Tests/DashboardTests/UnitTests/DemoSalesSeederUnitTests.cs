using Market.Application.Modules.Dashboard.Queries.GetSales;
using Market.Domain.Entities.Sales;
using Market.Infrastructure.Database.Seeders;

namespace Market.Tests.DashboardTests.UnitTests;

/// <summary>
/// Demo sales from the seeder: added once, with numbers that fit together and without new work for the shop.
/// </summary>
public class DemoSalesSeederUnitTests
{
    // One database per test; every context below is a new request to the same database.
    private readonly string _databaseName = Guid.NewGuid().ToString();

    private DatabaseContext NewContext()
    {
        var options = new DbContextOptionsBuilder<DatabaseContext>()
            .UseInMemoryDatabase(_databaseName)
            .Options;

        var context = new DatabaseContext(options, TimeProvider.System);
        context.Database.EnsureCreated(); // currencies and shop settings from StaticDataSeeder

        return context;
    }

    private async Task<List<OrderEntity>> SeedAsync()
    {
        await using (var context = NewContext())
        {
            await DynamicDataSeeder.SeedAsync(context);
        }

        await using var newContext = NewContext();
        return await newContext.Orders
            .Include(x => x.Items)
            .Include(x => x.Payment)
            .Include(x => x.StatusHistory)
            .Where(x => x.ReferenceNumber.StartsWith("DEMO-"))
            .ToListAsync();
    }

    [Fact]
    public async Task Seed_Twice_AddsTheOrdersOnce_AndNothingWaits()
    {
        // Act
        await SeedAsync();
        var orders = await SeedAsync();

        // Assert
        Assert.Equal(120, orders.Count);
        Assert.Equal(110, orders.Count(x => x.Status == OrderStatusType.Completed));
        Assert.Equal(10, orders.Count(x => x.Status == OrderStatusType.Cancelled));
        Assert.Equal(5, orders.Select(x => x.MarketUserId).Distinct().Count());

        // The stock of the products is not changed.
        await using var context = NewContext();
        var orderIds = orders.Select(x => (int?)x.Id).ToList();
        Assert.False(await context.StockMovements.AnyAsync(x => orderIds.Contains(x.OrderId)));
    }

    [Fact]
    public async Task Seed_AmountsAndTimesFitTogether()
    {
        // Act
        var orders = await SeedAsync();

        // Assert
        Assert.All(orders, order =>
        {
            var payment = order.Payment!;
            var history = order.StatusHistory.OrderBy(x => x.Id).ToList();

            Assert.NotEmpty(order.Items);
            Assert.Equal(order.Items.Count, order.Items.Select(x => x.ProductId).Distinct().Count());
            Assert.Equal(order.Items.Sum(x => x.Total) + order.DeliveryPrice, order.TotalAmount);
            Assert.Equal(Math.Round(order.TotalAmount / payment.ExchangeRate, 2, MidpointRounding.AwayFromZero), payment.Amount);

            // Cash is only in KM (rate 1).
            Assert.True(payment.Method == PaymentMethodType.Card || payment.ExchangeRate == 1m);

            // The history goes forward, ends with the status of the order and is never in the future.
            Assert.Equal(history.OrderBy(x => x.ChangedAtUtc).Select(x => x.Id), history.Select(x => x.Id));
            Assert.Equal(order.Status, history[^1].Status);
            Assert.True(history[^1].ChangedAtUtc <= DateTime.UtcNow);

            if (order.Status == OrderStatusType.Cancelled)
            {
                Assert.Null(order.PaidAtUtc);
                Assert.Equal(PaymentStatusType.Cancelled, payment.Status);
            }
            else
            {
                Assert.InRange(order.PaidAtUtc!.Value, order.OrderedAtUtc, history[^1].ChangedAtUtc);
                Assert.Equal(PaymentStatusType.Paid, payment.Status);
            }
        });
    }

    [Theory]
    [InlineData(DashboardPeriod.Last7Days, 4)]
    [InlineData(DashboardPeriod.Last30Days, 18)]
    public async Task Seed_FillsTheChartOfTheDashboard(DashboardPeriod period, int daysWithSales)
    {
        // Arrange
        await SeedAsync();

        // Act
        await using var context = NewContext();
        var result = await new GetSalesDashboardQueryHandler(context, TimeProvider.System)
            .Handle(new GetSalesDashboardQuery { Period = period }, CancellationToken.None);

        // Assert
        Assert.True(result.RevenueChart.Count(x => x.Revenue > 0) >= daysWithSales);
        Assert.NotNull(result.Revenue.ChangePercent);
        Assert.Equal(5, result.TopProducts.Count);
    }
}
