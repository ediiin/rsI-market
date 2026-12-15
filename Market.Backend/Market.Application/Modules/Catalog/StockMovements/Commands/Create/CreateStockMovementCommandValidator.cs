namespace Market.Application.Modules.Catalog.StockMovements.Commands.Create;

public sealed class CreateStockMovementCommandValidator : AbstractValidator<CreateStockMovementCommand>
{
    public CreateStockMovementCommandValidator()
    {
        // Only the request itself is checked here (no database access, see ValidationBehavior).
        // "Stock must not go below 0" needs the current stock, so the handler checks it (409).
        RuleFor(x => x.ProductId).GreaterThan(0);
        RuleFor(x => x.VariantId).GreaterThan(0).WithMessage("Id opcije mora biti pozitivan broj."); // null is skipped

        // Initial, Sale, SaleCancelled and Buyback are created by the system (product create, orders, buyback), never by hand.
        RuleFor(x => x.Type)
            .Must(t => t == StockMovementType.Restock || t == StockMovementType.Correction)
            .WithMessage("Ručno se može unijeti samo dopuna ili korekcija zalihe.");

        RuleFor(x => x.Quantity)
            .NotEqual(0).WithMessage("Količina ne može biti 0.");

        RuleFor(x => x.Quantity)
            .GreaterThan(0).WithMessage("Dopuna mora imati pozitivnu količinu.")
            .When(x => x.Type == StockMovementType.Restock);

        RuleFor(x => x.Note)
            .MaximumLength(StockMovementEntity.Constraints.NoteMaxLength)
                .WithMessage($"Napomena može imati najviše {StockMovementEntity.Constraints.NoteMaxLength} znakova.");

        // A correction changes stock without goods arriving, so the reason must be written down.
        RuleFor(x => x.Note)
            .NotEmpty().WithMessage("Razlog korekcije je obavezan.")
            .When(x => x.Type == StockMovementType.Correction);
    }
}
