using Market.Application.Common;
using Market.Application.Modules.Catalog.ProductCategories.Queries.List;
using Market.Application.Modules.Catalog.StockMovements.Queries.List;
using Market.Application.Modules.Dashboard.Queries.GetWaiting;
using Market.Application.Modules.Sales.Orders.Commands.StartPayment;
using Market.Application.Modules.Sales.Orders.Queries.GetById;
using Market.Application.Modules.Sales.Orders.Queries.List;
using Market.Application.Modules.Sales.Orders.Queries.ListWithItems;
using Market.Domain.Entities.Catalog;
using Market.Domain.Entities.Sales;
using System.Net;
using System.Net.Http.Json;

namespace Market.Tests.OrderTests.IntegrationTests;

[Collection(IntegrationTestCollection.Name)]
public class OrderIntegrationTests
{
    private readonly CustomWebApplicationFactory<Program> _factory;

    public OrderIntegrationTests(CustomWebApplicationFactory<Program> factory)
    {
        _factory = factory;
    }

    /// <summary>
    /// Creates a product as admin (in the first enabled seeded category) and returns its id.
    /// </summary>
    private static async Task<int> CreateProductAsync(HttpClient adminClient, decimal price, bool isEnabled = true)
    {
        var categories = await adminClient.GetFromJsonAsync<PageResult<ListProductCategoriesQueryDto>>("/ProductCategories?onlyEnabled=true");

        var response = await adminClient.PostAsJsonAsync("/Products", new
        {
            Name = $"Order test {Guid.NewGuid():N}",
            Sku = $"ORD-{Guid.NewGuid():N}",
            Price = price,
            StockQuantity = 10,
            CategoryId = categories!.Items[0].Id,
            IsEnabled = isEnabled
        });
        response.EnsureSuccessStatusCode();

        var result = await response.Content.ReadFromJsonAsync<Dictionary<string, int>>();
        return result!["id"];
    }

    /// <summary>
    /// Creates a draft order with one item (2 × <paramref name="productId"/>) and returns the order and its item id.
    /// </summary>
    private static async Task<(int OrderId, int ItemId)> CreateOrderAsync(HttpClient client, int productId)
    {
        var response = await client.PostAsJsonAsync("/Orders", new
        {
            DeliveryMethod = 2, // store pickup
            PaymentMethod = 2, // card
            CurrencyCode = "BAM",
            Items = new[] { new { ProductId = productId, Quantity = 2m } }
        });
        response.EnsureSuccessStatusCode();

        var orderId = (await response.Content.ReadFromJsonAsync<Dictionary<string, int>>())!["id"];
        var order = await client.GetFromJsonAsync<GetOrderByIdQueryDto>($"/Orders/{orderId}");
        return (orderId, Assert.Single(order!.Items).Id);
    }

    /// <summary>Sends a message like Stripe: without a token, only with a signature.</summary>
    private async Task<HttpResponseMessage> SendWebhookAsync(string payload, string? signature)
    {
        var request = new HttpRequestMessage(HttpMethod.Post, "/Payments/webhook") { Content = new StringContent(payload) };
        if (signature is not null)
            request.Headers.Add("Stripe-Signature", signature);

        return await _factory.CreateClient().SendAsync(request);
    }

    /// <summary>The customer opens the payment page, pays, and the webhook arrives. Returns the session id.</summary>
    private async Task<string> PayByCardAsync(HttpClient customer, int orderId)
    {
        var start = await customer.PostAsync($"/Orders/{orderId}/payment/checkout", null);
        start.EnsureSuccessStatusCode();
        var url = (await start.Content.ReadFromJsonAsync<StartOrderPaymentCommandDto>())!.Url;
        var sessionId = url.Split('/')[^1];
        _factory.Payments.Pay(sessionId);

        var webhook = await SendWebhookAsync(sessionId, FakePaymentGateway.ValidSignature);
        Assert.Equal(HttpStatusCode.OK, webhook.StatusCode);

        return sessionId;
    }

