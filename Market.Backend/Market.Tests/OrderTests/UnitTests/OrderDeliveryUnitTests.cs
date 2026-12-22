using Market.Application.Abstractions;
using Market.Application.Common.Exceptions;
using Market.Application.Modules.Sales.Orders.Commands.Create;
using Market.Application.Modules.Sales.Orders.Commands.Status;
using Market.Application.Modules.Sales.Orders.Commands.Update;
using Market.Domain.Entities.Catalog;
using Market.Domain.Entities.Identity;
using Market.Domain.Entities.Sales;
using Market.Infrastructure.Common;
using Microsoft.Extensions.Time.Testing;

namespace Market.Tests.OrderTests.UnitTests;

/// <summary>
/// Delivery and status history: the address is copied to the order, a courier costs 10 (from the shop settings),
/// a courier order must be shipped before it is completed, and every status change is saved.
/// </summary>
public class OrderDeliveryUnitTests
{
    private const int CustomerId = 1;
    private const int AdminId = 2;

    private readonly FakeTimeProvider _clock = new(new DateTimeOffset(2026, 12, 16, 12, 0, 0, TimeSpan.Zero));

    // One database per test; every context below is a new request to the same database.
    private readonly string _databaseName = Guid.NewGuid().ToString();

    private DatabaseContext NewContext()
    {
        var options = new DbContextOptionsBuilder<DatabaseContext>()
            .UseInMemoryDatabase(_databaseName)
            .Options;

        var context = new DatabaseContext(options, _clock);
        context.Database.EnsureCreated(); // currencies and the EUR rate from StaticDataSeeder

        return context;
    }

    /// <summary>Product with the price 100 and 10 pieces in stock.</summary>
    private async Task<int> AddProductAsync()
    {
        await using var context = NewContext();
        var product = new ProductEntity
        {
            Name = "Miš", Sku = "SKU-1", Price = 100m, StockQuantity = 10, IsEnabled = true,
            Category = new ProductCategoryEntity { Name = "Periferija", IsEnabled = true }
        };
        context.Products.Add(product);
        await context.SaveChangesAsync();

        return product.Id;
    }

    private async Task<int> AddAddressAsync(int userId, string street)
    {
        await using var context = NewContext();
        var address = new UserAddressEntity
        {
            MarketUserId = userId, Label = "Kuća", RecipientName = "Test Kupac", Phone = "061 111 222",
            Street = street, City = "Mostar", PostalCode = "88000", Country = "BiH"
        };
        context.UserAddresses.Add(address);
        await context.SaveChangesAsync();

        return address.Id;
    }

    /// <summary>The customer orders 1 piece for 100.</summary>
    private async Task<int> CreateAsync(int productId, DeliveryMethodType? method, int? addressId = null)
    {
        await using var context = NewContext();
        return await new CreateOrderCommandHandler(context, new FakeUser(CustomerId, false), _clock, new CurrencyConverter(context, _clock)).Handle(new CreateOrderCommand
        {
            DeliveryMethod = method,
            AddressId = addressId,
            PaymentMethod = PaymentMethodType.CashOnDelivery, CurrencyCode = "BAM",
            Items = [new CreateOrderCommandItem { ProductId = productId, Quantity = 1m }]
        }, CancellationToken.None);
    }

    /// <summary>The order gets 2 new pieces for 200.</summary>
    private async Task UpdateAsync(int orderId, int productId, DeliveryMethodType? method, int? addressId = null, bool asAdmin = false)
    {
        await using var context = NewContext();
        var user = asAdmin ? new FakeUser(AdminId, true) : new FakeUser(CustomerId, false);
        await new UpdateOrderCommandHandler(context, user, _clock, new CurrencyConverter(context, _clock)).Handle(new UpdateOrderCommand
        {
            Id = orderId,
            DeliveryMethod = method,
            AddressId = addressId,
            Items = [new UpdateOrderCommandItem { ProductId = productId, Quantity = 2m }]
        }, CancellationToken.None);
    }

    private async Task ChangeStatusAsync(int orderId, OrderStatusType status, string? note = null)
    {
        await using var context = NewContext();
        await new ChangeOrderStatusCommandHandler(context, new FakeUser(AdminId, true), _clock, new FakePaymentGateway())
            .Handle(new ChangeOrderStatusCommand { Id = orderId, NewStatus = status, Note = note }, CancellationToken.None);
    }

    private async Task<OrderEntity> GetOrderAsync(int orderId)
    {
        await using var context = NewContext();
        return await context.Orders.Include(x => x.StatusHistory).SingleAsync(x => x.Id == orderId);
    }

