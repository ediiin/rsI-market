using Market.Application.Common;
using Market.Application.Modules.Catalog.ProductCategories.Queries.List;
using Market.Application.Modules.Catalog.ProductImages.Commands.Create;
using Market.Application.Modules.Catalog.Products.Queries.List;
using Market.Application.Modules.Catalog.Products.Queries.NameAvailability;
using Market.Application.Modules.Catalog.Products.Queries.Suggestions;
using Market.Domain.Entities.Catalog;
using Market.Shared.Dtos;
using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;

namespace Market.Tests.ProductTests.IntegrationTests;

[Collection(IntegrationTestCollection.Name)]
public class ProductIntegrationTests
{
    // Smallest valid PNG: 1×1 transparent pixel.
    private static readonly byte[] OnePixelPng = Convert.FromBase64String(
        "iVBORw0KGgoAAAANSUhEUgAAAAEAAAABCAYAAAAfFcSJAAAADUlEQVR42mNkYPhfDwAChwGA60e6kgAAAABJRU5ErkJggg==");

    private readonly CustomWebApplicationFactory<Program> _factory;

    public ProductIntegrationTests(CustomWebApplicationFactory<Program> factory)
    {
        _factory = factory;
    }

    /// <summary>
    /// Creates a product as admin (in the first seeded category) and returns its id.
    /// </summary>
    private static async Task<int> CreateProductAsync(HttpClient adminClient, string name, bool isEnabled)
    {
        var categories = await adminClient.GetFromJsonAsync<PageResult<ListProductCategoriesQueryDto>>("/ProductCategories?onlyEnabled=true");

        var response = await adminClient.PostAsJsonAsync("/Products", new
        {
            Name = name,
            Sku = $"T-{Guid.NewGuid():N}",
            Price = 10m,
            StockQuantity = 5,
            CategoryId = categories!.Items[0].Id,
            IsEnabled = isEnabled
        });
        response.EnsureSuccessStatusCode();

        var result = await response.Content.ReadFromJsonAsync<Dictionary<string, int>>();
        return result!["id"];
    }

    [Fact]
    public async Task Get_Products_DisabledProduct_IsListedOnlyForAdmin()
    {
        // Arrange
        var admin = await _factory.GetAuthenticatedClientAsync();
        var anonymous = _factory.CreateClient();
        var name = $"Disabled {Guid.NewGuid():N}";
        var id = await CreateProductAsync(admin, name, isEnabled: false);

        // Act
        var adminList = await admin.GetFromJsonAsync<PageResult<ListProductsQueryDto>>($"/Products?search={name}");
        var anonymousList = await anonymous.GetFromJsonAsync<PageResult<ListProductsQueryDto>>($"/Products?search={name}");
        var anonymousGet = await anonymous.GetAsync($"/Products/{id}");

        // Assert
        Assert.Single(adminList!.Items);
        Assert.Empty(anonymousList!.Items);
        Assert.Equal(HttpStatusCode.NotFound, anonymousGet.StatusCode);
    }

