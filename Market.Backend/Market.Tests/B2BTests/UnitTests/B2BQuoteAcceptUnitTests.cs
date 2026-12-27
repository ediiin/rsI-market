using Market.Application.Abstractions;
using Market.Application.Common.Exceptions;
using Market.Application.Modules.B2B.B2BQuotes.Commands.Accept;
using Market.Application.Modules.B2B.B2BQuotes.Commands.Create;
using Market.Application.Modules.B2B.B2BQuotes.Commands.Decline;
using Market.Application.Modules.B2B.B2BQuotes.Commands.Offer;
using Market.Application.Modules.B2B.B2BQuotes.Queries.GetById;
using Market.Application.Modules.Sales.Orders.Commands.Update;
using Market.Domain.Entities.B2B;
using Market.Domain.Entities.Catalog;
using Market.Domain.Entities.Identity;
using Market.Domain.Entities.Sales;
using Market.Infrastructure.Common;
using Microsoft.Extensions.Time.Testing;

namespace Market.Tests.B2BTests.UnitTests;

/// <summary>
/// Last step of B2B: accepting a valid offer creates a Draft order with the agreed prices and free delivery,
/// only offered items go to the order, the stock is checked, and a B2B order cannot be edited.
/// </summary>
public class B2BQuoteAcceptUnitTests
{
    private readonly FakeTimeProvider _clock = new(new DateTimeOffset(2026, 12, 18, 12, 0, 0, TimeSpan.Zero));

    // One database per test; every context below is a new request to the same database.
    private readonly string _databaseName = Guid.NewGuid().ToString();

    private int _customerId;
    private int _otherCustomerId;
    private int _employeeId;
    private int _categoryId;
    private int _addressId;

    private DatabaseContext NewContext()
    {
        var options = new DbContextOptionsBuilder<DatabaseContext>()
            .UseInMemoryDatabase(_databaseName)
            .Options;

        var context = new DatabaseContext(options, _clock);
        context.Database.EnsureCreated(); // currencies and the EUR rate from StaticDataSeeder

        return context;
    }

    private async Task AddUsersAndCategoryAsync()
    {
        await using var context = NewContext();
        var customer = new MarketUserEntity { Firstname = "Nina", Lastname = "Kupac", Email = "nina@test.local", PasswordHash = "x" };
        var other = new MarketUserEntity { Firstname = "Iris", Lastname = "Kupac", Email = "iris@test.local", PasswordHash = "x" };
        var employee = new MarketUserEntity { Firstname = "Radnik", Lastname = "Prodaje", Email = "radnik@test.local", PasswordHash = "x", IsEmployee = true };
        var category = new ProductCategoryEntity { Name = "Periferija", IsEnabled = true };
        context.AddRange(customer, other, employee, category);
        await context.SaveChangesAsync();

        var address = new UserAddressEntity
        {
            MarketUserId = customer.Id, Label = "Škola", RecipientName = "Gimnazija", Phone = "061 111 222",
            Street = "Školska 1", City = "Mostar", PostalCode = "88000", Country = "BiH"
        };
        context.UserAddresses.Add(address);
        await context.SaveChangesAsync();

        (_customerId, _otherCustomerId, _employeeId, _categoryId, _addressId) = (customer.Id, other.Id, employee.Id, category.Id, address.Id);
    }

    /// <summary>New product with 10 pieces in stock.</summary>
    private async Task<int> AddProductAsync(decimal price)
    {
        await using var context = NewContext();
        var product = new ProductEntity
        {
            Name = $"Proizvod {Guid.NewGuid():N}", Sku = Guid.NewGuid().ToString("N"), Price = price, StockQuantity = 10,
            CategoryId = _categoryId, IsEnabled = true, Condition = ProductCondition.New
        };
        context.Products.Add(product);
        await context.SaveChangesAsync();

        return product.Id;
    }