    [Fact]
    public async Task Put_Order_ExistingItemGetsAnotherProduct_UsesPriceOfTheNewProduct()
    {
        // Arrange
        var admin = await _factory.GetAuthenticatedClientAsync();
        var firstProductId = await CreateProductAsync(admin, price: 10m);
        var secondProductId = await CreateProductAsync(admin, price: 25m);
        var (orderId, itemId) = await CreateOrderAsync(admin, firstProductId);

        // 90 % is the biggest allowed discount, so a discount from another test cannot change the result.
        var createDiscount = await admin.PostAsJsonAsync("/Discounts", new
        {
            Name = "Test popust", Percent = 90, ProductId = secondProductId, StartsAtUtc = DateTime.UtcNow.AddDays(-1)
        });
        createDiscount.EnsureSuccessStatusCode();

        // Act: the same item (Id), another product
        var response = await admin.PutAsJsonAsync($"/Orders/{orderId}", new
        {
            Items = new[] { new { Id = itemId, ProductId = secondProductId, Quantity = 2m } }
        });
        var order = await admin.GetFromJsonAsync<GetOrderByIdQueryDto>($"/Orders/{orderId}");

        // Assert: 2 × 25 = 50, minus the 90 % discount of the new product
        Assert.Equal(HttpStatusCode.NoContent, response.StatusCode);
        var item = Assert.Single(order!.Items);
        Assert.Equal(itemId, item.Id);
        Assert.Equal(secondProductId, item.Product.ProductId);
        Assert.Equal(25m, item.UnitPrice);
        Assert.Equal(50m, item.Subtotal);
        Assert.Equal(0.90m, item.DiscountPercent);
        Assert.Equal(5m, item.Total);
        Assert.Equal(5m, order.TotalAmount);

        // Ticket 126: address and city of the user who placed the order (seeded admin)
        Assert.Equal("Maršala Tita 1", order.User.UserAddress);
        Assert.Equal("Sarajevo", order.User.UserCity);
    }

    [Fact]
    public async Task Post_Order_ProductWithVariant_NeedsTheVariantAndReturnsIt()
    {
        // Arrange
        var admin = await _factory.GetAuthenticatedClientAsync();
        var productId = await CreateProductAsync(admin, price: 10m);
        var createVariant = await admin.PostAsJsonAsync($"/Products/{productId}/variants", new
        {
            Name = "512 GB", Sku = $"V-{Guid.NewGuid():N}", Price = 30m, IsEnabled = true
        });
        createVariant.EnsureSuccessStatusCode();
        var variantId = (await createVariant.Content.ReadFromJsonAsync<Dictionary<string, int>>())!["id"];
        var restock = await admin.PostAsJsonAsync($"/Products/{productId}/stock-movements", new { Type = 2, Quantity = 5, VariantId = variantId });
        restock.EnsureSuccessStatusCode();

        // Act
        var withoutVariant = await admin.PostAsJsonAsync("/Orders", new
        {
            DeliveryMethod = 2, // store pickup
            PaymentMethod = 2, // card
            CurrencyCode = "BAM",
            Items = new[] { new { ProductId = productId, Quantity = 1m } }
        });
        var withVariant = await admin.PostAsJsonAsync("/Orders", new
        {
            DeliveryMethod = 2, // store pickup
            PaymentMethod = 2, // card
            CurrencyCode = "BAM",
            Items = new[] { new { ProductId = productId, VariantId = variantId, Quantity = 1m } }
        });
        var orderId = (await withVariant.Content.ReadFromJsonAsync<Dictionary<string, int>>())!["id"];
        var details = await admin.GetFromJsonAsync<GetOrderByIdQueryDto>($"/Orders/{orderId}");
        var list = await admin.GetFromJsonAsync<PageResult<ListOrdersWithItemsQueryDto>>("/Orders/with-items");

        // Assert: the new order is the first one in the list (newest first)
        Assert.Equal(HttpStatusCode.Conflict, withoutVariant.StatusCode);
        Assert.Equal(HttpStatusCode.Created, withVariant.StatusCode);
        var item = Assert.Single(details!.Items);
        Assert.Equal(variantId, item.VariantId);
        Assert.Equal("512 GB", item.VariantName);
        Assert.Equal(30m, item.UnitPrice);
        Assert.Equal("512 GB", Assert.Single(list!.Items.Single(x => x.Id == orderId).Items).VariantName);
    }

