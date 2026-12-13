namespace Market.Application.Modules.Catalog.Reviews.Commands.Create;

/// <summary>
/// Creates a review of a product that the logged-in customer has bought. Returns its id.
/// </summary>
public sealed class CreateReviewCommand : IRequest<int>
{
    public int ProductId { get; set; }
    public int Rating { get; set; }
    public string? Comment { get; set; }
}
