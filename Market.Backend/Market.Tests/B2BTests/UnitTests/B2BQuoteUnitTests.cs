using Market.Application.Abstractions;
using Market.Application.Common.Exceptions;
using Market.Application.Modules.B2B.B2BQuotes.Commands.Cancel;
using Market.Application.Modules.B2B.B2BQuotes.Commands.Create;
using Market.Application.Modules.B2B.B2BQuotes.Queries.GetById;
using Market.Application.Modules.B2B.B2BQuotes.Queries.List;
using Market.Application.Modules.B2B.B2BQuotes.Queries.Preview;
using Market.Domain.Entities.B2B;
using Market.Domain.Entities.Catalog;
using Market.Domain.Entities.Identity;
using Microsoft.Extensions.Time.Testing;

namespace Market.Tests.B2BTests.UnitTests;

/// <summary>
/// Customer side of B2B: the discount by the total of regular prices (5 % from 500 KM, 10 % from 2,000 KM),
/// the bigger of the B2B and the catalog discount, the minimum amount, only new products,
/// and a customer sees and cancels only their own requests.
/// </summary>
public class B2BQuoteUnitTests
{
    private readonly FakeTimeProvider _clock = new(new DateTimeOffset(2026, 12, 18, 12, 0, 0, TimeSpan.Zero));

    // One database per test; every context below is a new request to the same database.
    private readonly string _databaseName = Guid.NewGuid().ToString();

    private int _customerId;
    private int _otherCustomerId;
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
        var other = new MarketUserEntity { Firstname = "Iris", Lastname = "Kupac", Email = "iris@test.local", PasswordHash = "x" };
        var category = new ProductCategoryEntity { Name = "Periferija", IsEnabled = true };
        context.AddRange(customer, other, category);
        await context.SaveChangesAsync();

