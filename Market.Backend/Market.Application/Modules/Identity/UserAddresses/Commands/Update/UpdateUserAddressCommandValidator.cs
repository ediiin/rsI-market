namespace Market.Application.Modules.Identity.UserAddresses.Commands.Update;

public sealed class UpdateUserAddressCommandValidator : AbstractValidator<UpdateUserAddressCommand>
{
    public UpdateUserAddressCommandValidator()
    {
        RuleFor(x => x.Id).GreaterThan(0).WithMessage("Id mora biti pozitivan broj.");

        RuleFor(x => x.Label)
            .NotEmpty().WithMessage("Naziv adrese je obavezan.")
            .MaximumLength(UserAddressEntity.Constraints.LabelMaxLength)
            .WithMessage($"Naziv adrese može imati najviše {UserAddressEntity.Constraints.LabelMaxLength} znakova.");

        RuleFor(x => x.RecipientName)
            .NotEmpty().WithMessage("Ime primaoca je obavezno.")
            .MaximumLength(UserAddressEntity.Constraints.RecipientNameMaxLength)
            .WithMessage($"Ime primaoca može imati najviše {UserAddressEntity.Constraints.RecipientNameMaxLength} znakova.");

        RuleFor(x => x.Phone)
            .MaximumLength(UserAddressEntity.Constraints.PhoneMaxLength)
            .WithMessage($"Telefon može imati najviše {UserAddressEntity.Constraints.PhoneMaxLength} znakova.");

        RuleFor(x => x.Street)
            .NotEmpty().WithMessage("Ulica je obavezna.")
            .MaximumLength(UserAddressEntity.Constraints.StreetMaxLength)
            .WithMessage($"Ulica može imati najviše {UserAddressEntity.Constraints.StreetMaxLength} znakova.");

        RuleFor(x => x.City)
            .NotEmpty().WithMessage("Grad je obavezan.")
            .MaximumLength(UserAddressEntity.Constraints.CityMaxLength)
            .WithMessage($"Grad može imati najviše {UserAddressEntity.Constraints.CityMaxLength} znakova.");

        RuleFor(x => x.PostalCode)
            .NotEmpty().WithMessage("Poštanski broj je obavezan.")
            .MaximumLength(UserAddressEntity.Constraints.PostalCodeMaxLength)
            .WithMessage($"Poštanski broj može imati najviše {UserAddressEntity.Constraints.PostalCodeMaxLength} znakova.");

        RuleFor(x => x.Country)
            .NotEmpty().WithMessage("Država je obavezna.")
            .MaximumLength(UserAddressEntity.Constraints.CountryMaxLength)
            .WithMessage($"Država može imati najviše {UserAddressEntity.Constraints.CountryMaxLength} znakova.");
    }
}