    [Fact]
    public async Task Put_ChangeStatus_ConfirmAndCancel_AreInTheStockHistory()
    {
        // Arrange: the product has 10 pieces, the order takes 2
        var admin = await _factory.GetAuthenticatedClientAsync();
        var productId = await CreateProductAsync(admin, price: 10m);
        var (orderId, _) = await CreateOrderAsync(admin, productId);
        var order = await admin.GetFromJsonAsync<GetOrderByIdQueryDto>($"/Orders/{orderId}");

        // Act
        var confirm = await admin.PutAsJsonAsync($"/Orders/{orderId}/change-status", new { NewStatus = OrderStatusType.Confirmed });
        var cancel = await admin.PutAsJsonAsync($"/Orders/{orderId}/change-status", new { NewStatus = OrderStatusType.Cancelled });
        var history = await admin.GetFromJsonAsync<PageResult<ListStockMovementsQueryDto>>($"/Products/{productId}/stock-movements");

        // Assert: newest first, the initial stock has no order
        Assert.Equal(HttpStatusCode.NoContent, confirm.StatusCode);
        Assert.Equal(HttpStatusCode.NoContent, cancel.StatusCode);
        Assert.Equal([StockMovementType.SaleCancelled, StockMovementType.Sale, StockMovementType.Initial], history!.Items.Select(x => x.Type));
        Assert.Equal([10, 8, 10], history.Items.Select(x => x.StockAfter));
        Assert.Equal([order!.ReferenceNumber, order.ReferenceNumber, null], history.Items.Select(x => x.OrderReferenceNumber));
    }

    [Fact]
    public async Task Put_Cancel_OnlyByTheCustomerOfTheOrder_AndOnlyOnce()
    {
        // Arrange: the product has 10 pieces, the confirmed order takes 2
        var admin = await _factory.GetAuthenticatedClientAsync();
        var customer = await _factory.GetAuthenticatedClientAsync("edin@market.local", "Edin123!");
        var productId = await CreateProductAsync(admin, price: 10m);
        var (orderId, _) = await CreateOrderAsync(customer, productId);
        await admin.PutAsJsonAsync($"/Orders/{orderId}/change-status", new { NewStatus = OrderStatusType.Confirmed });

        // Act
        var anonymous = await _factory.CreateClient().PutAsJsonAsync($"/Orders/{orderId}/cancel", new { });
        var byAdmin = await admin.PutAsJsonAsync($"/Orders/{orderId}/cancel", new { });
        var longNote = await customer.PutAsJsonAsync($"/Orders/{orderId}/cancel", new { Note = new string('a', 501) });
        var cancel = await customer.PutAsJsonAsync($"/Orders/{orderId}/cancel", new { Note = "Predomislio sam se" });
        var cancelAgain = await customer.PutAsJsonAsync($"/Orders/{orderId}/cancel", new { });

        // Assert
        Assert.Equal(HttpStatusCode.Unauthorized, anonymous.StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, byAdmin.StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, longNote.StatusCode);
        Assert.Equal(HttpStatusCode.NoContent, cancel.StatusCode);
        Assert.Equal(HttpStatusCode.Conflict, cancelAgain.StatusCode);

        var order = await customer.GetFromJsonAsync<GetOrderByIdQueryDto>($"/Orders/{orderId}");
        Assert.Equal(OrderStatusType.Cancelled, order!.Status);
        Assert.Equal("Predomislio sam se", order.StatusHistory[^1].Note);
        var history = await admin.GetFromJsonAsync<PageResult<ListStockMovementsQueryDto>>($"/Products/{productId}/stock-movements");
        Assert.Equal([10, 8, 10], history!.Items.Select(x => x.StockAfter));
    }