        (_customerId, _otherCustomerId, _categoryId) = (customer.Id, other.Id, category.Id);
    }

    /// <summary>New product with 10 pieces in stock.</summary>
    private async Task<int> AddProductAsync(decimal price, ProductCondition condition = ProductCondition.New)
    {
        await using var context = NewContext();
        var product = new ProductEntity
        {
            Name = $"Proizvod {Guid.NewGuid():N}", Sku = Guid.NewGuid().ToString("N"), Price = price, StockQuantity = 10,
            CategoryId = _categoryId, IsEnabled = true, Condition = condition
        };
        context.Products.Add(product);
        await context.SaveChangesAsync();

        return product.Id;
    }

    private static CreateB2BQuoteCommand NewCommand(params (int ProductId, int Quantity)[] items)
    {
        return new CreateB2BQuoteCommand
        {
            CompanyName = " Gimnazija ",
            CompanyIdNumber = "4200000000001",
            ContactName = "Nina Kupac",
            ContactPhone = "061 111 222",
            Items = items.Select(x => new CreateB2BQuoteCommandItem { ProductId = x.ProductId, Quantity = x.Quantity }).ToList()
        };
    }

    private async Task<int> CreateAsync(CreateB2BQuoteCommand command, int? userId = null)
    {
        await using var context = NewContext();
        return await new CreateB2BQuoteCommandHandler(context, new FakeUser(userId ?? _customerId), _clock)
            .Handle(command, CancellationToken.None);
    }

    private async Task<PreviewB2BQuoteQueryDto> PreviewAsync(params (int ProductId, int Quantity)[] items)
    {
        await using var context = NewContext();
        return await new PreviewB2BQuoteQueryHandler(context, _clock).Handle(new PreviewB2BQuoteQuery
        {
            Items = items.Select(x => new PreviewB2BQuoteQueryItem { ProductId = x.ProductId, Quantity = x.Quantity }).ToList()
        }, CancellationToken.None);
    }

    private async Task<GetB2BQuoteByIdQueryDto> GetAsync(int id, FakeUser user)
    {
        await using var context = NewContext();
        return await new GetB2BQuoteByIdQueryHandler(context, user).Handle(new GetB2BQuoteByIdQuery { Id = id }, CancellationToken.None);
    }

    private async Task CancelAsync(int id, int userId)
    {
        await using var context = NewContext();
        await new CancelB2BQuoteCommandHandler(context, new FakeUser(userId), _clock)
            .Handle(new CancelB2BQuoteCommand { Id = id, Note = " Predomislili smo se " }, CancellationToken.None);
    }

    [Theory]
    [InlineData(4, 0.05, 566.20)]   // 4 × 149 = 596 KM → 5 %
    [InlineData(13, 0.05, 1840.15)] // 1,937 KM, just below the second step
    [InlineData(14, 0.10, 1877.40)] // 2,086 KM → 10 %
    public async Task Create_DiscountDependsOnTotalOfRegularPrices(int quantity, decimal expectedPercent, decimal expectedTotal)
    {
        // Arrange
        await AddUsersAndCategoryAsync();
        var productId = await AddProductAsync(149m);

        // Act
        var id = await CreateAsync(NewCommand((productId, quantity)));

        // Assert
        await using var context = NewContext();
        var quote = await context.B2BQuotes.Include(x => x.Items).Include(x => x.StatusHistory).SingleAsync(x => x.Id == id);
        var item = Assert.Single(quote.Items);
        Assert.Equal(expectedPercent, item.DiscountPercent);
        Assert.Equal(149m, item.UnitPrice);
        Assert.Equal(quantity, item.RequestedQuantity);
        Assert.Null(item.OfferedQuantity);
        Assert.Equal(expectedTotal, quote.TotalAmount);
        Assert.Equal(B2BQuoteStatus.Submitted, quote.Status);
        Assert.Equal("Gimnazija", quote.CompanyName);
        Assert.StartsWith("B2B-20261218-", quote.ReferenceNumber);
        Assert.Equal(B2BQuoteStatus.Submitted, Assert.Single(quote.StatusHistory).Status);
    }

    [Fact]
    public async Task Create_BiggerCatalogDiscountWins_OnlyOnItsOwnProduct()
    {
        // Arrange: 15 % on the first product, the request gets 10 % (3,000 KM)
        await AddUsersAndCategoryAsync();
        var withDiscount = await AddProductAsync(100m);
        var withoutDiscount = await AddProductAsync(100m);
        await using (var context = NewContext())
        {
            context.Discounts.Add(new DiscountEntity
            {
                Name = "Akcija", Percent = 15, ProductId = withDiscount, StartsAtUtc = _clock.GetUtcNow().UtcDateTime.AddDays(-1)
            });
            await context.SaveChangesAsync();
        }

        // Act
        var id = await CreateAsync(NewCommand((withDiscount, 10), (withoutDiscount, 20)));

        // Assert: 1,000 − 15 % + 2,000 − 10 %
        await using var check = NewContext();
        var quote = await check.B2BQuotes.Include(x => x.Items).SingleAsync(x => x.Id == id);
        Assert.Equal([0.15m, 0.10m], quote.Items.OrderBy(x => x.Id).Select(x => x.DiscountPercent!.Value));
        Assert.Equal(2650m, quote.TotalAmount);
    }

    [Fact]
    public async Task Create_QuantityAboveStock_IsAllowed()
    {
        // Arrange: only 10 pieces in stock
        await AddUsersAndCategoryAsync();
        var productId = await AddProductAsync(10m);

        // Act
        var id = await CreateAsync(NewCommand((productId, 1000)));

        // Assert
        await using var context = NewContext();
        Assert.Equal(1000, (await context.B2BQuoteItems.SingleAsync(x => x.B2BQuoteId == id)).RequestedQuantity);
    }

    [Fact]
    public async Task Create_BelowMinimum_ThrowsBusinessRule_AndSavesNothing()
    {
        // Arrange: 3 × 149 = 447 KM
        await AddUsersAndCategoryAsync();
        var productId = await AddProductAsync(149m);

        // Act
        var ex = await Assert.ThrowsAsync<MarketBusinessRuleException>(() => CreateAsync(NewCommand((productId, 3))));

        // Assert
        Assert.Equal("b2b.quote.minimumAmount", ex.Code);
        await using var context = NewContext();
        Assert.False(await context.B2BQuotes.AnyAsync());
        Assert.False(await context.B2BQuoteStatusHistories.AnyAsync());
    }

    [Fact]
    public async Task Create_UsedProduct_ThrowsBusinessRule()
    {
        // Arrange
        await AddUsersAndCategoryAsync();
        var newProduct = await AddProductAsync(1000m);
        var usedProduct = await AddProductAsync(1000m, ProductCondition.Used);

        // Act
        var ex = await Assert.ThrowsAsync<MarketBusinessRuleException>(() => CreateAsync(NewCommand((newProduct, 1), (usedProduct, 1))));

        // Assert
        Assert.Equal("b2b.product.used", ex.Code);
    }

    [Fact]
    public async Task Create_ProductWithOptions_NeedsAnOption_AndTakesItsPrice()
    {
        // Arrange
        await AddUsersAndCategoryAsync();
        var productId = await AddProductAsync(100m);
        int variantId;
        await using (var context = NewContext())
        {
            var variant = new ProductVariantEntity { ProductId = productId, Name = "512 GB", Sku = "V-512", Price = 120m };
            context.ProductVariants.Add(variant);
            await context.SaveChangesAsync();
            variantId = variant.Id;
        }
        var command = NewCommand((productId, 10));

        // Act
        var ex = await Assert.ThrowsAsync<MarketBusinessRuleException>(() => CreateAsync(command));
        command.Items[0].VariantId = variantId;
        var id = await CreateAsync(command);

        // Assert
        Assert.Equal("b2b.variant.required", ex.Code);
        await using var check = NewContext();
        var item = await check.B2BQuoteItems.SingleAsync(x => x.B2BQuoteId == id);
        Assert.Equal((variantId, 120m), (item.ProductVariantId!.Value, item.UnitPrice));
    }

    [Fact]
    public async Task Preview_BelowMinimum_ShowsWhatIsMissing_AndSavesNothing()
    {
        // Arrange: 3 × 149 = 447 KM
        await AddUsersAndCategoryAsync();
        var productId = await AddProductAsync(149m);

        // Act
        var preview = await PreviewAsync((productId, 3));

        // Assert
        Assert.False(preview.IsMinimumReached);
        Assert.Null(preview.B2BDiscountPercent);
        Assert.Equal(447m, preview.TotalAmount);
        Assert.Equal(0.05m, preview.NextDiscountPercent);
        Assert.Equal(53m, preview.AmountToNextDiscount);
        await using var context = NewContext();
        Assert.False(await context.B2BQuotes.AnyAsync());
    }

    [Fact]
    public async Task Preview_GivesTheSameTotalAsTheSavedRequest()
    {
        // Arrange
        await AddUsersAndCategoryAsync();
        var first = await AddProductAsync(149m);
        var second = await AddProductAsync(749m);

        // Act
        var preview = await PreviewAsync((first, 20), (second, 5));
        var id = await CreateAsync(NewCommand((first, 20), (second, 5)));

        // Assert: 6,725 KM − 10 %; the biggest step is reached
        await using var context = NewContext();
        Assert.Equal(6052.50m, preview.TotalAmount);
        Assert.Equal((await context.B2BQuotes.SingleAsync(x => x.Id == id)).TotalAmount, preview.TotalAmount);
        Assert.True(preview.IsMinimumReached);
        Assert.Null(preview.NextDiscountPercent);
        Assert.Null(preview.AmountToNextDiscount);
    }

    [Fact]
    public async Task GetAndList_CustomerSeesOnlyOwnRequests_AndItemsAddUpToTotal()
    {
        // Arrange
        await AddUsersAndCategoryAsync();
        var productId = await AddProductAsync(33.33m);
        var own = await CreateAsync(NewCommand((productId, 17)));
        await CreateAsync(NewCommand((productId, 20)), _otherCustomerId);

        // Act
        var details = await GetAsync(own, new FakeUser(_customerId));
        await using var context = NewContext();
        var list = await new ListB2BQuotesQueryHandler(context, new FakeUser(_customerId))
            .Handle(new ListB2BQuotesQuery(), CancellationToken.None);
        var employeeList = await new ListB2BQuotesQueryHandler(context, new FakeUser(_customerId, isEmployee: true))
            .Handle(new ListB2BQuotesQuery(), CancellationToken.None);

        // Assert
        Assert.Equal(own, Assert.Single(list.Items).Id);
        Assert.Equal(2, employeeList.Items.Count);
        Assert.Equal(details.TotalAmount, details.Items.Sum(x => x.Total));
        Assert.Null(Assert.Single(details.StatusHistory).ChangedByName);
        await Assert.ThrowsAsync<MarketNotFoundException>(() => GetAsync(own, new FakeUser(_otherCustomerId)));
    }

    [Fact]
    public async Task Cancel_OnlyOwnSubmittedRequest()
    {
        // Arrange
        await AddUsersAndCategoryAsync();
        var productId = await AddProductAsync(100m);
        var id = await CreateAsync(NewCommand((productId, 10)));

        // Act
        await Assert.ThrowsAsync<MarketNotFoundException>(() => CancelAsync(id, _otherCustomerId));
        await CancelAsync(id, _customerId);
        var again = await Assert.ThrowsAsync<MarketBusinessRuleException>(() => CancelAsync(id, _customerId));

        // Assert
        Assert.Equal("b2b.quote.cancel.notAllowed", again.Code);
        var details = await GetAsync(id, new FakeUser(_customerId));
        Assert.Equal(B2BQuoteStatus.Cancelled, details.Status);
        Assert.Equal([B2BQuoteStatus.Submitted, B2BQuoteStatus.Cancelled], details.StatusHistory.Select(x => x.Status));
        Assert.Equal("Predomislili smo se", details.StatusHistory[^1].Note);
    }

    [Fact]
    public async Task Cancel_RequestWithAnOffer_ThrowsBusinessRule()
    {
        // Arrange
        await AddUsersAndCategoryAsync();
        var productId = await AddProductAsync(100m);
        var id = await CreateAsync(NewCommand((productId, 10)));
        await using (var context = NewContext())
        {
            (await context.B2BQuotes.SingleAsync()).Status = B2BQuoteStatus.Offered;
            await context.SaveChangesAsync();
        }

        // Act + Assert
        var ex = await Assert.ThrowsAsync<MarketBusinessRuleException>(() => CancelAsync(id, _customerId));
        Assert.Equal("b2b.quote.cancel.notAllowed", ex.Code);
    }

    [Theory]
    [InlineData("420000000000", 10, false)]  // 12 digits
    [InlineData("42000000000AB", 10, false)] // letters
    [InlineData("4200000000001", 0, false)]
    [InlineData("4200000000001", 1001, false)]
    [InlineData("4200000000001", 1000, true)]
    public void CreateValidator_IdNumberAndQuantity(string idNumber, int quantity, bool isValid)
    {
        // Arrange
        var command = NewCommand((1, quantity));
        command.CompanyIdNumber = idNumber;

        // Act
        var result = new CreateB2BQuoteCommandValidator().Validate(command);

        // Assert
        Assert.Equal(isValid, result.IsValid);
    }

    [Fact]
    public void CreateValidator_SameProductTwiceOrTooManyItems_IsInvalid()
    {
        // Act
        var twice = new CreateB2BQuoteCommandValidator().Validate(NewCommand((1, 5), (1, 5)));
        var tooMany = new CreateB2BQuoteCommandValidator().Validate(
            NewCommand(Enumerable.Range(1, B2BQuoteEntity.Constraints.MaxItems + 1).Select(i => (i, 1)).ToArray()));

        // Assert
        Assert.Equal("Isti proizvod s istom opcijom se ne može pojaviti više puta u zahtjevu.", Assert.Single(twice.Errors).ErrorMessage);
        Assert.Equal($"Zahtjev može imati najviše {B2BQuoteEntity.Constraints.MaxItems} stavki.", Assert.Single(tooMany.Errors).ErrorMessage);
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
