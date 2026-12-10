namespace Market.Application.Modules.Catalog.ProductImages.Commands.SetMain;

/// <summary>
/// Makes one image of the product its main image.
/// </summary>
public sealed class SetMainProductImageCommand : IRequest<Unit>
{
    /// <summary>
    /// Product identifier (from the route).
    /// </summary>
    public required int ProductId { get; set; }

    /// <summary>
    /// Image identifier (from the route).
    /// </summary>
    public required int ImageId { get; set; }
}