    [Fact]
    public async Task Create_Courier_CopiesTheAddress_AndLaterChangesDoNotTouchTheOrder()
    {
        // Arrange
        var productId = await AddProductAsync();
        var addressId = await AddAddressAsync(CustomerId, "Titova 1");

        // Act: the customer orders, then changes and deletes the address
        var orderId = await CreateAsync(productId, DeliveryMethodType.Courier, addressId);
        await using (var context = NewContext())
        {
            var address = await context.UserAddresses.SingleAsync();
            address.Street = "Nova 5";
            await context.SaveChangesAsync();
            context.UserAddresses.Remove(address);
            await context.SaveChangesAsync();
        }

        // Assert: 100 for the product + 10 for the courier
        var order = await GetOrderAsync(orderId);
        Assert.Equal(DeliveryMethodType.Courier, order.DeliveryMethod);
        Assert.Equal("Test Kupac", order.DeliveryRecipientName);
        Assert.Equal("061 111 222", order.DeliveryPhone);
        Assert.Equal("Titova 1", order.DeliveryStreet);
        Assert.Equal("Mostar", order.DeliveryCity);
        Assert.Equal("88000", order.DeliveryPostalCode);
        Assert.Equal("BiH", order.DeliveryCountry);
        Assert.Equal(10m, order.DeliveryPrice);
        Assert.Equal(110m, order.TotalAmount);
    }

    [Fact]
    public async Task Create_StorePickup_IsFreeAndHasNoAddress()
    {
        // Arrange
        var productId = await AddProductAsync();

        // Act
        var order = await GetOrderAsync(await CreateAsync(productId, DeliveryMethodType.StorePickup));

        // Assert
        Assert.Null(order.DeliveryStreet);
        Assert.Equal(0m, order.DeliveryPrice);
        Assert.Equal(100m, order.TotalAmount);
    }

    [Fact]
    public async Task Create_AddressOfAnotherCustomer_ThrowsNotFound()
    {
        // Arrange
        var productId = await AddProductAsync();
        var foreignAddressId = await AddAddressAsync(userId: 99, "Tuđa 1");

        // Act & Assert
        await Assert.ThrowsAsync<MarketNotFoundException>(() => CreateAsync(productId, DeliveryMethodType.Courier, foreignAddressId));
    }

    [Fact]
    public async Task Update_WithoutDelivery_KeepsIt_AndPickupRemovesTheAddress()
    {
        // Arrange
        var productId = await AddProductAsync();
        var orderId = await CreateAsync(productId, DeliveryMethodType.Courier, await AddAddressAsync(CustomerId, "Titova 1"));

        // Act
        await UpdateAsync(orderId, productId, method: null);
        var kept = await GetOrderAsync(orderId);
        await UpdateAsync(orderId, productId, DeliveryMethodType.StorePickup);
        var pickup = await GetOrderAsync(orderId);

        // Assert: 2 × 100, with and without the courier
        Assert.Equal("Titova 1", kept.DeliveryStreet);
        Assert.Equal(210m, kept.TotalAmount);
        Assert.Equal(DeliveryMethodType.StorePickup, pickup.DeliveryMethod);
        Assert.Null(pickup.DeliveryRecipientName);
        Assert.Null(pickup.DeliveryPhone);
        Assert.Null(pickup.DeliveryStreet);
        Assert.Null(pickup.DeliveryCity);
        Assert.Null(pickup.DeliveryPostalCode);
        Assert.Null(pickup.DeliveryCountry);
        Assert.Equal(200m, pickup.TotalAmount);
    }

    [Fact]
    public async Task CourierPriceChanged_DraftTakesIt_OnlyWhenCourierIsSentAgain()
    {
        // Arrange
        var productId = await AddProductAsync();
        var addressId = await AddAddressAsync(CustomerId, "Titova 1");
        var orderId = await CreateAsync(productId, DeliveryMethodType.Courier, addressId);

        // Act
        await using (var context = NewContext())
        {
            (await context.ShopSettings.SingleAsync()).CourierPrice = 7.50m;
            await context.SaveChangesAsync();
        }
        var untouched = await GetOrderAsync(orderId);
        await UpdateAsync(orderId, productId, method: null);
        var onlyItems = await GetOrderAsync(orderId);
        await UpdateAsync(orderId, productId, DeliveryMethodType.Courier, addressId);
        var withCourier = await GetOrderAsync(orderId);
        var newOrder = await GetOrderAsync(await CreateAsync(productId, DeliveryMethodType.Courier, addressId));

        // Assert: an update orders 2 × 100, a new order 1 × 100
        Assert.Equal((10m, 110m), (untouched.DeliveryPrice, untouched.TotalAmount));
        Assert.Equal((10m, 210m), (onlyItems.DeliveryPrice, onlyItems.TotalAmount));
        Assert.Equal((7.50m, 207.50m), (withCourier.DeliveryPrice, withCourier.TotalAmount));
        Assert.Equal((7.50m, 107.50m), (newOrder.DeliveryPrice, newOrder.TotalAmount));
    }