    [Fact]
    public async Task CourierOrder_FromCreateToCompleted_KeepsTheAddressAndTheWholeHistory()
    {
        // Arrange: a customer with an address
        var admin = await _factory.GetAuthenticatedClientAsync();
        var customer = await _factory.GetAuthenticatedClientAsync("edin@market.local", "Edin123!");
        var productId = await CreateProductAsync(admin, price: 10m);
        var createAddress = await customer.PostAsJsonAsync("/UserAddresses", new
        {
            Label = "Kuća", RecipientName = "Edin A.", Street = "Titova 1", City = "Mostar", PostalCode = "88000", Country = "BiH"
        });
        var addressId = (await createAddress.Content.ReadFromJsonAsync<Dictionary<string, int>>())!["id"];
        var items = new[] { new { ProductId = productId, Quantity = 1m } };

        // Act
        var withoutDelivery = await customer.PostAsJsonAsync("/Orders", new { PaymentMethod = 2, CurrencyCode = "BAM", Items = items });
        var withoutAddress = await customer.PostAsJsonAsync("/Orders", new { DeliveryMethod = 1, PaymentMethod = 2, CurrencyCode = "BAM", Items = items });
        var foreignAddress = await admin.PostAsJsonAsync("/Orders", new { DeliveryMethod = 1, PaymentMethod = 2, CurrencyCode = "BAM", AddressId = addressId, Items = items });
        var create = await customer.PostAsJsonAsync("/Orders", new { DeliveryMethod = 1, PaymentMethod = 2, CurrencyCode = "BAM", AddressId = addressId, Items = items });
        var orderId = (await create.Content.ReadFromJsonAsync<Dictionary<string, int>>())!["id"];
        var deleteAddress = await customer.DeleteAsync($"/UserAddresses/{addressId}");

        await admin.PutAsJsonAsync($"/Orders/{orderId}/change-status", new { NewStatus = 2 });
        await PayByCardAsync(customer, orderId);
        var tooEarly = await admin.PutAsJsonAsync($"/Orders/{orderId}/change-status", new { NewStatus = 4 });
        var shipped = await admin.PutAsJsonAsync($"/Orders/{orderId}/change-status", new { NewStatus = 6, Note = "Paket 123" });
        var completed = await admin.PutAsJsonAsync($"/Orders/{orderId}/change-status", new { NewStatus = 4 });

        var forCustomer = await customer.GetFromJsonAsync<GetOrderByIdQueryDto>($"/Orders/{orderId}");
        var forAdmin = await admin.GetFromJsonAsync<GetOrderByIdQueryDto>($"/Orders/{orderId}");

        // Assert
        Assert.Equal(HttpStatusCode.BadRequest, withoutDelivery.StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, withoutAddress.StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, foreignAddress.StatusCode);
        Assert.Equal(HttpStatusCode.NoContent, deleteAddress.StatusCode);
        Assert.Equal(HttpStatusCode.Conflict, tooEarly.StatusCode);
        Assert.Equal(HttpStatusCode.NoContent, shipped.StatusCode);
        Assert.Equal(HttpStatusCode.NoContent, completed.StatusCode);

        Assert.Equal("Titova 1", forCustomer!.DeliveryAddress!.Street);
        Assert.Equal(10m, forCustomer.DeliveryPrice);
        Assert.Equal(
            [OrderStatusType.Draft, OrderStatusType.Confirmed, OrderStatusType.Paid, OrderStatusType.Shipped, OrderStatusType.Completed],
            forCustomer.StatusHistory.Select(x => x.Status));
        Assert.Equal("Paket 123", forCustomer.StatusHistory[3].Note);
        Assert.All(forCustomer.StatusHistory, x => Assert.Null(x.ChangedByName));
        Assert.Equal("Edin Alibegović", forAdmin!.StatusHistory[0].ChangedByName);
        Assert.Null(forAdmin.StatusHistory[2].ChangedByName); // paid by the webhook, not by a user
        Assert.Equal("Admin Market", forAdmin.StatusHistory[3].ChangedByName);
    }