    /// <summary>
    /// Request of 10 × 100 KM and 10 × 50 KM (5 %), then an offer of 8 pieces at 5 % and 10 pieces at 12 %,
    /// valid 14 days: 760 + 440 = 1,200 KM. Both go through the real handlers.
    /// </summary>
    private async Task<(int QuoteId, int FirstProductId)> CreateOfferedQuoteAsync(int secondOfferedQuantity = 10)
    {
        var firstId = await AddProductAsync(100m);
        var secondId = await AddProductAsync(50m);

        int quoteId;
        await using (var context = NewContext())
        {
            quoteId = await new CreateB2BQuoteCommandHandler(context, new FakeUser(_customerId), _clock).Handle(new CreateB2BQuoteCommand
            {
                CompanyName = "Gimnazija",
                CompanyIdNumber = "4200000000001",
                ContactName = "Nina Kupac",
                ContactPhone = "061 111 222",
                Items =
                [
                    new CreateB2BQuoteCommandItem { ProductId = firstId, Quantity = 10 },
                    new CreateB2BQuoteCommandItem { ProductId = secondId, Quantity = 10 }
                ]
            }, CancellationToken.None);
        }

        List<int> itemIds;
        await using (var context = NewContext())
        {
            itemIds = await context.B2BQuoteItems.Where(x => x.B2BQuoteId == quoteId).OrderBy(x => x.Id).Select(x => x.Id).ToListAsync();
        }

        await using (var context = NewContext())
        {
            await new OfferB2BQuoteCommandHandler(context, new FakeUser(_employeeId, isEmployee: true), _clock).Handle(new OfferB2BQuoteCommand
            {
                Id = quoteId,
                ValidDays = 14,
                Items =
                [
                    new OfferB2BQuoteCommandItem { ItemId = itemIds[0], OfferedQuantity = 8, DiscountPercent = 0.05m },
                    new OfferB2BQuoteCommandItem { ItemId = itemIds[1], OfferedQuantity = secondOfferedQuantity, DiscountPercent = 0.12m }
                ]
            }, CancellationToken.None);
        }

        return (quoteId, firstId);
    }

    private async Task<int> AcceptAsync(int quoteId, int? userId = null, bool courier = true)
    {
        await using var context = NewContext();
        return await new AcceptB2BQuoteCommandHandler(context, new FakeUser(userId ?? _customerId), _clock, new CurrencyConverter(context, _clock)).Handle(new AcceptB2BQuoteCommand
        {
            Id = quoteId,
            DeliveryMethod = courier ? DeliveryMethodType.Courier : DeliveryMethodType.StorePickup,
            AddressId = courier ? _addressId : null,
            PaymentMethod = PaymentMethodType.Card,
            CurrencyCode = "EUR",
            Note = " Dostava ujutro "
        }, CancellationToken.None);
    }

    private async Task DeclineAsync(int quoteId, int? userId = null)
    {
        await using var context = NewContext();
        await new DeclineB2BQuoteCommandHandler(context, new FakeUser(userId ?? _customerId), _clock)
            .Handle(new DeclineB2BQuoteCommand { Id = quoteId, Note = " Našli smo jeftinije " }, CancellationToken.None);
    }

    private async Task<GetB2BQuoteByIdQueryDto> GetQuoteAsync(int id)
    {
        await using var context = NewContext();
        return await new GetB2BQuoteByIdQueryHandler(context, new FakeUser(_customerId))
            .Handle(new GetB2BQuoteByIdQuery { Id = id }, CancellationToken.None);
    }