    [Fact]
    public async Task Update_ByAdmin_UsesAnAddressOfTheCustomer_NotOfTheAdmin()
    {
        // Arrange
        var productId = await AddProductAsync();
        var customerAddressId = await AddAddressAsync(CustomerId, "Kupčeva 1");
        var adminAddressId = await AddAddressAsync(AdminId, "Adminova 1");
        var orderId = await CreateAsync(productId, DeliveryMethodType.StorePickup);

        // Act & Assert
        await Assert.ThrowsAsync<MarketNotFoundException>(
            () => UpdateAsync(orderId, productId, DeliveryMethodType.Courier, adminAddressId, asAdmin: true));
        await UpdateAsync(orderId, productId, DeliveryMethodType.Courier, customerAddressId, asAdmin: true);

        var order = await GetOrderAsync(orderId);
        Assert.Equal("Kupčeva 1", order.DeliveryStreet);
        Assert.Equal(210m, order.TotalAmount);
    }

    [Fact]
    public async Task ChangeStatus_OldDraftWithoutDelivery_CannotBeConfirmed()
    {
        // Arrange: the validator does not allow this in a new order
        var productId = await AddProductAsync();
        var orderId = await CreateAsync(productId, method: null);

        // Act
        var ex = await Assert.ThrowsAsync<MarketBusinessRuleException>(() => ChangeStatusAsync(orderId, OrderStatusType.Confirmed));

        // Assert
        Assert.Equal("order.delivery.required", ex.Code);
        Assert.Equal(OrderStatusType.Draft, (await GetOrderAsync(orderId)).Status);
    }

    [Fact]
    public async Task ChangeStatus_CourierOrder_MustBeShippedBeforeCompleted()
    {
        // Arrange
        var productId = await AddProductAsync();
        var orderId = await CreateAsync(productId, DeliveryMethodType.Courier, await AddAddressAsync(CustomerId, "Titova 1"));
        await ChangeStatusAsync(orderId, OrderStatusType.Confirmed);

        // Act
        var ex = await Assert.ThrowsAsync<MarketBusinessRuleException>(() => ChangeStatusAsync(orderId, OrderStatusType.Completed));
        await ChangeStatusAsync(orderId, OrderStatusType.Shipped);
        await ChangeStatusAsync(orderId, OrderStatusType.Completed);

        // Assert
        Assert.Equal("order.status.notShipped", ex.Code);
        Assert.Equal(OrderStatusType.Completed, (await GetOrderAsync(orderId)).Status);
    }

    [Theory]
    [InlineData(DeliveryMethodType.StorePickup)]
    [InlineData(null)] // an old order, paid before the delivery was added
    public async Task ChangeStatus_OrderWithoutCourier_CannotBeShipped_ButCanBeCompleted(DeliveryMethodType? method)
    {
        // Arrange
        var productId = await AddProductAsync();
        var orderId = await CreateAsync(productId, method);
        await using (var context = NewContext())
        {
            (await context.Orders.SingleAsync()).Status = OrderStatusType.Paid;
            await context.SaveChangesAsync();
        }

        // Act
        var ex = await Assert.ThrowsAsync<MarketBusinessRuleException>(() => ChangeStatusAsync(orderId, OrderStatusType.Shipped));
        await ChangeStatusAsync(orderId, OrderStatusType.Completed);

        // Assert
        Assert.Equal("order.status.notCourier", ex.Code);
        Assert.Equal(OrderStatusType.Completed, (await GetOrderAsync(orderId)).Status);
    }

    [Fact]
    public async Task CancelShipped_ReturnsTheStock_AndEveryChangeIsInTheHistory()
    {
        // Arrange
        var productId = await AddProductAsync();
        var start = _clock.GetUtcNow().UtcDateTime;
        var orderId = await CreateAsync(productId, DeliveryMethodType.Courier, await AddAddressAsync(CustomerId, "Titova 1"));

        // Act: one hour between the changes
        foreach (var status in new[] { OrderStatusType.Confirmed, OrderStatusType.Shipped })
        {
            _clock.Advance(TimeSpan.FromHours(1));
            await ChangeStatusAsync(orderId, status, note: "   ");
        }
        _clock.Advance(TimeSpan.FromHours(1));
        await ChangeStatusAsync(orderId, OrderStatusType.Cancelled, note: " Paket se vratio. ");

        // Assert
        await using var context = NewContext();
        Assert.Equal(10, (await context.Products.SingleAsync()).StockQuantity);

        var order = await GetOrderAsync(orderId);
        var history = order.StatusHistory.OrderBy(x => x.ChangedAtUtc).ToList();
        Assert.Equal(
            [OrderStatusType.Draft, OrderStatusType.Confirmed, OrderStatusType.Shipped, OrderStatusType.Cancelled],
            history.Select(x => x.Status));
        Assert.Equal([0, 1, 2, 3], history.Select(x => (x.ChangedAtUtc - start).TotalHours));
        Assert.Equal([CustomerId, AdminId, AdminId, AdminId], history.Select(x => x.ChangedByUserId!.Value));
        Assert.Equal([null, null, null, "Paket se vratio."], history.Select(x => x.Note));
        Assert.Null(order.PaidAtUtc); // cash on delivery, and the parcel came back
    }

