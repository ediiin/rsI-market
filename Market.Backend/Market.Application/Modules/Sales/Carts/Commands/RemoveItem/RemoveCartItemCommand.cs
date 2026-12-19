namespace Market.Application.Modules.Sales.Carts.Commands.RemoveItem;

public sealed class RemoveCartItemCommand : IRequest<Unit>
{
    public required int Id { get; init; }
}
