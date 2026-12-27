using Market.Application.Modules.Catalog.CatalogHome.Queries.GetCatalogHome;
using Market.Domain.Entities.B2B;
using Market.Domain.Entities.Catalog;
using Market.Domain.Entities.Identity;
using Market.Domain.Entities.Sales;
using Microsoft.Extensions.Time.Testing;

namespace Market.Tests.CatalogTests.UnitTests;

/// <summary>
/// Best sellers on the home page: which sales and which products count, and in what order.
/// </summary>
public class BestSellersUnitTests
{
    private static readonly DateTime Now = new(2026, 12, 27, 12, 0, 0, DateTimeKind.Utc);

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

    private async Task<int> AddProductAsync(string name, bool isEnabled = true, bool isCategoryEnabled = true,
        ProductCondition condition = ProductCondition.New)
    {
        await using var context = NewContext();
        var product = new ProductEntity
        {
            Name = name, Sku = name, Price = 100m, IsEnabled = isEnabled, Condition = condition,
            Category = new ProductCategoryEntity { Name = name, IsEnabled = isCategoryEnabled }
        };
        context.Products.Add(product);
        await context.SaveChangesAsync();
        return product.Id;
    }

    /// <summary>An order with one item; <paramref name="paidDaysAgo"/> is null for an order that is not paid.</summary>
    private async Task AddOrderAsync(int productId, decimal quantity, int? paidDaysAgo = 1,
        OrderStatusType status = OrderStatusType.Completed, bool isB2B = false, int? variantId = null)
    {
        await using var context = NewContext();
        var reference = Guid.NewGuid().ToString("N")[..20];
        var customer = new MarketUserEntity { Firstname = "Nina", Lastname = "Kupac", Email = $"{reference}@test.local", PasswordHash = "x" };
        var order = new OrderEntity
        {
            ReferenceNumber = reference, MarketUserId = 0, MarketUser = customer, OrderedAtUtc = Now.AddDays(-200), Status = status,
            PaidAtUtc = paidDaysAgo is null ? null : Now.AddDays(-paidDaysAgo.Value), TotalAmount = quantity * 100m
        };

        if (isB2B)
        {
            order.B2BQuote = new B2BQuoteEntity
            {
                ReferenceNumber = reference, MarketUser = customer, CompanyName = "Firma", CompanyIdNumber = "4200000000001",
                ContactName = "Nina", ContactPhone = "061", Status = B2BQuoteStatus.Accepted
            };
        }

        context.OrderItems.Add(new OrderItemEntity
        {
            Order = order, ProductId = productId, ProductVariantId = variantId, Quantity = quantity, UnitPrice = 100m,
            Subtotal = quantity * 100m, DiscountAmount = null, DiscountPercent = null, Total = quantity * 100m
        });
        await context.SaveChangesAsync();
    }

    private async Task<List<GetCatalogHomeQueryDtoProduct>> GetBestSellersAsync()
    {
        await using var context = NewContext();
        var home = await new GetCatalogHomeQueryHandler(context, _clock).Handle(new GetCatalogHomeQuery(), CancellationToken.None);
        return home.BestSellers;
    }

    [Fact]
    public async Task BestSellers_AreSortedBySoldPieces()
    {
        // Arrange
        var mouse = await AddProductAsync("Miš");
        var keyboard = await AddProductAsync("Tastatura");
        var phone = await AddProductAsync("Telefon");
        var monitor = await AddProductAsync("Monitor");
        await AddProductAsync("Laptop"); // never sold

        await AddOrderAsync(mouse, 3);
        await AddOrderAsync(keyboard, 2);
        await AddOrderAsync(keyboard, 2, status: OrderStatusType.Paid);
        await AddOrderAsync(phone, 3, variantId: 1); // two options of one phone are counted together
        await AddOrderAsync(phone, 3, variantId: 2);
        await AddOrderAsync(monitor, 3); // the same as Miš: the newer product comes first

        // Act
        var result = await GetBestSellersAsync();

        // Assert
        Assert.Equal(["Telefon", "Tastatura", "Monitor", "Miš"], result.Select(x => x.Name));
    }

    [Fact]
    public async Task BestSellers_CountOnlyPaidOrdersOfTheLast90Days_WithoutB2B()
    {
        // Arrange
        var mouse = await AddProductAsync("Miš");
        var keyboard = await AddProductAsync("Tastatura");
        var headset = await AddProductAsync("Slušalice");
        await AddOrderAsync(mouse, 1, paidDaysAgo: 90);
        await AddOrderAsync(keyboard, 2);

        // None of these make Miš more popular than Tastatura.
        await AddOrderAsync(mouse, 5, paidDaysAgo: 91);
        await AddOrderAsync(mouse, 5, paidDaysAgo: null, status: OrderStatusType.Confirmed);
        await AddOrderAsync(mouse, 5, status: OrderStatusType.Cancelled);

        // Bought only by a company.
        await AddOrderAsync(headset, 50, isB2B: true);

        // Act
        var result = await GetBestSellersAsync();

        // Assert
        Assert.Equal(["Tastatura", "Miš"], result.Select(x => x.Name));
    }

    [Fact]
    public async Task BestSellers_OnlyNewProductsThatCanBeOrdered()
    {
        // Arrange
        await AddOrderAsync(await AddProductAsync("Miš"), 1);
        await AddOrderAsync(await AddProductAsync("Isključen", isEnabled: false), 9);
        await AddOrderAsync(await AddProductAsync("Isključena kategorija", isCategoryEnabled: false), 9);
        await AddOrderAsync(await AddProductAsync("Polovan", condition: ProductCondition.Used), 9);

        // Act
        var result = await GetBestSellersAsync();

        // Assert
        Assert.Equal("Miš", Assert.Single(result).Name);
    }

    [Fact]
    public async Task BestSellers_AtMostEight_WithTheCurrentDiscount()
    {
        // Arrange
        for (int i = 1; i <= 10; i++)
            await AddOrderAsync(await AddProductAsync($"P{i}"), i);

        await using (var context = NewContext())
        {
            context.Discounts.Add(new DiscountEntity { Name = "Akcija", Percent = 15, StartsAtUtc = Now.AddDays(-1), IsActive = true });
            await context.SaveChangesAsync();
        }

        // Act
        var result = await GetBestSellersAsync();

        // Assert
        Assert.Equal(["P10", "P9", "P8", "P7", "P6", "P5", "P4", "P3"], result.Select(x => x.Name));
        Assert.All(result, x => Assert.Equal((0.15m, 85m), (x.DiscountPercent, x.FinalPrice)));
    }

    [Fact]
    public async Task BestSellers_WithoutSales_AreEmpty()
    {
        // Arrange
        await AddProductAsync("Miš");

        // Act
        var result = await GetBestSellersAsync();

        // Assert
        Assert.Empty(result);
    }
}