    [Fact]
    public async Task Payment_IsChangedOnlyByTheCustomer_AndOnlyUntilItIsPaid()
    {
        // Arrange: 2 × 100 KM, card in KM
        var admin = await _factory.GetAuthenticatedClientAsync();
        var customer = await _factory.GetAuthenticatedClientAsync("edin@market.local", "Edin123!");
        var (orderId, _) = await CreateOrderAsync(customer, await CreateProductAsync(admin, price: 100m));
        var cardEur = new { PaymentMethod = 2, CurrencyCode = "EUR" };

        // Act
        var cashEur = await customer.PutAsJsonAsync($"/Orders/{orderId}/payment", new { PaymentMethod = 1, CurrencyCode = "EUR" });
        var byAdmin = await admin.PutAsJsonAsync($"/Orders/{orderId}/payment", cardEur);
        var change = await customer.PutAsJsonAsync($"/Orders/{orderId}/payment", cardEur);
        await admin.PutAsJsonAsync($"/Orders/{orderId}/change-status", new { NewStatus = OrderStatusType.Confirmed });
        var notPaid = await admin.PutAsJsonAsync($"/Orders/{orderId}/change-status", new { NewStatus = OrderStatusType.Completed });
        var paidByHand = await admin.PutAsJsonAsync($"/Orders/{orderId}/change-status", new { NewStatus = OrderStatusType.Paid });
        await PayByCardAsync(customer, orderId);
        var tooLate = await customer.PutAsJsonAsync($"/Orders/{orderId}/payment", cardEur);
        var order = await customer.GetFromJsonAsync<GetOrderByIdQueryDto>($"/Orders/{orderId}");
        var list = await customer.GetFromJsonAsync<PageResult<ListOrdersQueryDto>>("/Orders");
        var withItems = await customer.GetFromJsonAsync<PageResult<ListOrdersWithItemsQueryDto>>("/Orders/with-items");

        // Assert
        Assert.Equal(HttpStatusCode.BadRequest, cashEur.StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, byAdmin.StatusCode);
        Assert.Equal(HttpStatusCode.NoContent, change.StatusCode);
        Assert.Equal(HttpStatusCode.Conflict, notPaid.StatusCode);
        Assert.Equal(HttpStatusCode.Conflict, paidByHand.StatusCode);
        Assert.Equal(HttpStatusCode.Conflict, tooLate.StatusCode);

        Assert.Equal("EUR", order!.Payment!.CurrencyCode);
        Assert.Equal(1.95583m, order.Payment.ExchangeRate);
        Assert.Equal(Math.Round(order.TotalAmount / 1.95583m, 2, MidpointRounding.AwayFromZero), order.Payment.Amount);
        Assert.Equal(PaymentStatusType.Paid, order.Payment.Status);
        Assert.Equal(PaymentStatusType.Paid, list!.Items.Single(x => x.Id == orderId).PaymentStatus);
        Assert.Equal(PaymentMethodType.Card, withItems!.Items.Single(x => x.Id == orderId).PaymentMethod);
    }

    [Fact]
    public async Task Webhook_NeedsAValidSignature_AndCanBeRepeated()
    {
        // Arrange
        var admin = await _factory.GetAuthenticatedClientAsync();
        var customer = await _factory.GetAuthenticatedClientAsync("edin@market.local", "Edin123!");
        var (orderId, _) = await CreateOrderAsync(customer, await CreateProductAsync(admin, price: 10m));

        // Act
        var notConfirmed = await customer.PostAsync($"/Orders/{orderId}/payment/checkout", null);
        await admin.PutAsJsonAsync($"/Orders/{orderId}/change-status", new { NewStatus = OrderStatusType.Confirmed });
        var byAdmin = await admin.PostAsync($"/Orders/{orderId}/payment/checkout", null);
        var anonymous = await _factory.CreateClient().PostAsync($"/Orders/{orderId}/payment/checkout", null);
        var sessionId = await PayByCardAsync(customer, orderId);
        var again = await SendWebhookAsync(sessionId, FakePaymentGateway.ValidSignature);
        var withoutSignature = await SendWebhookAsync(sessionId, null);
        var wrongSignature = await SendWebhookAsync(sessionId, "wrong");
        var otherMessage = await SendWebhookAsync("something else", FakePaymentGateway.ValidSignature);
        var unknownPage = await SendWebhookAsync("cs_test_unknown", FakePaymentGateway.ValidSignature);
        var order = await customer.GetFromJsonAsync<GetOrderByIdQueryDto>($"/Orders/{orderId}");

        // Assert
        Assert.Equal(HttpStatusCode.Conflict, notConfirmed.StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, byAdmin.StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, anonymous.StatusCode);
        Assert.Equal(HttpStatusCode.OK, again.StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, withoutSignature.StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, wrongSignature.StatusCode);
        Assert.Equal(HttpStatusCode.OK, otherMessage.StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, unknownPage.StatusCode);
        Assert.Equal(OrderStatusType.Paid, order!.Status);
        Assert.Equal([OrderStatusType.Draft, OrderStatusType.Confirmed, OrderStatusType.Paid], order.StatusHistory.Select(x => x.Status));
    }

