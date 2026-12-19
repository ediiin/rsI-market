using Market.Domain.Entities.Sales;

namespace Market.Application.Modules.Sales.Carts.Commands.AddItem;

public sealed class AddCartItemCommandValidator : AbstractValidator<AddCartItemCommand>
{
    public AddCartItemCommandValidator()
    {
        RuleFor(x => x.ProductId)
            .GreaterThan(0).WithMessage("Proizvod je obavezan.");

        // Null is allowed here; whether the product has options is checked in the handler.
        RuleFor(x => x.VariantId)
            .GreaterThan(0).WithMessage("Opcija nije ispravna.");

        RuleFor(x => x.Quantity)
            .InclusiveBetween(1, CartEntity.Constraints.MaxQuantityPerItem)
            .WithMessage($"Količina mora biti od 1 do {CartEntity.Constraints.MaxQuantityPerItem}.");
    }
}
