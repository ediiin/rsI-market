using Market.Application.Common;
using Market.Application.Modules.Auth.Commands.Register;
using Market.Application.Modules.Identity.UserAddresses.Queries.GetById;
using Market.Application.Modules.Identity.UserAddresses.Queries.List;
using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;

namespace Market.Tests.UserAddressTests.IntegrationTests;

[Collection(IntegrationTestCollection.Name)]
public class UserAddressIntegrationTests
{
    private readonly CustomWebApplicationFactory<Program> _factory;

    public UserAddressIntegrationTests(CustomWebApplicationFactory<Program> factory)
    {
        _factory = factory;
    }

    /// <summary>
    /// Registers a fresh customer, so every test starts with a user that has no addresses.
    /// </summary>
    private async Task<HttpClient> NewCustomerClientAsync()
    {
        var client = _factory.CreateClient();
        var response = await client.PostAsJsonAsync("api/auth/register", new
        {
            Firstname = "Test",
            Lastname = "Kupac",
            Email = $"address-{Guid.NewGuid():N}@test.local",
            Password = "Customer123!"
        });
        response.EnsureSuccessStatusCode();

        var tokens = await response.Content.ReadFromJsonAsync<RegisterCommandDto>();
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", tokens!.AccessToken);
        return client;
    }

    private static object AddressBody(string label, bool isDefault = false) => new
    {
        Label = label,
        RecipientName = "Test Kupac",
        Phone = "+387 61 123 456",
        Street = "Maršala Tita 1",
        City = "Sarajevo",
        PostalCode = "71000",
        Country = "Bosna i Hercegovina",
        IsDefault = isDefault
    };

    private static async Task<int> CreateAsync(HttpClient client, string label, bool isDefault = false)
    {
        var response = await client.PostAsJsonAsync("/UserAddresses", AddressBody(label, isDefault));
        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        return (await response.Content.ReadFromJsonAsync<Dictionary<string, int>>())!["id"];
    }

    private static async Task<List<ListUserAddressesQueryDto>> ListAsync(HttpClient client) =>
        (await client.GetFromJsonAsync<PageResult<ListUserAddressesQueryDto>>("/UserAddresses"))!.Items.ToList();

    [Fact]
    public async Task Post_FirstAddress_BecomesDefault()
    {
        // Arrange
        var client = await NewCustomerClientAsync();

        // Act
        var id = await CreateAsync(client, "Kuća");
        var address = await client.GetFromJsonAsync<GetUserAddressByIdQueryDto>($"/UserAddresses/{id}");

        // Assert
        Assert.True(address!.IsDefault);
        Assert.Equal("Kuća", address.Label);
    }

    [Fact]
    public async Task Post_NewDefault_ClearsPreviousDefault()
    {
        // Arrange
        var client = await NewCustomerClientAsync();
        var first = await CreateAsync(client, "Kuća");

        // Act
        var second = await CreateAsync(client, "Posao", isDefault: true);
        var items = await ListAsync(client);

        // Assert: exactly one default, and it is listed first
        Assert.Equal(2, items.Count);
        Assert.Equal(second, items[0].Id);
        Assert.True(items[0].IsDefault);
        Assert.False(items.Single(x => x.Id == first).IsDefault);
    }

    [Fact]
    public async Task Put_SetDefault_SwitchesDefault()
    {
        // Arrange
        var client = await NewCustomerClientAsync();
        var first = await CreateAsync(client, "Kuća");
        var second = await CreateAsync(client, "Posao");

        // Act
        var response = await client.PutAsync($"/UserAddresses/{second}/set-default", null);
        var items = await ListAsync(client);

        // Assert
        Assert.Equal(HttpStatusCode.NoContent, response.StatusCode);
        Assert.True(items.Single(x => x.Id == second).IsDefault);
        Assert.False(items.Single(x => x.Id == first).IsDefault);
    }

    [Fact]
    public async Task Put_UnsetCurrentDefault_ShouldReturnConflict()
    {
        // Arrange
        var client = await NewCustomerClientAsync();
        var id = await CreateAsync(client, "Kuća");

        // Act
        var response = await client.PutAsJsonAsync($"/UserAddresses/{id}", AddressBody("Kuća", isDefault: false));

        // Assert
        Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);
    }

    [Fact]
    public async Task Put_Update_ChangesFields()
    {
        // Arrange
        var client = await NewCustomerClientAsync();
        var id = await CreateAsync(client, "Kuća");

        // Act
        var response = await client.PutAsJsonAsync($"/UserAddresses/{id}", AddressBody("  Vikendica  ", isDefault: true));
        var address = await client.GetFromJsonAsync<GetUserAddressByIdQueryDto>($"/UserAddresses/{id}");

        // Assert
        Assert.Equal(HttpStatusCode.NoContent, response.StatusCode);
        Assert.Equal("Vikendica", address!.Label);
    }

    [Fact]
    public async Task Delete_DefaultAddress_PromotesRemainingAddress()
    {
        // Arrange
        var client = await NewCustomerClientAsync();
        var first = await CreateAsync(client, "Kuća");
        var second = await CreateAsync(client, "Posao");

        // Act
        var response = await client.DeleteAsync($"/UserAddresses/{first}");
        var items = await ListAsync(client);

        // Assert
        Assert.Equal(HttpStatusCode.NoContent, response.StatusCode);
        var remaining = Assert.Single(items);
        Assert.Equal(second, remaining.Id);
        Assert.True(remaining.IsDefault);
    }

    [Fact]
    public async Task Get_AddressOfAnotherUser_ShouldReturnNotFound()
    {
        // Arrange
        var owner = await NewCustomerClientAsync();
        var other = await NewCustomerClientAsync();
        var id = await CreateAsync(owner, "Kuća");

        // Act
        var get = await other.GetAsync($"/UserAddresses/{id}");
        var delete = await other.DeleteAsync($"/UserAddresses/{id}");

        // Assert
        Assert.Equal(HttpStatusCode.NotFound, get.StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, delete.StatusCode);
    }

    [Fact]
    public async Task Post_MissingRequiredFields_ShouldReturnBadRequest()
    {
        // Arrange
        var client = await NewCustomerClientAsync();

        // Act
        var response = await client.PostAsJsonAsync("/UserAddresses", new
        {
            Label = "",
            RecipientName = "Test",
            Street = "",
            City = "Sarajevo",
            PostalCode = "71000",
            Country = "BiH"
        });

        // Assert
        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [Fact]
    public async Task Post_OverLimit_ShouldReturnConflict()
    {
        // Arrange
        var client = await NewCustomerClientAsync();
        for (var i = 0; i < UserAddressEntityMax; i++)
            await CreateAsync(client, $"Adresa {i}");

        // Act
        var response = await client.PostAsJsonAsync("/UserAddresses", AddressBody("Previše"));

        // Assert
        Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);
    }

    [Fact]
    public async Task Get_Anonymous_ShouldReturnUnauthorized()
    {
        var response = await _factory.CreateClient().GetAsync("/UserAddresses");
        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    private const int UserAddressEntityMax = Market.Domain.Entities.Identity.UserAddressEntity.Constraints.MaxAddressesPerUser;
}
