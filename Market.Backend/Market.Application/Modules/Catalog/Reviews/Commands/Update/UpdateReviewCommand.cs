namespace Market.Application.Modules.Catalog.Reviews.Commands.Update;

/// <summary>
/// Changes the rating and comment of the caller's own review. The product cannot be changed.
/// </summary>
public sealed class UpdateReviewCommand : IRequest<Unit>
{
    [JsonIgnore]
    public int Id { get; set; }
    public int Rating { get; set; }
    public string? Comment { get; set; }
}
