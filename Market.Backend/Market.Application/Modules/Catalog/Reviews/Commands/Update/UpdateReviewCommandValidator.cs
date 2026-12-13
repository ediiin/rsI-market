namespace Market.Application.Modules.Catalog.Reviews.Commands.Update;

public sealed class UpdateReviewCommandValidator : AbstractValidator<UpdateReviewCommand>
{
    public UpdateReviewCommandValidator()
    {
        RuleFor(x => x.Rating)
            .InclusiveBetween(ReviewEntity.Constraints.RatingMin, ReviewEntity.Constraints.RatingMax)
            .WithMessage($"Ocjena mora biti između {ReviewEntity.Constraints.RatingMin} i {ReviewEntity.Constraints.RatingMax}.");

        RuleFor(x => x.Comment)
            .MaximumLength(ReviewEntity.Constraints.CommentMaxLength)
            .WithMessage($"Komentar može imati najviše {ReviewEntity.Constraints.CommentMaxLength} znakova.");
    }
}
