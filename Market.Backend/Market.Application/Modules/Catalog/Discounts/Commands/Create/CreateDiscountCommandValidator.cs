namespace Market.Application.Modules.Catalog.Discounts.Commands.Create;

public sealed class CreateDiscountCommandValidator : AbstractValidator<CreateDiscountCommand>
{
    public CreateDiscountCommandValidator()
    {
        RuleFor(x => x.Name)
            .NotEmpty().WithMessage("Naziv popusta je obavezan.")
            .MaximumLength(DiscountEntity.Constraints.NameMaxLength)
            .WithMessage($"Naziv popusta može imati najviše {DiscountEntity.Constraints.NameMaxLength} znakova.");

        RuleFor(x => x.Percent)
            .InclusiveBetween(DiscountEntity.Constraints.PercentMin, DiscountEntity.Constraints.PercentMax)
            .WithMessage($"Popust mora biti između {DiscountEntity.Constraints.PercentMin}% i {DiscountEntity.Constraints.PercentMax}%.");

        // Both empty is allowed (the whole shop), both set is not.
        RuleFor(x => x.CategoryId)
            .Null().WithMessage("Popust može važiti za proizvod ili za kategoriju, ne za oboje.")
            .When(x => x.ProductId is not null);

        RuleFor(x => x.StartsAtUtc)
            .NotEmpty().WithMessage("Početak popusta je obavezan.");

        RuleFor(x => x.EndsAtUtc)
            .GreaterThan(x => x.StartsAtUtc).WithMessage("Kraj popusta mora biti nakon početka.")
            .When(x => x.EndsAtUtc is not null);
    }
}
