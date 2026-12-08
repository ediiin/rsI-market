namespace Market.Application.Modules.Identity.UserAddresses.Queries.GetById;

public sealed class GetUserAddressByIdQueryDto
{
    public required int Id { get; init; }
    public required string Label { get; init; }
    public required string RecipientName { get; init; }
    public string? Phone { get; init; }
    public required string Street { get; init; }
    public required string City { get; init; }
    public required string PostalCode { get; init; }
    public required string Country { get; init; }
    public required bool IsDefault { get; init; }
}
