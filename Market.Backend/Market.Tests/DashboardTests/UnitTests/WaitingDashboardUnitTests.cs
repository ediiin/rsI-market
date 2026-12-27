using Market.Application.Modules.Dashboard.Queries.GetWaiting;
using Market.Domain.Entities.B2B;
using Market.Domain.Entities.Buyback;
using Market.Domain.Entities.Catalog;
using Market.Domain.Entities.Identity;
using Market.Domain.Entities.Sales;
using Microsoft.Extensions.Time.Testing;

namespace Market.Tests.DashboardTests.UnitTests;

/// <summary>
/// Numbers of what waits for the shop: only the things somebody still has to do.
/// </summary>
public class WaitingDashboardUnitTests
{
    // One database per test; every context below is a new request to the same database.
    private readonly string _databaseName = Guid.NewGuid().ToString();

    private DatabaseContext NewContext()
    {
        var options = new DbContextOptionsBuilder<DatabaseContext>()
            .UseInMemoryDatabase(_databaseName)
            .Options;

        var context = new DatabaseContext(options, new FakeTimeProvider());
        context.Database.EnsureCreated(); // currencies and shop settings (low stock is 10 or less) from StaticDataSeeder

        return context;
    }

    private static OrderEntity NewOrder(OrderStatusType status, PaymentStatusType paymentStatus,
        PaymentMethodType method = PaymentMethodType.Card, string? paymentIntentId = "pi_test")
    {
        return new OrderEntity
        {
            ReferenceNumber = Guid.NewGuid().ToString("N")[..20], MarketUserId = 1, OrderedAtUtc = DateTime.UnixEpoch, Status = status, TotalAmount = 100m,
            Payment = new PaymentEntity
            {
                Method = method, Status = paymentStatus, CurrencyId = 1, Amount = 100m, ExchangeRate = 1m, StripePaymentIntentId = paymentIntentId
            }
        };
    }

    private async Task<GetWaitingDashboardQueryDto> GetAsync()
    {
        await using var context = NewContext();
        return await new GetWaitingDashboardQueryHandler(context).Handle(new GetWaitingDashboardQuery(), CancellationToken.None);
    }

    [Fact]
    public async Task Orders_AreCountedByStatus_AndOnlyRefundsThatCanBeMade()
    {
        // Arrange
        await using (var context = NewContext())
        {
            context.Orders.AddRange(
                NewOrder(OrderStatusType.Draft, PaymentStatusType.Pending),
                NewOrder(OrderStatusType.Draft, PaymentStatusType.Pending),
                NewOrder(OrderStatusType.Draft, PaymentStatusType.Pending),
                NewOrder(OrderStatusType.Confirmed, PaymentStatusType.Pending),
                NewOrder(OrderStatusType.Confirmed, PaymentStatusType.Pending),
                NewOrder(OrderStatusType.Paid, PaymentStatusType.Paid),
                NewOrder(OrderStatusType.Shipped, PaymentStatusType.Paid),
                NewOrder(OrderStatusType.Completed, PaymentStatusType.Paid),
                NewOrder(OrderStatusType.Cancelled, PaymentStatusType.Paid), // the only refund to make
                NewOrder(OrderStatusType.Cancelled, PaymentStatusType.Refunded), // already done
                NewOrder(OrderStatusType.Cancelled, PaymentStatusType.Cancelled), // was never paid
                NewOrder(OrderStatusType.Cancelled, PaymentStatusType.Paid, PaymentMethodType.CashOnDelivery), // nothing on a card
                NewOrder(OrderStatusType.Cancelled, PaymentStatusType.Paid, paymentIntentId: null)); // demo data, was never at Stripe
            await context.SaveChangesAsync();
        }

        // Act
        var result = await GetAsync();

        // Assert
        Assert.Equal((3, 2, 1, 1), (result.NewOrders, result.ConfirmedOrders, result.PaidOrders, result.RefundsToMake));
    }

    [Fact]
    public async Task Requests_WaitOnlyUntilTheFirstAnswer()
    {
        // Arrange
        await using (var context = NewContext())
        {
            var customer = new MarketUserEntity { Firstname = "Nina", Lastname = "Kupac", Email = "nina@test.local", PasswordHash = "x" };
            var category = new ProductCategoryEntity { Name = "Konzole", IsEnabled = true };

            foreach (var status in Enum.GetValues<B2BQuoteStatus>())
            {
                context.B2BQuotes.Add(new B2BQuoteEntity
                {
                    ReferenceNumber = $"B2B-{status}", MarketUser = customer, CompanyName = "Firma", CompanyIdNumber = "4200000000001",
                    ContactName = "Nina", ContactPhone = "061", Status = status
                });
            }

            foreach (var status in Enum.GetValues<BuybackStatus>())
            {
                context.BuybackRequests.Add(new BuybackRequestEntity
                {
                    ReferenceNumber = $"OTK-{status}", MarketUser = customer, ProductCategory = category, DeviceName = "PS5",
                    Description = "Ispravno", CustomerConditionGrade = 4, Status = status
                });
            }

            await context.SaveChangesAsync();
        }

        // Act
        var result = await GetAsync();

        // Assert: one request of each status, and only Submitted waits
        Assert.Equal((1, 1), (result.B2BRequests, result.BuybackRequests));
    }

    [Fact]
    public async Task LowStock_CountsOnlyNewProducts()
    {
        // Arrange
        await using (var context = NewContext())
        {
            var category = new ProductCategoryEntity { Name = "Periferija", IsEnabled = true };
            context.Products.AddRange(
                new ProductEntity { Name = "A", Sku = "A", Category = category, StockQuantity = 10 },
                new ProductEntity { Name = "B", Sku = "B", Category = category, StockQuantity = 11 },
                new ProductEntity { Name = "C", Sku = "C", Category = category, StockQuantity = 1, Condition = ProductCondition.Used });
            await context.SaveChangesAsync();
        }

        // Act
        var result = await GetAsync();

        // Assert
        Assert.Equal(1, result.LowStockProducts);
    }
}