    [Fact]
    public async Task Post_Product_DuplicateNameInDifferentCase_ShouldReturnConflict()
    {
        // Arrange
        var admin = await _factory.GetAuthenticatedClientAsync();
        var name = $"Unique {Guid.NewGuid():N}";
        await CreateProductAsync(admin, name, isEnabled: true);

        // Act
        var available = await admin.GetFromJsonAsync<CheckProductNameAvailabilityQueryDto>(
            $"/Products/name-available?name={name.ToUpperInvariant()}");
        var response = await admin.PostAsJsonAsync("/Products", new { Name = name.ToUpperInvariant(), Sku = $"T-{Guid.NewGuid():N}", Price = 1m, CategoryId = 1 });

        // Assert
        // (the unique name needs the database, so the handler checks it: 409, not a field error from the validator)
        Assert.False(available!.Available);
        Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);
        var error = await response.Content.ReadFromJsonAsync<ErrorDto>();
        Assert.Equal("entity.error", error!.Code);
        Assert.Equal("Proizvod sa ovim nazivom već postoji.", error.Message);
    }

    [Fact]
    public async Task Suggestions_WithoutLogin_OnlyEnabledProducts()
    {
        // Arrange: a unique word, so products from other tests do not get in the way
        var admin = await _factory.GetAuthenticatedClientAsync();
        var anonymous = _factory.CreateClient();
        var word = $"Sug{Guid.NewGuid():N}"[..12];
        await CreateProductAsync(admin, $"Monitor {word}", isEnabled: true);
        await CreateProductAsync(admin, $"{word} Pro", isEnabled: true);
        await CreateProductAsync(admin, $"{word} Hidden", isEnabled: false);

        // Act
        var suggestions = await anonymous.GetFromJsonAsync<List<ListProductSuggestionsQueryDto>>($"/Products/suggestions?term={word}");
        var forAdmin = await admin.GetFromJsonAsync<List<ListProductSuggestionsQueryDto>>($"/Products/suggestions?term={word}");
        var tooShort = await anonymous.GetAsync("/Products/suggestions?term=a");

        // Assert
        Assert.Equal([$"{word} Pro", $"Monitor {word}"], suggestions!.Select(x => x.Name));
        Assert.Equal(suggestions!.Select(x => x.Id), forAdmin!.Select(x => x.Id));
        Assert.Equal(HttpStatusCode.BadRequest, tooShort.StatusCode);
    }

    [Fact]
    public async Task Product_UsedItems_CanShareName_NewProductsCannot()
    {
        // Arrange
        var admin = await _factory.GetAuthenticatedClientAsync();
        var name = $"Polovan {Guid.NewGuid():N}";
        var categories = await admin.GetFromJsonAsync<PageResult<ListProductCategoriesQueryDto>>("/ProductCategories?onlyEnabled=true");
        object Body(int condition) => new
        {
            Name = name, Sku = $"T-{Guid.NewGuid():N}", Price = 10m, CategoryId = categories!.Items[0].Id, IsEnabled = false,
            Condition = condition, ConditionGrade = condition == 2 ? 4 : (int?)null
        };

        // Act: two used items, then a new product, all with the same name
        var firstUsed = await admin.PostAsJsonAsync("/Products", Body(2));
        var secondUsed = await admin.PostAsJsonAsync("/Products", Body(2));
        var availableForNew = await admin.GetFromJsonAsync<CheckProductNameAvailabilityQueryDto>($"/Products/name-available?name={name}");
        var firstNew = await admin.PostAsJsonAsync("/Products", Body(1));
        var secondNew = await admin.PostAsJsonAsync("/Products", Body(1));

        // Act: a used item cannot become a second new product with this name
        var usedId = (await secondUsed.Content.ReadFromJsonAsync<Dictionary<string, int>>())!["id"];
        var editUsed = await admin.PutAsJsonAsync($"/Products/{usedId}", Body(2));
        var usedToNew = await admin.PutAsJsonAsync($"/Products/{usedId}", Body(1));

        // Assert
        Assert.Equal(HttpStatusCode.Created, firstUsed.StatusCode);
        Assert.Equal(HttpStatusCode.Created, secondUsed.StatusCode);
        Assert.True(availableForNew!.Available);
        Assert.Equal(HttpStatusCode.Created, firstNew.StatusCode);
        Assert.Equal(HttpStatusCode.Conflict, secondNew.StatusCode);
        Assert.True(editUsed.IsSuccessStatusCode);
        Assert.Equal(HttpStatusCode.Conflict, usedToNew.StatusCode);
    }

    [Fact]
    public async Task Put_Product_NameOfAnotherProduct_ShouldReturnConflict_ButOwnNameIsAllowed()
    {
        // Arrange
        var admin = await _factory.GetAuthenticatedClientAsync();
        var first = $"Prvi {Guid.NewGuid():N}";
        var second = $"Drugi {Guid.NewGuid():N}";
        await CreateProductAsync(admin, first, isEnabled: true);
        var secondId = await CreateProductAsync(admin, second, isEnabled: true);
        var categories = await admin.GetFromJsonAsync<PageResult<ListProductCategoriesQueryDto>>("/ProductCategories?onlyEnabled=true");
        object Body(string name) => new { Name = name, Sku = $"T-{name}", Price = 10m, StockQuantity = 5, CategoryId = categories!.Items[0].Id, IsEnabled = true };

        // Act
        var duplicate = await admin.PutAsJsonAsync($"/Products/{secondId}", Body(first.ToUpperInvariant()));
        var ownName = await admin.PutAsJsonAsync($"/Products/{secondId}", Body(second));

        // Assert
        Assert.Equal(HttpStatusCode.Conflict, duplicate.StatusCode);
        Assert.True(ownName.IsSuccessStatusCode);
    }

    [Fact]
    public async Task Post_ProductImage_IsServedAnonymously_AndDeleted()
    {
        // Arrange
        var admin = await _factory.GetAuthenticatedClientAsync();
        var anonymous = _factory.CreateClient();
        var id = await CreateProductAsync(admin, $"Image {Guid.NewGuid():N}", isEnabled: true);

        using var form = new MultipartFormDataContent();
        var file = new ByteArrayContent(OnePixelPng);
        file.Headers.ContentType = new MediaTypeHeaderValue("image/png");
        form.Add(file, "file", "pixel.png");

        // Act
        var uploadResponse = await admin.PostAsync($"/Products/{id}/images", form);
        uploadResponse.EnsureSuccessStatusCode();
        var upload = await uploadResponse.Content.ReadFromJsonAsync<CreateProductImageCommandDto>();
        var servedImage = await anonymous.GetAsync(upload!.ImageUrl);
        var deleteResponse = await admin.DeleteAsync($"/Products/{id}/images/{upload.Id}");
        var afterDelete = await anonymous.GetAsync(upload.ImageUrl);

        // Assert
        Assert.Equal(HttpStatusCode.Created, uploadResponse.StatusCode);
        Assert.StartsWith("/uploads/products/", upload.ImageUrl);
        Assert.EndsWith(".png", upload.ImageUrl);
        Assert.Equal(HttpStatusCode.OK, servedImage.StatusCode);
        Assert.Equal("image/png", servedImage.Content.Headers.ContentType?.MediaType);
        Assert.Equal(HttpStatusCode.NoContent, deleteResponse.StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, afterDelete.StatusCode);
    }

    [Fact]
    public async Task Post_ProductImage_WrongSignature_ShouldReturnFieldErrorOnFile()
    {
        // Arrange: a PNG declared as JPEG
        var admin = await _factory.GetAuthenticatedClientAsync();
        var id = await CreateProductAsync(admin, $"Fake {Guid.NewGuid():N}", isEnabled: true);

        using var form = new MultipartFormDataContent();
        var file = new ByteArrayContent(OnePixelPng);
        file.Headers.ContentType = new MediaTypeHeaderValue("image/jpeg");
        form.Add(file, "file", "pixel.jpg");

        // Act
        var response = await admin.PostAsync($"/Products/{id}/images", form);

        // Assert
        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        var error = await response.Content.ReadFromJsonAsync<ErrorDto>();
        Assert.Equal("file", Assert.Single(error!.Errors!).Field);
    }

    [Fact]
    public async Task Post_Product_DuplicateSkuInDifferentCase_ShouldReturnConflict()
    {
        // Arrange
        var admin = await _factory.GetAuthenticatedClientAsync();
        var categories = await admin.GetFromJsonAsync<PageResult<ListProductCategoriesQueryDto>>("/ProductCategories?onlyEnabled=true");
        var sku = $"dup-{Guid.NewGuid():N}";
        object Body(string name, string productSku) => new { Name = name, Sku = productSku, Price = 10m, CategoryId = categories!.Items[0].Id };
        var first = await admin.PostAsJsonAsync("/Products", Body($"Sku A {Guid.NewGuid():N}", sku));
        first.EnsureSuccessStatusCode();

        // Act
        var response = await admin.PostAsJsonAsync("/Products", Body($"Sku B {Guid.NewGuid():N}", sku.ToUpperInvariant()));

        // Assert
        Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);
        var error = await response.Content.ReadFromJsonAsync<ErrorDto>();
        Assert.Equal("Proizvod sa ovom šifrom (SKU) već postoji.", error!.Message);
    }

    [Theory]
    [InlineData(2, null)] // used product without a grade
    [InlineData(2, 6)]    // grade out of range
    [InlineData(1, 3)]    // new product with a grade
    public async Task Post_Product_InvalidConditionGrade_ShouldReturnFieldError(int condition, int? conditionGrade)
    {
        // Arrange
        var admin = await _factory.GetAuthenticatedClientAsync();
        var categories = await admin.GetFromJsonAsync<PageResult<ListProductCategoriesQueryDto>>("/ProductCategories?onlyEnabled=true");

        // Act
        var response = await admin.PostAsJsonAsync("/Products", new
        {
            Name = $"Grade {Guid.NewGuid():N}",
            Sku = $"T-{Guid.NewGuid():N}",
            Price = 10m,
            CategoryId = categories!.Items[0].Id,
            Condition = condition,
            ConditionGrade = conditionGrade
        });

        // Assert
        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        var error = await response.Content.ReadFromJsonAsync<ErrorDto>();
        Assert.Equal("conditionGrade", Assert.Single(error!.Errors!).Field, ignoreCase: true);
    }

    [Fact]
    public async Task Get_Products_FilterByCondition_ReturnsOnlyUsed()
    {
        // Arrange
        var admin = await _factory.GetAuthenticatedClientAsync();
        var categories = await admin.GetFromJsonAsync<PageResult<ListProductCategoriesQueryDto>>("/ProductCategories?onlyEnabled=true");
        var name = $"Used {Guid.NewGuid():N}";
        var create = await admin.PostAsJsonAsync("/Products", new
        {
            Name = name,
            Sku = $"T-{Guid.NewGuid():N}",
            Price = 10m,
            StockQuantity = 1,
            CategoryId = categories!.Items[0].Id,
            Condition = 2,
            ConditionGrade = 4,
            WarrantyMonths = 6
        });
        create.EnsureSuccessStatusCode();

        // Act
        var used = await admin.GetFromJsonAsync<PageResult<ListProductsQueryDto>>($"/Products?search={name}&condition=2");
        var onlyNew = await admin.GetFromJsonAsync<PageResult<ListProductsQueryDto>>($"/Products?search={name}&condition=1");

        // Assert
        var item = Assert.Single(used!.Items);
        Assert.Equal(ProductCondition.Used, item.Condition);
        Assert.Equal(4, item.ConditionGrade);
        Assert.Empty(onlyNew!.Items);
    }

    [Fact]
    public async Task Get_Products_FilterByPrice_ReturnsWhatTheCustomerPays()
    {
        // Arrange
        var visitor = _factory.CreateClient();

        // Act
        var all = await visitor.GetFromJsonAsync<PageResult<ListProductsQueryDto>>("/Products?paging.pageSize=100");
        var filtered = await visitor.GetFromJsonAsync<PageResult<ListProductsQueryDto>>("/Products?minPrice=150.50&maxPrice=1000&paging.pageSize=100");
        var wrongRange = await visitor.GetAsync("/Products?minPrice=500&maxPrice=100");

        // Assert
        var expected = all!.Items.Where(x => x.FinalPrice >= 150.50m && x.FinalPrice <= 1000m).Select(x => x.Id).ToList();
        Assert.NotEmpty(expected);
        Assert.Equal(expected, filtered!.Items.Select(x => x.Id));

        Assert.Equal(HttpStatusCode.BadRequest, wrongRange.StatusCode);
        var error = await wrongRange.Content.ReadFromJsonAsync<ErrorDto>();
        Assert.Equal("minPrice", Assert.Single(error!.Errors!).Field, ignoreCase: true);
    }
}