    [Fact]
    public async Task Refund_OnlyTheAdmin_AfterTheOrderIsCancelled()
    {
        // Arrange: paid by card
        var admin = await _factory.GetAuthenticatedClientAsync();
        var employee = await _factory.GetAuthenticatedClientAsync(
            CustomWebApplicationFactory<Program>.EmployeeEmail, CustomWebApplicationFactory<Program>.EmployeePassword);
        var customer = await _factory.GetAuthenticatedClientAsync("edin@market.local", "Edin123!");
        var (orderId, _) = await CreateOrderAsync(customer, await CreateProductAsync(admin, price: 10m));
        await admin.PutAsJsonAsync($"/Orders/{orderId}/change-status", new { NewStatus = OrderStatusType.Confirmed });
        await PayByCardAsync(customer, orderId);

        // Act
        var notCancelled = await admin.PostAsync($"/Orders/{orderId}/payment/refund", null);
        await admin.PutAsJsonAsync($"/Orders/{orderId}/change-status", new { NewStatus = OrderStatusType.Cancelled });
        var byEmployee = await employee.PostAsync($"/Orders/{orderId}/payment/refund", null);
        var byCustomer = await customer.PostAsync($"/Orders/{orderId}/payment/refund", null);
        var waiting = await employee.GetFromJsonAsync<PageResult<ListOrdersQueryDto>>("/Orders?onlyWaitingForRefund=true");
        var dashboard = await admin.GetFromJsonAsync<GetWaitingDashboardQueryDto>("/Dashboard/waiting");
        var refunded = await admin.PostAsync($"/Orders/{orderId}/payment/refund", null);
        var waitingAfter = await employee.GetFromJsonAsync<PageResult<ListOrdersQueryDto>>("/Orders?onlyWaitingForRefund=true");
        var again = await admin.PostAsync($"/Orders/{orderId}/payment/refund", null);
        var order = await customer.GetFromJsonAsync<GetOrderByIdQueryDto>($"/Orders/{orderId}");

        // Assert
        Assert.Equal(HttpStatusCode.Conflict, notCancelled.StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, byEmployee.StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, byCustomer.StatusCode);
        Assert.Equal(HttpStatusCode.NoContent, refunded.StatusCode);
        Assert.Equal(HttpStatusCode.Conflict, again.StatusCode);
        Assert.Equal(PaymentStatusType.Refunded, order!.Payment!.Status);
        Assert.NotNull(order.Payment.RefundedAtUtc);
        Assert.Contains(waiting!.Items, x => x.Id == orderId);
        Assert.Equal(dashboard!.RefundsToMake, waiting.TotalItems); // the number on the dashboard matches the list
        Assert.DoesNotContain(waitingAfter!.Items, x => x.Id == orderId);
        Assert.Equal(OrderStatusType.Cancelled, order.Status);
    }

