using Market.Application.Common;
using Market.Application.Modules.Dashboard.Queries.GetSales;
using Market.Application.Modules.Dashboard.Queries.ListSalesByCustomer;
using Market.Application.Modules.Dashboard.Queries.ListSalesByProduct;
using Market.Domain.Entities.Catalog;
using Market.Domain.Entities.Identity;
using Market.Domain.Entities.Sales;
using Microsoft.Extensions.Time.Testing;

namespace Market.Tests.DashboardTests.UnitTests;

/// <summary>
/// Reports of sales by product and by customer: what is counted, search, category, sorting and pages.
/// </summary>
public class SalesReportsUnitTests
{
    /// <summary>December 27th 2026, 13:00 in the store. The last 7 days start on December 21st.</summary>
    private static readonly DateTime Now = Utc(12, 27);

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

    /// <summary>
    /// Three products (Miš 1, Tastatura 2, Laptop 3) and three customers (Azra 1, Nina 2, Edin 3).
    /// Sales in the last 7 days: Azra bought 2 x Miš (40) and Laptop (1000), Nina bought 5 x Miš (100) and Tastatura (100).
    /// Edin bought Tastatura (100) on December 1st.
    /// </summary>
    private async Task AddSalesAsync()
    {
        await using var context = NewContext();

        var gear = new ProductCategoryEntity { Name = "Periferija", IsEnabled = true };
        var mice = new ProductCategoryEntity { Name = "Miševi", IsEnabled = true, ParentCategory = gear };
        var computers = new ProductCategoryEntity { Name = "Računari", IsEnabled = true };
        context.ProductCategories.AddRange(gear, mice, computers);
        await context.SaveChangesAsync(); // Ids 1, 2, 3

        context.Products.AddRange(
            new ProductEntity { Id = 1, Name = "Miš", Sku = "LOG-1", Category = mice },
            new ProductEntity { Id = 2, Name = "Tastatura", Sku = "LOG-2", Category = gear },
            new ProductEntity { Id = 3, Name = "Laptop", Sku = "LEN-1", Category = computers });
        context.Users.AddRange(
            new MarketUserEntity { Id = 1, Firstname = "Azra", Lastname = "Kovač", Email = "azra@test.local", PasswordHash = "x" },
            new MarketUserEntity { Id = 2, Firstname = "Nina", Lastname = "Babić", Email = "nina@test.local", PasswordHash = "x" },
            new MarketUserEntity { Id = 3, Firstname = "Edin", Lastname = "Hodžić", Email = "edin@test.local", PasswordHash = "x" });
        await context.SaveChangesAsync();

        await AddOrderAsync(1, Utc(12, 26), OrderStatusType.Paid, (1, 2m, 40m), (3, 1m, 1000m));
        await AddOrderAsync(2, Utc(12, 21), OrderStatusType.Completed, (1, 5m, 100m));
        await AddOrderAsync(2, Utc(12, 22), OrderStatusType.Shipped, (2, 1m, 100m));
        await AddOrderAsync(3, Utc(12, 1), OrderStatusType.Completed, (2, 1m, 100m));

        // Not sales: cancelled after the payment, and never paid.
        await AddOrderAsync(3, Utc(12, 26), OrderStatusType.Cancelled, (3, 1m, 1000m));
        await AddOrderAsync(3, null, OrderStatusType.Confirmed, (3, 1m, 1000m));
    }

    /// <summary>Every order also has 10 for delivery, which is not revenue.</summary>
    private async Task AddOrderAsync(int customerId, DateTime? paidAtUtc, OrderStatusType status,
        params (int ProductId, decimal Quantity, decimal Total)[] items)
    {
        await using var context = NewContext();
        var order = new OrderEntity
        {
            ReferenceNumber = Guid.NewGuid().ToString("N")[..20], MarketUserId = customerId, OrderedAtUtc = Now, PaidAtUtc = paidAtUtc,
            Status = status, DeliveryPrice = 10m, TotalAmount = items.Sum(x => x.Total) + 10m
        };
        foreach (var item in items)
        {
            context.OrderItems.Add(new OrderItemEntity
            {
                Order = order, ProductId = item.ProductId, Quantity = item.Quantity, UnitPrice = item.Total / item.Quantity,
                Subtotal = item.Total, DiscountAmount = null, DiscountPercent = null, Total = item.Total
            });
        }
        await context.SaveChangesAsync();
    }

