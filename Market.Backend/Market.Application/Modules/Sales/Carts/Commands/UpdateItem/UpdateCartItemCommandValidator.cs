using Market.Domain.Entities.Sales;

namespace Market.Application.Modules.Sales.Carts.Commands.UpdateItem;

public sealed class UpdateCartItemCommandValidator : AbstractValidator<UpdateCartItemCommand>
{
    public UpdateCartItemCommandValidator()
    {
        RuleFor(x => x.Id).GreaterThan(0);

        RuleFor(x => x.Quantity)
            .InclusiveBetween(1, CartEntity.Constraints.MaxQuantityPerItem)
            .WithMessage($"Količina mora biti od 1 do {CartEntity.Constraints.MaxQuantityPerItem}.");

        RuleFor(x => x.IsSavedForLater)
            .NotNull().WithMessage("Morate navesti da li je stavka sačuvana za kasnije.");
    }
}
