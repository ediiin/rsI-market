namespace Market.Application.Modules.Catalog.ProductImages.Commands.Create;

/// <summary>
/// Adds one image to a product's gallery.
/// <para>
/// The file arrives in the controller as ASP.NET Core <c>IFormFile</c>, but the Application layer must not
/// depend on ASP.NET Core types. The controller therefore copies the file into this plain command
/// (bytes + declared content type). The request size is limited to <see cref="MaxRequestSizeBytes"/>,
/// so the copy is small, the validator can check the file signature and the handler can be unit tested without HTTP.
/// </para>
/// </summary>
public sealed class CreateProductImageCommand : IRequest<CreateProductImageCommandDto>
{
    /// <summary>
    /// Largest accepted image: 2 MB.
    /// </summary>
    public const int MaxFileSizeBytes = 2 * 1024 * 1024;

    /// <summary>
    /// Request size limit for the upload endpoint: the image plus multipart headers and boundaries.
    /// </summary>
    public const int MaxRequestSizeBytes = MaxFileSizeBytes + 64 * 1024;

    /// <summary>
    /// Product identifier (from the route).
    /// </summary>
    public int ProductId { get; set; }

    /// <summary>
    /// File content; empty when the client did not send a file.
    /// </summary>
    public byte[] Content { get; init; } = [];

    /// <summary>
    /// Content type declared by the client (e.g. "image/png"); it must match the file signature.
    /// </summary>
    public string ContentType { get; init; } = string.Empty;
}
