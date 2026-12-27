using Market.Application.Abstractions;
using Market.Application.Common.Exceptions;
using Market.Application.Modules.B2B.B2BQuotes.Commands.Create;
using Market.Application.Modules.B2B.B2BQuotes.Commands.Offer;
using Market.Application.Modules.B2B.B2BQuotes.Commands.Reject;
using Market.Application.Modules.B2B.B2BQuotes.Queries.GetById;
using Market.Domain.Entities.B2B;
using Market.Domain.Entities.Catalog;
using Market.Domain.Entities.Identity;
using Microsoft.Extensions.Time.Testing;

namespace Market.Tests.B2BTests.UnitTests;

/// <summary>
/// Employee side of B2B: an offer covers every item once, the offered quantity is not more than requested
/// or than the stock, the discount can only go up, the total is recalculated, and a request is reviewed only once.
/// </summary>
public class B2BQuoteReviewUnitTests
{
    private readonly FakeTimeProvider _clock = new(new DateTimeOffset(2026, 12, 18, 12, 0, 0, TimeSpan.Zero));

    // One database per test; every context below is a new request to the same database.
    private readonly string _databaseName = Guid.NewGuid().ToString();

    private int _customerId;
    private int _employeeId;
    private int _categoryId;

    private DatabaseContext NewContext()
    {
        var options = new DbContextOptionsBuilder<DatabaseContext>()
            .UseInMemoryDatabase(_databaseName)
            .Options;

        return new DatabaseContext(options, _clock);
    }

