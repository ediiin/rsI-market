namespace Market.Application.Modules.Catalog.Favorites.Queries.List;

/// <summary>
/// Favorites of the logged-in user. The user comes from the token, so there is no user id here.
/// </summary>
public sealed class ListFavoritesQuery : BasePagedQuery<ListFavoritesQueryDto>
{
}
