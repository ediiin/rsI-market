namespace Market.Application.Modules.Identity.UserAddresses.Commands.Create;

public sealed class CreateUserAddressCommand : IRequest<int>
{
    public required string Label { get; set; }
    public required string RecipientName { get; set; }
    public string? Phone { get; set; }
    public required string Street { get; set; }
    public required string City { get; set; }
    public required string PostalCode { get; set; }
    public required string Country { get; set; }

    /// <summary>
    /// Makes this the default address. The first address of a user always becomes the default.
    /// </summary>
    public bool IsDefault { get; set; }
}
