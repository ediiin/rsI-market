using Market.Domain.Entities.Buyback;

namespace Market.Application.Modules.Buyback.BuybackRequests.Commands.Create;

public sealed class CreateBuybackRequestCommandValidator : AbstractValidator<CreateBuybackRequestCommand>
{
    public CreateBuybackRequestCommandValidator()
    {
        // Whether the category exists and is enabled is checked in the handler.
        RuleFor(x => x.ProductCategoryId)
            .GreaterThan(0).WithMessage("Kategorija je obavezna.");

        RuleFor(x => x.DeviceName)
            .NotEmpty().WithMessage("Naziv uređaja je obavezan.")
            .MaximumLength(BuybackRequestEntity.Constraints.DeviceNameMaxLength)
                .WithMessage($"Naziv uređaja može imati najviše {BuybackRequestEntity.Constraints.DeviceNameMaxLength} znakova.");

        RuleFor(x => x.Brand)
            .MaximumLength(BuybackRequestEntity.Constraints.BrandMaxLength)
                .WithMessage($"Brend može imati najviše {BuybackRequestEntity.Constraints.BrandMaxLength} znakova.");

        RuleFor(x => x.Description)
            .NotEmpty().WithMessage("Opis je obavezan.")
            .MaximumLength(BuybackRequestEntity.Constraints.DescriptionMaxLength)
                .WithMessage($"Opis može imati najviše {BuybackRequestEntity.Constraints.DescriptionMaxLength} znakova.");

        RuleFor(x => x.CustomerConditionGrade)
            .InclusiveBetween(BuybackRequestEntity.Constraints.ConditionGradeMin, BuybackRequestEntity.Constraints.ConditionGradeMax)
                .WithMessage($"Ocjena stanja mora biti između {BuybackRequestEntity.Constraints.ConditionGradeMin} i {BuybackRequestEntity.Constraints.ConditionGradeMax}.");

        RuleFor(x => x.ExpectedPrice)
            .GreaterThanOrEqualTo(0).WithMessage("Očekivana cijena ne može biti negativna.")
            .PrecisionScale(18, 2, ignoreTrailingZeros: true)
                .WithMessage("Očekivana cijena može imati najviše 2 decimale i 16 cifara prije zareza.");

        // Cascade Stop: only the first problem with the photos is reported.
        RuleFor(x => x.Photos)
            .Cascade(CascadeMode.Stop)
            .Must(photos => photos.Count >= BuybackPhotoEntity.Constraints.MinPhotosPerRequest
                         && photos.Count <= BuybackPhotoEntity.Constraints.MaxPhotosPerRequest)
                .WithMessage($"Potrebno je od {BuybackPhotoEntity.Constraints.MinPhotosPerRequest} do {BuybackPhotoEntity.Constraints.MaxPhotosPerRequest} slika.")
            .Must(photos => photos.All(p => p.Content.Length <= CreateBuybackRequestCommand.MaxPhotoSizeBytes))
                .WithMessage("Svaka slika može imati najviše 2 MB.")
            // DetectContentType reads the first bytes of the file; the declared type must be the same.
            // It returns null when the file is not a JPEG, PNG or WEBP image.
            .Must(photos => photos.All(p => ImageFileSignature.DetectContentType(p.Content) == p.ContentType.ToLowerInvariant()))
                .WithMessage("Sve slike moraju biti ispravne JPEG, PNG ili WEBP slike.");
    }
}
