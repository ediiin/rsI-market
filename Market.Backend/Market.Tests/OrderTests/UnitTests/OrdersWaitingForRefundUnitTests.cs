using Market.Application.Abstractions;
using Market.Application.Modules.Sales.Orders.Queries.List;
using Market.Domain.Entities.Identity;
using Market.Domain.Entities.Sales;
using Microsoft.Extensions.Time.Testing;

namespace Market.Tests.OrderTests.UnitTests;

/// <summary>
/// Filter of the order list: only cancelled orders whose money still has to go back to the card.
/// </summary>
public class OrdersWaitingForRefundUnitTests
{
    // One database per test; every context below is a new request to the same database.
    private readonly string _databaseName = Guid.NewGuid().ToString();

    private DatabaseContext NewContext()
    {
        var options = new DbContextOptionsBuilder<DatabaseContext>()
            .UseInMemoryDatabase(_databaseName)
            .Options;

        return new DatabaseContext(options, new FakeTimeProvider());
    }

    private static OrderEntity NewOrder(string reference, MarketUserEntity customer, OrderStatusType status, PaymentStatusType paymentStatus,
        PaymentMethodType method = PaymentMethodType.Card, string? paymentIntentId = "pi_test")
    {
        return new OrderEntity
        {
            ReferenceNumber = reference, MarketUserId = 0, MarketUser = customer, OrderedAtUtc = DateTime.UnixEpoch, Status = status, TotalAmount = 100m,
            Payment = new PaymentEntity
            {
                Method = method, Status = paymentStatus, CurrencyId = 1, Amount = 100m, ExchangeRate = 1m, StripePaymentIntentId = paymentIntentId
            }
        };
    }

    [Theory]
    [InlineData(true, null, null, "NINA-1,AZRA-1")]
    [InlineData(true, "azra", null, "AZRA-1")]
    [InlineData(true, null, OrderStatusType.Cancelled, "NINA-1,AZRA-1")]
    [InlineData(true, null, OrderStatusType.Paid, "")] // a paid order is not cancelled, so there is nothing to refund
    [InlineData(false, null, null, "NINA-1")] // a customer still sees only their own orders
    public async Task List_OnlyWaitingForRefund(bool isEmployee, string? search, OrderStatusType? status, string expected)
    {
        // Arrange
        int ninaId;
        await using (var context = NewContext())
        {
            var nina = new MarketUserEntity { Firstname = "Nina", Lastname = "Kupac", Email = "nina@test.local", PasswordHash = "x" };
            var azra = new MarketUserEntity { Firstname = "Azra", Lastname = "Kupac", Email = "azra@test.local", PasswordHash = "x" };
            context.Orders.AddRange(
                NewOrder("AZRA-1", azra, OrderStatusType.Cancelled, PaymentStatusType.Paid),
                NewOrder("AZRA-2", azra, OrderStatusType.Paid, PaymentStatusType.Paid),
                NewOrder("AZRA-3", azra, OrderStatusType.Cancelled, PaymentStatusType.Refunded), // already done
                NewOrder("NINA-2", nina, OrderStatusType.Cancelled, PaymentStatusType.Cancelled), // was never paid
                NewOrder("NINA-3", nina, OrderStatusType.Cancelled, PaymentStatusType.Paid, PaymentMethodType.CashOnDelivery), // nothing on a card
                NewOrder("NINA-4", nina, OrderStatusType.Cancelled, PaymentStatusType.Paid, paymentIntentId: null)); // was never at Stripe
            await context.SaveChangesAsync();
            context.Orders.AddRange(
                NewOrder("NINA-1", nina, OrderStatusType.Cancelled, PaymentStatusType.Paid),
                new OrderEntity { ReferenceNumber = "NINA-5", MarketUserId = nina.Id, OrderedAtUtc = DateTime.UnixEpoch, Status = OrderStatusType.Cancelled, TotalAmount = 1m }); // old, without a payment
            await context.SaveChangesAsync();
            ninaId = nina.Id;
        }

        // Act
        await using var readContext = NewContext();
        var result = await new ListOrdersQueryHandler(readContext, new FakeUser(ninaId, isEmployee))
            .Handle(new ListOrdersQuery { OnlyWaitingForRefund = true, Search = search, Status = status }, CancellationToken.None);

        // Assert
        Assert.Equal(expected, string.Join(",", result.Items.Select(x => x.ReferenceNumber)));
    }

    private sealed class FakeUser(int userId, bool isEmployee) : IAppCurrentUser
    {
        public int? UserId => userId;
        public string? Email => null;
        public bool IsAuthenticated => true;
        public bool IsAdmin => false;
        public bool IsManager => false;
        public bool IsEmployee => isEmployee;
    }
}
