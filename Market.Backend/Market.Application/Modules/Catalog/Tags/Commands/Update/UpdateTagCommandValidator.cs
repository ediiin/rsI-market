namespace Market.Application.Modules.Catalog.Tags.Commands.Update;

public sealed class UpdateTagCommandValidator : AbstractValidator<UpdateTagCommand>
{
    public UpdateTagCommandValidator()
    {
        // Only the request itself is checked here; a duplicate name needs the database, so the handler checks it.
        RuleFor(x => x.Name)
            .NotEmpty().WithMessage("Naziv taga je obavezan.")
            .MaximumLength(TagEntity.Constraints.NameMaxLength)
            .WithMessage($"Naziv taga može imati najviše {TagEntity.Constraints.NameMaxLength} znakova.");
    }
}