    [Fact]
    public async Task ChangeStatus_Rejected_IsNotInTheHistory()
    {
        // Arrange
        var productId = await AddProductAsync();
        var orderId = await CreateAsync(productId, DeliveryMethodType.StorePickup);

        // Act
        await Assert.ThrowsAsync<MarketBusinessRuleException>(() => ChangeStatusAsync(orderId, OrderStatusType.Completed));

        // Assert: only the first row, from creating the order
        Assert.Equal(OrderStatusType.Draft, Assert.Single((await GetOrderAsync(orderId)).StatusHistory).Status);
    }

    [Theory]
    [InlineData(true, false, true)]   // admin
    [InlineData(false, true, true)]   // employee
    [InlineData(false, false, false)] // customer
    public async Task ChangeStatus_OnlyStaffIsAllowed(bool isAdmin, bool isEmployee, bool allowed)
    {
        // Arrange: the handler is called directly, so the policy on the endpoint does not help here
        var orderId = await CreateAsync(await AddProductAsync(), DeliveryMethodType.StorePickup);
        await using var context = NewContext();
        var handler = new ChangeOrderStatusCommandHandler(context, new FakeUser(CustomerId, isAdmin, isEmployee), _clock, new FakePaymentGateway());

        // Act
        var ex = await Record.ExceptionAsync(() => handler.Handle(
            new ChangeOrderStatusCommand { Id = orderId, NewStatus = OrderStatusType.Confirmed }, CancellationToken.None));

        // Assert
        Assert.Equal(allowed, ex is null);
        Assert.True(allowed || ex is MarketForbiddenException);
    }

    [Theory]
    [InlineData(1, 5, true, true)]         // courier with an address
    [InlineData(1, null, false, false)]    // courier without an address
    [InlineData(1, 0, false, false)]       // 0 is not an id
    [InlineData(2, null, true, true)]      // pickup
    [InlineData(2, 5, false, false)]       // an address makes no sense for a pickup
    [InlineData(null, null, false, true)]  // required in a new order, "keep the delivery" in an update
    [InlineData(null, 5, false, false)]    // an address without a method
    [InlineData(9, null, false, false)]    // unknown method
    public void Validators_DeliveryMethodAndAddress(int? method, int? addressId, bool createValid, bool updateValid)
    {
        // Act
        var create = new CreateOrderCommandValidator().Validate(new CreateOrderCommand
        {
            DeliveryMethod = (DeliveryMethodType?)method, AddressId = addressId, PaymentMethod = PaymentMethodType.Card, CurrencyCode = "BAM",
            Items = [new CreateOrderCommandItem { ProductId = 1, Quantity = 1m }]
        });
        var update = new UpdateOrderCommandValidator().Validate(new UpdateOrderCommand
        {
            Id = 1, DeliveryMethod = (DeliveryMethodType?)method, AddressId = addressId,
            Items = [new UpdateOrderCommandItem { ProductId = 1, Quantity = 1m }]
        });

        // Assert
        Assert.Equal(createValid, create.IsValid);
        Assert.Equal(updateValid, update.IsValid);
    }

    [Theory]
    [InlineData(6, 500, true)]
    [InlineData(6, 501, false)]
    [InlineData(0, 0, false)]
    [InlineData(7, 0, false)]
    public void StatusValidator_ChecksTheStatusAndTheNoteLength(int status, int noteLength, bool expected)
    {
        // Act
        var result = new ChangeOrderStatusCommandValidator().Validate(new ChangeOrderStatusCommand
        {
            Id = 1, NewStatus = (OrderStatusType)status, Note = new string('a', noteLength)
        });

        // Assert
        Assert.Equal(expected, result.IsValid);
    }

    private sealed class FakeUser(int userId, bool isAdmin, bool isEmployee = false) : IAppCurrentUser
    {
        public int? UserId => userId;
        public string? Email => null;
        public bool IsAuthenticated => true;
        public bool IsAdmin => isAdmin;
        public bool IsManager => false;
        public bool IsEmployee => isEmployee;
    }
}
