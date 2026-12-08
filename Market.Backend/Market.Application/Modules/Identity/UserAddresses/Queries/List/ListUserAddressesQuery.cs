namespace Market.Application.Modules.Identity.UserAddresses.Queries.List;

/// <summary>
/// Addresses of the logged-in user. Search matches label, recipient, street and city.
/// </summary>
public sealed class ListUserAddressesQuery : BasePagedQuery<ListUserAddressesQueryDto>
{
    public string? Search { get; init; }
}