    private async Task<PageResult<ListSalesByProductQueryDto>> ListAsync(ListSalesByProductQuery query)
    {
        await using var context = NewContext();
        return await new ListSalesByProductQueryHandler(context, _clock).Handle(query, CancellationToken.None);
    }

    private async Task<PageResult<ListSalesByCustomerQueryDto>> ListAsync(ListSalesByCustomerQuery query)
    {
        await using var context = NewContext();
        return await new ListSalesByCustomerQueryHandler(context, _clock).Handle(query, CancellationToken.None);
    }

    [Fact]
    public async Task ByProduct_OneRowPerProduct_OnlyRealSales()
    {
        // Arrange
        await AddSalesAsync();

        // Act
        var result = await ListAsync(new ListSalesByProductQuery { Period = DashboardPeriod.Last7Days });

        // Assert: Miš is sold in two orders, the cancelled and the unpaid Laptop are left out
        Assert.Equal(
            [("Laptop", "LEN-1", "Računari", 1m, 1000m), ("Miš", "LOG-1", "Miševi", 7m, 140m), ("Tastatura", "LOG-2", "Periferija", 1m, 100m)],
            result.Items.Select(x => (x.ProductName, x.Sku, x.CategoryName, x.Quantity, x.Revenue)));
        Assert.Equal(3, result.TotalItems);
    }

    [Fact]
    public async Task ByCustomer_OneRowPerCustomer_WithoutDelivery()
    {
        // Arrange
        await AddSalesAsync();

        // Act
        var last7Days = await ListAsync(new ListSalesByCustomerQuery { Period = DashboardPeriod.Last7Days });
        var last30Days = await ListAsync(new ListSalesByCustomerQuery());

        // Assert
        Assert.Equal(
            [("Azra Kovač", "azra@test.local", 1, Utc(12, 26), 1040m), ("Nina Babić", "nina@test.local", 2, Utc(12, 22), 200m)],
            last7Days.Items.Select(x => (x.CustomerName, x.Email, x.SalesCount, x.LastPurchaseAtUtc, x.Revenue)));

        // Edin bought only at the beginning of the month.
        Assert.Equal([1, 2, 3], last30Days.Items.Select(x => x.CustomerId));
    }

    [Theory]
    [InlineData(DashboardPeriod.Last7Days)]
    [InlineData(DashboardPeriod.Last30Days)]
    [InlineData(DashboardPeriod.ThisYear)]
    public async Task BothReports_HaveTheSameRevenueAsTheDashboard(DashboardPeriod period)
    {
        // Arrange: also at the edge of the 7 days, 23:30 UTC on 20.12. is already 21.12. in the store
        await AddSalesAsync();
        await AddOrderAsync(3, Utc(12, 20, 23, 30), OrderStatusType.Paid, (2, 1m, 0.05m));
        await AddOrderAsync(3, Utc(12, 20, 22, 30), OrderStatusType.Paid, (2, 1m, 0.70m));

        // Act
        await using var context = NewContext();
        var dashboard = await new GetSalesDashboardQueryHandler(context, _clock)
            .Handle(new GetSalesDashboardQuery { Period = period }, CancellationToken.None);
        var byProduct = await ListAsync(new ListSalesByProductQuery { Period = period });
        var byCustomer = await ListAsync(new ListSalesByCustomerQuery { Period = period });

        // Assert
        Assert.Equal(dashboard.Revenue.Current, byProduct.Items.Sum(x => x.Revenue));
        Assert.Equal(dashboard.Revenue.Current, byCustomer.Items.Sum(x => x.Revenue));
        Assert.Equal(dashboard.SalesCount.Current, byCustomer.Items.Sum(x => x.SalesCount));
    }

