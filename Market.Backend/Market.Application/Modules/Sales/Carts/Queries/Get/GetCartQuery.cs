namespace Market.Application.Modules.Sales.Carts.Queries.Get;

/// <summary>
/// Cart of the logged-in user. A user without a cart gets an empty one.
/// </summary>
public sealed class GetCartQuery : IRequest<GetCartQueryDto>
{
}
