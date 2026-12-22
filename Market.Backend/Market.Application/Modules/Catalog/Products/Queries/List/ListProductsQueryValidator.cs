namespace Market.Application.Modules.Catalog.Products.Queries.List;

public sealed class ListProductsQueryValidator : AbstractValidator<ListProductsQuery>
{
    public ListProductsQueryValidator()
    {
        RuleFor(x => x.Search)
            .MaximumLength(ListProductsQuery.SearchMaxLength).WithMessage($"Pretraga može imati najviše {ListProductsQuery.SearchMaxLength} znakova.");

        // The attribute filter needs both parts: "Boja" without a value (or only "Crna") means nothing.
        RuleFor(x => x.AttributeValue)
            .NotEmpty().WithMessage("Uz naziv atributa pošaljite i vrijednost.")
            .When(x => !string.IsNullOrWhiteSpace(x.AttributeName));

        RuleFor(x => x.AttributeName)
            .NotEmpty().WithMessage("Uz vrijednost atributa pošaljite i naziv.")
            .When(x => !string.IsNullOrWhiteSpace(x.AttributeValue));
    }
}
