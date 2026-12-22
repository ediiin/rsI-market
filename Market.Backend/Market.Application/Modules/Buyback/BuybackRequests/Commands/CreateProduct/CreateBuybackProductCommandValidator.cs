using Market.Application.Modules.Catalog.ProductImages.Commands.Create;

namespace Market.Application.Modules.Buyback.BuybackRequests.Commands.CreateProduct;

public sealed class CreateBuybackProductCommandValidator : AbstractValidator<CreateBuybackProductCommand>
{
    public CreateBuybackProductCommandValidator()
    {
        RuleFor(x => x.Id).GreaterThan(0);

        RuleFor(x => x.Name)
            .NotEmpty().WithMessage("Naziv je obavezan.")
            .MaximumLength(ProductEntity.Constraints.NameMaxLength)
                .WithMessage($"Naziv može imati najviše {ProductEntity.Constraints.NameMaxLength} znakova.");

        // A missing price arrives as 0, so this rule also makes the price required.
        RuleFor(x => x.Price)
            .GreaterThan(0).WithMessage("Prodajna cijena je obavezna i mora biti veća od 0.")
            .PrecisionScale(18, 2, ignoreTrailingZeros: true)
                .WithMessage("Prodajna cijena može imati najviše 2 decimale i 16 cifara prije zareza.");

        RuleFor(x => x.Description)
            .MaximumLength(ProductEntity.Constraints.DescriptionMaxLength)
                .WithMessage($"Opis može imati najviše {ProductEntity.Constraints.DescriptionMaxLength} znakova.");

        RuleFor(x => x.WarrantyMonths)
            .InclusiveBetween(0, ProductEntity.Constraints.WarrantyMonthsMax)
                .WithMessage($"Garancija mora biti između 0 i {ProductEntity.Constraints.WarrantyMonthsMax} mjeseci.");

        // Cascade Stop: only the first problem with the photos is reported.
        RuleFor(x => x.Photos)
            .Cascade(CascadeMode.Stop)
            .Must(photos => photos.Count >= 1 && photos.Count <= ProductImageEntity.Constraints.MaxImagesPerProduct)
                .WithMessage($"Potrebno je od 1 do {ProductImageEntity.Constraints.MaxImagesPerProduct} slika.")
            .Must(photos => photos.All(p => p.Content.Length <= CreateProductImageCommand.MaxFileSizeBytes))
                .WithMessage("Svaka slika može imati najviše 2 MB.")
            // DetectContentType reads the first bytes of the file; the declared type must be the same.
            // It returns null when the file is not a JPEG, PNG or WEBP image.
            .Must(photos => photos.All(p => ImageFileSignature.DetectContentType(p.Content) == p.ContentType.ToLowerInvariant()))
                .WithMessage("Sve slike moraju biti ispravne JPEG, PNG ili WEBP slike.");
    }
}
