using Market.Application.Abstractions;
using Market.Application.Modules.Catalog.Products.Queries.List;
using Market.Application.Modules.Settings.ShopSettings.Commands.Update;
using Market.Application.Modules.Settings.ShopSettings.Queries.Get;
using Market.Domain.Entities.Catalog;
using Microsoft.Extensions.Time.Testing;

namespace Market.Tests.SettingsTests.UnitTests;

/// <summary>
/// Shop settings: one row that comes with the database, the change by the administrator,
/// and the low stock mark that uses the threshold. The courier price is tested in OrderDeliveryUnitTests.
/// </summary>
public class ShopSettingsUnitTests
{
    private readonly FakeTimeProvider _clock = new(new DateTimeOffset(2026, 12, 22, 12, 0, 0, TimeSpan.Zero));

    // One database per test; every context below is a new request to the same database.
    private readonly string _databaseName = Guid.NewGuid().ToString();

    private DatabaseContext NewContext()
    {
        var options = new DbContextOptionsBuilder<DatabaseContext>()
            .UseInMemoryDatabase(_databaseName)
            .Options;

        var context = new DatabaseContext(options, _clock);
        context.Database.EnsureCreated(); // the settings row from StaticDataSeeder

        return context;
    }

    private async Task UpdateAsync(decimal courierPrice, int lowStockThreshold)
    {
        await using var context = NewContext();
        await new UpdateShopSettingsCommandHandler(context).Handle(
            new UpdateShopSettingsCommand { CourierPrice = courierPrice, LowStockThreshold = lowStockThreshold }, CancellationToken.None);
    }

    private async Task<GetShopSettingsQueryDto> GetAsync()
    {
        await using var context = NewContext();
        return await new GetShopSettingsQueryHandler(context).Handle(new GetShopSettingsQuery(), CancellationToken.None);
    }

    private async Task<IReadOnlyList<ListProductsQueryDto>> ListProductsAsync(bool onlyLowStock)
    {
        await using var context = NewContext();
        var page = await new ListProductsQueryHandler(context, new FakeVisitor(), _clock)
            .Handle(new ListProductsQuery { OnlyLowStock = onlyLowStock }, CancellationToken.None);

        return page.Items;
    }

    [Fact]
    public async Task Update_ChangesTheOnlyRow()
    {
        // Act
        var before = await GetAsync();
        await UpdateAsync(7.50m, 3);
        var after = await GetAsync();

        // Assert
        Assert.Equal((10m, 10), (before.CourierPrice, before.LowStockThreshold));
        Assert.Equal((7.50m, 3), (after.CourierPrice, after.LowStockThreshold));
        await using var context = NewContext();
        Assert.Equal(1, await context.ShopSettings.CountAsync());
    }

    [Fact]
    public async Task ProductList_LowStock_FollowsTheThreshold_AndSkipsUsedProducts()
    {
        // Arrange
        await using (var context = NewContext())
        {
            var category = new ProductCategoryEntity { Name = "Periferija", IsEnabled = true };
            foreach (var (name, stock, condition) in new[]
            {
                ("A rasprodan", 0, ProductCondition.New),
                ("B na pragu", 10, ProductCondition.New),
                ("C iznad praga", 11, ProductCondition.New),
                ("D polovan", 1, ProductCondition.Used)
            })
            {
                context.Products.Add(new ProductEntity
                {
                    Name = name, Sku = name, Price = 10m, StockQuantity = stock, Condition = condition, Category = category, IsEnabled = true
                });
            }
            await context.SaveChangesAsync();
        }

        // Act
        var all = await ListProductsAsync(onlyLowStock: false);
        var low = await ListProductsAsync(onlyLowStock: true);
        await UpdateAsync(10m, 0);
        var lowWithZero = await ListProductsAsync(onlyLowStock: true);

        // Assert
        Assert.Equal([true, true, false, false], all.Select(x => x.IsLowStock));
        Assert.Equal(["A rasprodan", "B na pragu"], low.Select(x => x.Name));
        Assert.All(low, x => Assert.True(x.IsLowStock));
        Assert.Equal("A rasprodan", Assert.Single(lowWithZero).Name); // threshold 0 = only sold out products
    }

    [Theory]
    [InlineData("0", 0, true)]         // free delivery, only sold out products
    [InlineData("100", 1000, true)]
    [InlineData("7.50", 5, true)]
    [InlineData("7.500", 5, true)]     // the zero at the end changes nothing
    [InlineData("7.505", 5, false)]    // 3 decimals
    [InlineData("-0.01", 5, false)]
    [InlineData("100.01", 5, false)]
    [InlineData("10", -1, false)]
    [InlineData("10", 1001, false)]
    [InlineData(null, 5, false)]       // a missing price must not become free delivery
    [InlineData("10", null, false)]
    public void Validator_ChecksBothValues(string? courierPrice, int? lowStockThreshold, bool isValid)
    {
        // Arrange: decimal cannot be written in an attribute, so the price is text
        var command = new UpdateShopSettingsCommand
        {
            CourierPrice = courierPrice is null ? null : decimal.Parse(courierPrice, System.Globalization.CultureInfo.InvariantCulture),
            LowStockThreshold = lowStockThreshold
        };

        // Act
        var result = new UpdateShopSettingsCommandValidator().Validate(command);

        // Assert
        Assert.Equal(isValid, result.IsValid);
    }

    /// <summary>Visitor who is not logged in.</summary>
    private sealed class FakeVisitor : IAppCurrentUser
    {
        public int? UserId => null;
        public string? Email => null;
        public bool IsAuthenticated => false;
        public bool IsAdmin => false;
        public bool IsManager => false;
        public bool IsEmployee => false;
    }
}