    [Fact]
    public async Task Accept_CreatesDraftOrder_WithAgreedPricesAndFreeCourier()
    {
        // Arrange: after the offer the catalog gets a bigger discount, the order must not use it
        await AddUsersAndCategoryAsync();
        var (quoteId, _) = await CreateOfferedQuoteAsync();
        await using (var context = NewContext())
        {
            context.Discounts.Add(new DiscountEntity { Name = "Akcija", Percent = 20, CategoryId = _categoryId, IsActive = true, StartsAtUtc = _clock.GetUtcNow().UtcDateTime.AddDays(-1) });
            await context.SaveChangesAsync();
        }

        // Act
        var orderId = await AcceptAsync(quoteId);

        // Assert
        await using var assertContext = NewContext();
        var order = await assertContext.Orders.Include(x => x.Items).Include(x => x.StatusHistory).Include(x => x.Payment).SingleAsync(x => x.Id == orderId);
        Assert.Equal(OrderStatusType.Draft, order.Status);
        Assert.Equal(quoteId, order.B2BQuoteId);
        Assert.Equal(_customerId, order.MarketUserId);
        Assert.Equal(DeliveryMethodType.Courier, order.DeliveryMethod);
        Assert.Equal(0m, order.DeliveryPrice);
        Assert.Equal("Školska 1", order.DeliveryStreet);
        Assert.Equal("Dostava ujutro", order.Note);
        Assert.Equal(1200m, order.TotalAmount);
        Assert.StartsWith("ORD-20261218-", order.ReferenceNumber);
        Assert.Equal(613.55m, order.Payment!.Amount); // 1200 / 1.95583
        Assert.Equal(1.95583m, order.Payment.ExchangeRate);
        Assert.Equal(PaymentStatusType.Pending, order.Payment.Status);
        Assert.Equal([8m, 10m], order.Items.OrderBy(x => x.Id).Select(x => x.Quantity));
        Assert.Equal([0.05m, 0.12m], order.Items.OrderBy(x => x.Id).Select(x => x.DiscountPercent!.Value));
        Assert.Equal([760m, 440m], order.Items.OrderBy(x => x.Id).Select(x => x.Total));
        Assert.Equal(OrderStatusType.Draft, Assert.Single(order.StatusHistory).Status);

        var quote = await GetQuoteAsync(quoteId);
        Assert.Equal(B2BQuoteStatus.Accepted, quote.Status);
        Assert.Equal(order.TotalAmount, quote.TotalAmount);
        Assert.Equal(orderId, quote.OrderId);
        Assert.Equal([B2BQuoteStatus.Submitted, B2BQuoteStatus.Offered, B2BQuoteStatus.Accepted], quote.StatusHistory.Select(x => x.Status));
    }

    [Fact]
    public async Task Accept_OnlyOfferedItemsGoToTheOrder_AndPickupHasNoAddress()
    {
        // Arrange: the second item is not offered (0)
        await AddUsersAndCategoryAsync();
        var (quoteId, firstProductId) = await CreateOfferedQuoteAsync(secondOfferedQuantity: 0);

        // Act
        var orderId = await AcceptAsync(quoteId, courier: false);

        // Assert: 800 − 40 = 760 KM
        await using var context = NewContext();
        var order = await context.Orders.Include(x => x.Items).SingleAsync(x => x.Id == orderId);
        Assert.Equal(firstProductId, Assert.Single(order.Items).ProductId);
        Assert.Equal(760m, order.TotalAmount);
        Assert.Equal(DeliveryMethodType.StorePickup, order.DeliveryMethod);
        Assert.Null(order.DeliveryStreet);
    }

    [Fact]
    public async Task Accept_ExpiredOffer_ThrowsBusinessRule_ButDeclineWorks()
    {
        // Arrange: the offer is valid 14 days
        await AddUsersAndCategoryAsync();
        var (quoteId, _) = await CreateOfferedQuoteAsync();
        _clock.Advance(TimeSpan.FromDays(15));

        // Act
        var ex = await Assert.ThrowsAsync<MarketBusinessRuleException>(() => AcceptAsync(quoteId));
        await DeclineAsync(quoteId);

        // Assert
        Assert.Equal("b2b.quote.expired", ex.Code);
        var quote = await GetQuoteAsync(quoteId);
        Assert.Equal(B2BQuoteStatus.Declined, quote.Status);
        Assert.Equal("Našli smo jeftinije", quote.StatusHistory[^1].Note);
        Assert.Null(quote.OrderId);
    }

    [Fact]
    public async Task Accept_NotEnoughStockAnymore_ThrowsBusinessRule_AndSavesNothing()
    {
        // Arrange: 8 pieces were offered, then the stock dropped to 5
        await AddUsersAndCategoryAsync();
        var (quoteId, firstProductId) = await CreateOfferedQuoteAsync();
        await using (var context = NewContext())
        {
            (await context.Products.SingleAsync(x => x.Id == firstProductId)).StockQuantity = 5;
            await context.SaveChangesAsync();
        }

        // Act
        var ex = await Assert.ThrowsAsync<MarketBusinessRuleException>(() => AcceptAsync(quoteId));

        // Assert
        Assert.Equal("b2b.accept.insufficientStock", ex.Code);
        Assert.Equal(B2BQuoteStatus.Offered, (await GetQuoteAsync(quoteId)).Status);
        await using var assertContext = NewContext();
        Assert.Empty(await assertContext.Orders.ToListAsync());
    }