    [Fact]
    public async Task Employee_SeesAllOrdersAndChangesTheStatus_ButNotTheItems()
    {
        // Arrange: the order belongs to a customer
        var admin = await _factory.GetAuthenticatedClientAsync();
        var employee = await _factory.GetAuthenticatedClientAsync(
            CustomWebApplicationFactory<Program>.EmployeeEmail, CustomWebApplicationFactory<Program>.EmployeePassword);
        var customer = await _factory.GetAuthenticatedClientAsync("edin@market.local", "Edin123!");
        var productId = await CreateProductAsync(admin, price: 10m);
        var (orderId, itemId) = await CreateOrderAsync(customer, productId);

        // Act
        var update = await employee.PutAsJsonAsync($"/Orders/{orderId}", new
        {
            Items = new[] { new { Id = itemId, ProductId = productId, Quantity = 5m } }
        });
        var confirm = await employee.PutAsJsonAsync($"/Orders/{orderId}/change-status", new { NewStatus = 2 });
        var details = await employee.GetFromJsonAsync<GetOrderByIdQueryDto>($"/Orders/{orderId}");
        var list = await employee.GetFromJsonAsync<PageResult<ListOrdersQueryDto>>("/Orders");
        var withItems = await employee.GetFromJsonAsync<PageResult<ListOrdersWithItemsQueryDto>>("/Orders/with-items");

        // Assert: the new order is the first one in the lists (newest first)
        Assert.Equal(HttpStatusCode.NotFound, update.StatusCode);
        Assert.Equal(HttpStatusCode.NoContent, confirm.StatusCode);
        Assert.Equal(2m, Assert.Single(details!.Items).Quantity);
        Assert.Equal("Employee Market", details.StatusHistory[1].ChangedByName);
        Assert.Contains(list!.Items, x => x.Id == orderId);
        Assert.Contains(withItems!.Items, x => x.Id == orderId);
    }

    [Theory]
    [InlineData("nina.bijedic@email.com", "Customer123!")] // another customer
    [InlineData("manager@market.local", "Manager123!")]    // the manager flag alone is not enough
    public async Task NotStaff_CannotSeeOrChangeAnOrderOfAnotherCustomer(string email, string password)
    {
        // Arrange
        var admin = await _factory.GetAuthenticatedClientAsync();
        var customer = await _factory.GetAuthenticatedClientAsync("edin@market.local", "Edin123!");
        var other = await _factory.GetAuthenticatedClientAsync(email, password);
        var (orderId, _) = await CreateOrderAsync(customer, await CreateProductAsync(admin, price: 10m));

        // Act
        var ownChange = await customer.PutAsJsonAsync($"/Orders/{orderId}/change-status", new { NewStatus = 5 });
        var change = await other.PutAsJsonAsync($"/Orders/{orderId}/change-status", new { NewStatus = 2 });
        var details = await other.GetAsync($"/Orders/{orderId}");
        var list = await other.GetFromJsonAsync<PageResult<ListOrdersQueryDto>>("/Orders");
        var withItems = await other.GetFromJsonAsync<PageResult<ListOrdersWithItemsQueryDto>>("/Orders/with-items");

        // Assert
        Assert.Equal(HttpStatusCode.Forbidden, ownChange.StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, change.StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, details.StatusCode);
        Assert.DoesNotContain(list!.Items, x => x.Id == orderId);
        Assert.DoesNotContain(withItems!.Items, x => x.Id == orderId);
    }

    [Fact]
    public async Task Post_Order_WithANullItem_ShouldReturnBadRequest()
    {
        // Arrange
        var customer = await _factory.GetAuthenticatedClientAsync("edin@market.local", "Edin123!");

        // Act
        var response = await customer.PostAsJsonAsync("/Orders", new
        {
            DeliveryMethod = 2, PaymentMethod = 2, CurrencyCode = "BAM", Items = new object?[] { null }
        });

        // Assert
        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Contains("Stavka ne može biti prazna.", await response.Content.ReadAsStringAsync());
    }

    [Fact]
    public async Task Put_Order_ExistingItemGetsDisabledProduct_ShouldReturnConflict()
    {
        // Arrange
        var admin = await _factory.GetAuthenticatedClientAsync();
        var enabledProductId = await CreateProductAsync(admin, price: 10m);
        var disabledProductId = await CreateProductAsync(admin, price: 10m, isEnabled: false);
        var (orderId, itemId) = await CreateOrderAsync(admin, enabledProductId);

        // Act
        var response = await admin.PutAsJsonAsync($"/Orders/{orderId}", new
        {
            Items = new[] { new { Id = itemId, ProductId = disabledProductId, Quantity = 1m } }
        });

        // Assert
        Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);
    }
}