    private async Task AddUsersAndCategoryAsync()
    {
        await using var context = NewContext();
        var customer = new MarketUserEntity { Firstname = "Nina", Lastname = "Kupac", Email = "nina@test.local", PasswordHash = "x" };
        var employee = new MarketUserEntity { Firstname = "Radnik", Lastname = "Prodaje", Email = "radnik@test.local", PasswordHash = "x", IsEmployee = true };
        var category = new ProductCategoryEntity { Name = "Periferija", IsEnabled = true };
        context.AddRange(customer, employee, category);
        await context.SaveChangesAsync();

        (_customerId, _employeeId, _categoryId) = (customer.Id, employee.Id, category.Id);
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

    /// <summary>Sends a request through the real handler, so prices and discounts are set as in the shop.</summary>
    private async Task<int> CreateQuoteAsync(int userId, params (int ProductId, int? VariantId, int Quantity)[] items)
    {
        await using var context = NewContext();
        return await new CreateB2BQuoteCommandHandler(context, new FakeUser(userId), _clock).Handle(new CreateB2BQuoteCommand
        {
            CompanyName = "Gimnazija",
            CompanyIdNumber = "4200000000001",
            ContactName = "Nina Kupac",
            ContactPhone = "061 111 222",
            Items = items.Select(x => new CreateB2BQuoteCommandItem { ProductId = x.ProductId, VariantId = x.VariantId, Quantity = x.Quantity }).ToList()
        }, CancellationToken.None);
    }

    /// <summary>IDs of the quote items, in the order they were sent.</summary>
    private async Task<List<int>> GetItemIdsAsync(int quoteId)
    {
        await using var context = NewContext();
        return await context.B2BQuoteItems.Where(x => x.B2BQuoteId == quoteId).OrderBy(x => x.Id).Select(x => x.Id).ToListAsync();
    }

    private static OfferB2BQuoteCommand NewOffer(int quoteId, params (int ItemId, int Quantity, decimal Percent)[] items)
    {
        return new OfferB2BQuoteCommand
        {
            Id = quoteId,
            ValidDays = 14,
            Note = " Dostava za 7 dana ",
            Items = items.Select(x => new OfferB2BQuoteCommandItem { ItemId = x.ItemId, OfferedQuantity = x.Quantity, DiscountPercent = x.Percent }).ToList()
        };
    }

    private async Task OfferAsync(OfferB2BQuoteCommand command, FakeUser? user = null)
    {
        await using var context = NewContext();
        await new OfferB2BQuoteCommandHandler(context, user ?? new FakeUser(_employeeId, isEmployee: true), _clock)
            .Handle(command, CancellationToken.None);
    }

    private async Task RejectAsync(int quoteId, FakeUser? user = null)
    {
        await using var context = NewContext();
        await new RejectB2BQuoteCommandHandler(context, user ?? new FakeUser(_employeeId, isEmployee: true), _clock)
            .Handle(new RejectB2BQuoteCommand { Id = quoteId, Reason = " Nemamo dobavljača " }, CancellationToken.None);
    }

    private async Task<GetB2BQuoteByIdQueryDto> GetAsync(int id, FakeUser? user = null)
    {
        await using var context = NewContext();
        return await new GetB2BQuoteByIdQueryHandler(context, user ?? new FakeUser(_employeeId, isEmployee: true))
            .Handle(new GetB2BQuoteByIdQuery { Id = id }, CancellationToken.None);
    }

    [Fact]
    public async Task Offer_SavesQuantitiesAndDiscounts_AndRecalculatesTotal()
    {
        // Arrange: 10 × 100 + 10 × 50 = 1,500 KM → 5 % on both items
        await AddUsersAndCategoryAsync();
        var firstId = await AddProductAsync(100m);
        var secondId = await AddProductAsync(50m);
        var quoteId = await CreateQuoteAsync(_customerId, (firstId, null, 10), (secondId, null, 10));
        var itemIds = await GetItemIdsAsync(quoteId);

        // Act: 8 pieces of the first at 5 %, all 10 of the second at 12 %
        await OfferAsync(NewOffer(quoteId, (itemIds[0], 8, 0.05m), (itemIds[1], 10, 0.12m)));

        // Assert: 800 − 40 + 500 − 60 = 1,200 KM
        var details = await GetAsync(quoteId);
        Assert.Equal(B2BQuoteStatus.Offered, details.Status);
        Assert.Equal(1200m, details.TotalAmount);
        Assert.Equal(details.TotalAmount, details.Items.Sum(x => x.Total));
        Assert.Equal([8, 10], details.Items.Select(x => x.OfferedQuantity!.Value));
        Assert.Equal([10, 10], details.Items.Select(x => x.RequestedQuantity));
        Assert.Equal([0.05m, 0.12m], details.Items.Select(x => x.DiscountPercent!.Value));
        Assert.Equal(_clock.GetUtcNow().UtcDateTime.AddDays(14), details.ValidUntilUtc);
        Assert.Equal([B2BQuoteStatus.Submitted, B2BQuoteStatus.Offered], details.StatusHistory.Select(x => x.Status));
        Assert.Equal("Dostava za 7 dana", details.StatusHistory[^1].Note);
        Assert.Equal("Radnik Prodaje", details.StatusHistory[^1].ChangedByName);
    }

    [Fact]
    public async Task Offer_ItemWithZero_IsNotOffered_AndDoesNotCountInTotal()
    {
        // Arrange
        await AddUsersAndCategoryAsync();
        var firstId = await AddProductAsync(100m);
        var secondId = await AddProductAsync(50m);
        var quoteId = await CreateQuoteAsync(_customerId, (firstId, null, 10), (secondId, null, 10));
        var itemIds = await GetItemIdsAsync(quoteId);

        // Act: the shop gives only the first product (below 500 KM is allowed for the offer)
        await OfferAsync(NewOffer(quoteId, (itemIds[0], 4, 0.05m), (itemIds[1], 0, 0.05m)));

        // Assert: 400 − 20 = 380 KM
        var details = await GetAsync(quoteId);
        Assert.Equal(380m, details.TotalAmount);
        Assert.Equal(0m, details.Items[1].Total);
    }

    [Theory]
    [InlineData(13, 0.05, "b2b.offer.moreThanRequested")] // 12 requested
    [InlineData(11, 0.05, "b2b.offer.notEnoughStock")]    // 10 in stock
    [InlineData(10, 0.04, "b2b.offer.discountLowered")]   // the request got 5 %
    public async Task Offer_BreaksAnItemRule_ThrowsBusinessRule_AndSavesNothing(int quantity, decimal percent, string expectedCode)
    {
        // Arrange: 12 × 100 = 1,200 KM → 5 %
        await AddUsersAndCategoryAsync();
        var productId = await AddProductAsync(100m);
        var quoteId = await CreateQuoteAsync(_customerId, (productId, null, 12));
        var itemIds = await GetItemIdsAsync(quoteId);

        // Act
        var ex = await Assert.ThrowsAsync<MarketBusinessRuleException>(() => OfferAsync(NewOffer(quoteId, (itemIds[0], quantity, percent))));

        // Assert
        Assert.Equal(expectedCode, ex.Code);
        var details = await GetAsync(quoteId);
        Assert.Equal(B2BQuoteStatus.Submitted, details.Status);
        Assert.Null(details.Items[0].OfferedQuantity);
    }

    [Fact]
    public async Task Offer_ProductWithOptions_ChecksTheStockOfTheOption()
    {
        // Arrange: the product has 10 pieces, the chosen option only 3
        await AddUsersAndCategoryAsync();
        var productId = await AddProductAsync(100m);
        int variantId;
        await using (var context = NewContext())
        {
            var variant = new ProductVariantEntity { ProductId = productId, Name = "Crna", Sku = "CRNA-1", Price = 100m, StockQuantity = 3 };
            context.ProductVariants.Add(variant);
            await context.SaveChangesAsync();
            variantId = variant.Id;
        }
        var quoteId = await CreateQuoteAsync(_customerId, (productId, variantId, 6));
        var itemIds = await GetItemIdsAsync(quoteId);

        // Act
        var ex = await Assert.ThrowsAsync<MarketBusinessRuleException>(() => OfferAsync(NewOffer(quoteId, (itemIds[0], 4, 0.05m))));
        await OfferAsync(NewOffer(quoteId, (itemIds[0], 3, 0.05m)));

        // Assert
        Assert.Equal("b2b.offer.notEnoughStock", ex.Code);
        Assert.Contains("(Crna) možete ponuditi najviše 3 komada", ex.Message);
        Assert.Equal(3, (await GetAsync(quoteId)).Items[0].OfferedQuantity);
    }

    [Fact]
    public async Task Details_ShowTheCurrentStock_OnlyToTheStaff()
    {
        // Arrange: a product with 10 pieces, and a product with 10 pieces of which the chosen option has 3
        await AddUsersAndCategoryAsync();
        var mouseId = await AddProductAsync(100m);
        var keyboardId = await AddProductAsync(100m);
        int variantId;
        await using (var context = NewContext())
        {
            var variant = new ProductVariantEntity { ProductId = keyboardId, Name = "Crna", Sku = "CRNA-1", Price = 100m, StockQuantity = 3 };
            context.ProductVariants.Add(variant);
            await context.SaveChangesAsync();
            variantId = variant.Id;
        }
        var quoteId = await CreateQuoteAsync(_customerId, (mouseId, null, 50), (keyboardId, variantId, 50));

        // Act
        var before = await GetAsync(quoteId);
        await using (var context = NewContext())
        {
            // Somebody else bought 6 pieces while the request was waiting.
            (await context.Products.FirstAsync(x => x.Id == mouseId)).StockQuantity = 4;
            await context.SaveChangesAsync();
        }
        var after = await GetAsync(quoteId);
        var forCustomer = await GetAsync(quoteId, new FakeUser(_customerId));

        // Assert
        Assert.Equal([10, 3], before.Items.Select(x => x.AvailableStock));
        Assert.Equal([4, 3], after.Items.Select(x => x.AvailableStock));
        Assert.All(forCustomer.Items, x => Assert.Null(x.AvailableStock));

        // The offer accepts exactly this quantity, one piece more is too much.
        var tooMuch = await Assert.ThrowsAsync<MarketBusinessRuleException>(
            () => OfferAsync(NewOffer(quoteId, (after.Items[0].Id, 5, 0.10m), (after.Items[1].Id, 3, 0.10m))));
        await OfferAsync(NewOffer(quoteId, (after.Items[0].Id, 4, 0.10m), (after.Items[1].Id, 3, 0.10m)));
        Assert.Equal("b2b.offer.notEnoughStock", tooMuch.Code);
    }

    [Fact]
    public async Task Offer_WithoutEveryItemOrWithItemOfAnotherRequest_ThrowsBusinessRule()
    {
        // Arrange
        await AddUsersAndCategoryAsync();
        var firstId = await AddProductAsync(100m);
        var secondId = await AddProductAsync(50m);
        var quoteId = await CreateQuoteAsync(_customerId, (firstId, null, 10), (secondId, null, 10));
        var otherQuoteId = await CreateQuoteAsync(_customerId, (firstId, null, 10));
        var itemIds = await GetItemIdsAsync(quoteId);
        var otherItemId = (await GetItemIdsAsync(otherQuoteId))[0];

        // Act
        var missing = await Assert.ThrowsAsync<MarketBusinessRuleException>(
            () => OfferAsync(NewOffer(quoteId, (itemIds[0], 5, 0.05m))));
        var foreign = await Assert.ThrowsAsync<MarketBusinessRuleException>(
            () => OfferAsync(NewOffer(quoteId, (itemIds[0], 5, 0.05m), (otherItemId, 5, 0.05m))));

        // Assert
        Assert.Equal("b2b.offer.itemsMismatch", missing.Code);
        Assert.Equal("b2b.offer.itemsMismatch", foreign.Code);
    }

    [Fact]
    public async Task OfferAndReject_OnlyOnceAndOnlyForSubmitted()
    {
        // Arrange
        await AddUsersAndCategoryAsync();
        var productId = await AddProductAsync(100m);
        var quoteId = await CreateQuoteAsync(_customerId, (productId, null, 10));
        var itemIds = await GetItemIdsAsync(quoteId);
        await OfferAsync(NewOffer(quoteId, (itemIds[0], 10, 0.05m)));

        // Act
        var offerAgain = await Assert.ThrowsAsync<MarketBusinessRuleException>(
            () => OfferAsync(NewOffer(quoteId, (itemIds[0], 10, 0.10m))));
        var reject = await Assert.ThrowsAsync<MarketBusinessRuleException>(() => RejectAsync(quoteId));

        // Assert
        Assert.Equal("b2b.review.notSubmitted", offerAgain.Code);
        Assert.Equal("b2b.review.notSubmitted", reject.Code);
        Assert.Equal(0.05m, (await GetAsync(quoteId)).Items[0].DiscountPercent);
    }

    [Fact]
    public async Task OfferAndReject_OwnRequestOrCustomer_IsNotAllowed()
    {
        // Arrange: the employee sent a request himself
        await AddUsersAndCategoryAsync();
        var productId = await AddProductAsync(100m);
        var ownQuoteId = await CreateQuoteAsync(_employeeId, (productId, null, 10));
        var quoteId = await CreateQuoteAsync(_customerId, (productId, null, 10));
        var itemId = (await GetItemIdsAsync(ownQuoteId))[0];

        // Act
        var ownOffer = await Assert.ThrowsAsync<MarketBusinessRuleException>(
            () => OfferAsync(NewOffer(ownQuoteId, (itemId, 10, 0.05m))));
        var ownReject = await Assert.ThrowsAsync<MarketBusinessRuleException>(() => RejectAsync(ownQuoteId));
        await Assert.ThrowsAsync<MarketForbiddenException>(() => RejectAsync(quoteId, new FakeUser(_customerId)));

        // Assert
        Assert.Equal("b2b.review.ownRequest", ownOffer.Code);
        Assert.Equal("b2b.review.ownRequest", ownReject.Code);
    }

    [Fact]
    public async Task Reject_SavesTheReasonInHistory()
    {
        // Arrange
        await AddUsersAndCategoryAsync();
        var productId = await AddProductAsync(100m);
        var quoteId = await CreateQuoteAsync(_customerId, (productId, null, 10));

        // Act
        await RejectAsync(quoteId);

        // Assert
        var details = await GetAsync(quoteId);
        Assert.Equal(B2BQuoteStatus.Rejected, details.Status);
        Assert.Null(details.ValidUntilUtc);
        Assert.Equal([B2BQuoteStatus.Submitted, B2BQuoteStatus.Rejected], details.StatusHistory.Select(x => x.Status));
        Assert.Equal("Nemamo dobavljača", details.StatusHistory[^1].Note);
    }

    [Theory]
    [InlineData(0, 0.05, 5, false)]
    [InlineData(31, 0.05, 5, false)]
    [InlineData(30, 0.30, 5, true)]
    [InlineData(14, 0.31, 5, false)]
    [InlineData(14, 0.125, 5, false)]   // 12.5 % cannot be saved, the column has 2 decimals
    [InlineData(14, -0.01, 5, false)]
    [InlineData(14, 0.05, 0, false)]    // nothing is offered
    [InlineData(14, 0.05, 1001, false)]
    public void OfferValidator_DaysDiscountAndQuantity(int validDays, decimal percent, int quantity, bool isValid)
    {
        // Arrange
        var command = NewOffer(1, (1, quantity, percent));
        command.ValidDays = validDays;

        // Act
        var result = new OfferB2BQuoteCommandValidator().Validate(command);

        // Assert
        Assert.Equal(isValid, result.IsValid);
    }

    [Fact]
    public void Validators_SameItemTwiceOrEmptyReason_AreInvalid()
    {
        // Act
        var twice = new OfferB2BQuoteCommandValidator().Validate(NewOffer(1, (1, 5, 0.05m), (1, 5, 0.05m)));
        var noReason = new RejectB2BQuoteCommandValidator().Validate(new RejectB2BQuoteCommand { Id = 1, Reason = " " });

        // Assert
        Assert.Equal("Ista stavka se ne može pojaviti više puta u ponudi.", Assert.Single(twice.Errors).ErrorMessage);
        Assert.Equal("Razlog odbijanja je obavezan.", Assert.Single(noReason.Errors).ErrorMessage);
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