    [Theory]
    [InlineData(" miš ", null, "Miš")]
    [InlineData("log-", null, "Miš,Tastatura")] // SKU
    [InlineData(null, 1, "Miš,Tastatura")] // main category includes the subcategory of Miš
    [InlineData(null, 2, "Miš")]
    [InlineData("laptop", 1, "")]
    public async Task ByProduct_SearchAndCategory(string? search, int? categoryId, string expected)
    {
        // Arrange
        await AddSalesAsync();

        // Act
        var result = await ListAsync(new ListSalesByProductQuery { Period = DashboardPeriod.Last7Days, Search = search, CategoryId = categoryId });

        // Assert
        Assert.Equal(expected, string.Join(",", result.Items.Select(x => x.ProductName)));
    }

    [Theory]
    [InlineData("nina bab", "Nina Babić")]
    [InlineData("AZRA@", "Azra Kovač")]
    [InlineData("edin", "")] // did not buy anything in the last 7 days
    public async Task ByCustomer_Search(string search, string expected)
    {
        // Arrange
        await AddSalesAsync();

        // Act
        var result = await ListAsync(new ListSalesByCustomerQuery { Period = DashboardPeriod.Last7Days, Search = search });

        // Assert
        Assert.Equal(expected, string.Join(",", result.Items.Select(x => x.CustomerName)));
    }

    [Theory]
    [InlineData(ProductSalesSortBy.Revenue, false, "Tastatura,Miš,Laptop")]
    [InlineData(ProductSalesSortBy.Quantity, true, "Miš,Laptop,Tastatura")] // same quantity: bigger Id first
    [InlineData(ProductSalesSortBy.Quantity, false, "Tastatura,Laptop,Miš")] // same quantity: smaller Id first
    [InlineData(ProductSalesSortBy.ProductName, true, "Tastatura,Miš,Laptop")]
    [InlineData(ProductSalesSortBy.ProductName, false, "Laptop,Miš,Tastatura")]
    public async Task ByProduct_SortsByColumnInBothDirections(ProductSalesSortBy sortBy, bool descending, string expected)
    {
        // Arrange
        await AddSalesAsync();

        // Act
        var result = await ListAsync(new ListSalesByProductQuery { Period = DashboardPeriod.Last7Days, SortBy = sortBy, SortDescending = descending });

        // Assert
        Assert.Equal(expected.Split(','), result.Items.Select(x => x.ProductName));
    }

    [Theory]
    [InlineData(CustomerSalesSortBy.Revenue, false, "3,2,1")]
    [InlineData(CustomerSalesSortBy.SalesCount, true, "2,3,1")] // same count: bigger Id first
    [InlineData(CustomerSalesSortBy.SalesCount, false, "1,3,2")] // same count: smaller Id first
    [InlineData(CustomerSalesSortBy.LastPurchase, true, "1,2,3")]
    [InlineData(CustomerSalesSortBy.LastPurchase, false, "3,2,1")]
    [InlineData(CustomerSalesSortBy.CustomerName, true, "2,3,1")]
    [InlineData(CustomerSalesSortBy.CustomerName, false, "1,3,2")]
    public async Task ByCustomer_SortsByColumnInBothDirections(CustomerSalesSortBy sortBy, bool descending, string expectedIds)
    {
        // Arrange
        await AddSalesAsync();

        // Act
        var result = await ListAsync(new ListSalesByCustomerQuery { SortBy = sortBy, SortDescending = descending });

        // Assert
        Assert.Equal(expectedIds, string.Join(",", result.Items.Select(x => x.CustomerId)));
    }

    [Fact]
    public async Task Pages_TotalIsTheNumberOfRows_NotOfOrders()
    {
        // Arrange
        await AddSalesAsync();

        // Act
        var products = await ListAsync(new ListSalesByProductQuery { Paging = new PageRequest { Page = 2, PageSize = 2 } });
        var customers = await ListAsync(new ListSalesByCustomerQuery { Paging = new PageRequest { Page = 2, PageSize = 2 } });

        // Assert
        Assert.Equal((3, 2, "Miš"), (products.TotalItems, products.TotalPages, Assert.Single(products.Items).ProductName));
        Assert.Equal((3, 2, "Edin Hodžić"), (customers.TotalItems, customers.TotalPages, Assert.Single(customers.Items).CustomerName));
    }
}
