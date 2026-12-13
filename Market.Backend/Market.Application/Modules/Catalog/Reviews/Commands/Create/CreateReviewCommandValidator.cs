namespace Market.Application.Modules.Catalog.Reviews.Commands.Create;

public sealed class CreateReviewCommandValidator : AbstractValidator<CreateReviewCommand>
{
    public CreateReviewCommandValidator()
    {
        RuleFor(x => x.ProductId)
            .GreaterThan(0).WithMessage("Proizvod je obavezan.");

        RuleFor(x => x.Rating)
            .InclusiveBetween(ReviewEntity.Constraints.RatingMin, ReviewEntity.Constraints.RatingMax)
            .WithMessage($"Ocjena mora biti između {ReviewEntity.Constraints.RatingMin} i {ReviewEntity.Constraints.RatingMax}.");

        RuleFor(x => x.Comment)
            .MaximumLength(ReviewEntity.Constraints.CommentMaxLength)
            .WithMessage($"Komentar može imati najviše {ReviewEntity.Constraints.CommentMaxLength} znakova.");
    }
}
