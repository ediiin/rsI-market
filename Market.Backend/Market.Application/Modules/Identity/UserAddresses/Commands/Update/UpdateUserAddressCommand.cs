namespace Market.Application.Modules.Identity.UserAddresses.Commands.Update;

public sealed class UpdateUserAddressCommand : IRequest<Unit>
{
    [JsonIgnore]
    public int Id { get; set; }

    public required string Label { get; set; }
    public required string RecipientName { get; set; }
    public string? Phone { get; set; }
    public required string Street { get; set; }
    public required string City { get; set; }
    public required string PostalCode { get; set; }
    public required string Country { get; set; }

    /// <summary>
    /// true makes this the default address. The current default cannot be switched off here:
    /// another address has to be made default instead (409 userAddress.default.cannotUnset).
    /// </summary>
    public bool IsDefault { get; set; }
}