    [Fact]
    public async Task Accept_NotEnoughStockOfTheOption_TheMessageSaysWhichOption()
    {
        // Arrange: 8 pieces of the option were offered, then its stock dropped to 5; the product still has 10
        await AddUsersAndCategoryAsync();
        var (quoteId, firstProductId) = await CreateOfferedQuoteAsync();
        await using (var context = NewContext())
        {
            var item = await context.B2BQuoteItems.SingleAsync(x => x.ProductId == firstProductId);
            item.ProductVariant = new ProductVariantEntity { ProductId = firstProductId, Name = "Crna", Sku = "CRNA-1", Price = 100m, StockQuantity = 5 };
            await context.SaveChangesAsync();
        }

        // Act
        var ex = await Assert.ThrowsAsync<MarketBusinessRuleException>(() => AcceptAsync(quoteId));

        // Assert
        Assert.Equal("b2b.accept.insufficientStock", ex.Code);
        Assert.Contains("(Crna) (dostupno: 5, ponuđeno: 8)", ex.Message);
    }

    [Fact]
    public async Task AcceptAndDecline_OnlyOwnOfferedRequest_AndOnlyOnce()
    {
        // Arrange
        await AddUsersAndCategoryAsync();
        var (quoteId, _) = await CreateOfferedQuoteAsync();

        // Act
        await Assert.ThrowsAsync<MarketNotFoundException>(() => AcceptAsync(quoteId, _otherCustomerId));
        await Assert.ThrowsAsync<MarketNotFoundException>(() => DeclineAsync(quoteId, _employeeId));
        await AcceptAsync(quoteId);
        var acceptAgain = await Assert.ThrowsAsync<MarketBusinessRuleException>(() => AcceptAsync(quoteId));
        var declineAfter = await Assert.ThrowsAsync<MarketBusinessRuleException>(() => DeclineAsync(quoteId));

        // Assert
        Assert.Equal("b2b.quote.accept.notAllowed", acceptAgain.Code);
        Assert.Equal("b2b.quote.decline.notAllowed", declineAfter.Code);
        await using var context = NewContext();
        Assert.Single(await context.Orders.ToListAsync());
    }

    [Fact]
    public async Task UpdateOrder_MadeFromB2BQuote_ThrowsBusinessRule()
    {
        // Arrange
        await AddUsersAndCategoryAsync();
        var (quoteId, firstProductId) = await CreateOfferedQuoteAsync();
        var orderId = await AcceptAsync(quoteId);

        // Act
        await using var context = NewContext();
        var ex = await Assert.ThrowsAsync<MarketBusinessRuleException>(() =>
            new UpdateOrderCommandHandler(context, new FakeUser(_customerId), _clock, new CurrencyConverter(context, _clock)).Handle(new UpdateOrderCommand
            {
                Id = orderId,
                Items = [new UpdateOrderCommandItem { ProductId = firstProductId, Quantity = 1 }]
            }, CancellationToken.None));

        // Assert
        Assert.Equal("order.update.b2b", ex.Code);
    }

    [Theory]
    [InlineData(DeliveryMethodType.Courier, null, false)]
    [InlineData(DeliveryMethodType.StorePickup, 5, false)]
    [InlineData(null, null, false)]
    [InlineData(DeliveryMethodType.Courier, 5, true)]
    [InlineData(DeliveryMethodType.StorePickup, null, true)]
    public void AcceptValidator_DeliveryRules(DeliveryMethodType? method, int? addressId, bool isValid)
    {
        // Act
        var result = new AcceptB2BQuoteCommandValidator().Validate(new AcceptB2BQuoteCommand
        {
            Id = 1, DeliveryMethod = method, AddressId = addressId, PaymentMethod = PaymentMethodType.Card, CurrencyCode = "EUR"
        });

        // Assert
        Assert.Equal(isValid, result.IsValid);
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
}
