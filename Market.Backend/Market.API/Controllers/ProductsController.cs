using Market.Application.Modules.Catalog.ProductImages.Commands.Create;
using Market.Application.Modules.Catalog.ProductImages.Commands.Delete;
using Market.Application.Modules.Catalog.ProductImages.Commands.SetMain;
using Market.Application.Modules.Catalog.Products.Commands.Create;
using Market.Application.Modules.Catalog.Products.Commands.Delete;
using Market.Application.Modules.Catalog.Products.Commands.Update;
using Market.Application.Modules.Catalog.Products.Queries.GetById;
using Market.Application.Modules.Catalog.Products.Queries.List;
using Market.Application.Modules.Catalog.Products.Queries.NameAvailability;
using Market.Application.Modules.Catalog.Products.Queries.Suggestions;
using Market.Application.Modules.Catalog.ProductSpecifications.Commands.Create;
using Market.Application.Modules.Catalog.ProductSpecifications.Commands.Delete;
using Market.Application.Modules.Catalog.ProductSpecifications.Commands.Update;
using Market.Application.Modules.Catalog.ProductTags.Commands.Create;
using Market.Application.Modules.Catalog.ProductTags.Commands.Delete;
using Market.Application.Modules.Catalog.ProductVariantAttributes.Commands.Create;
using Market.Application.Modules.Catalog.ProductVariantAttributes.Commands.Delete;
using Market.Application.Modules.Catalog.ProductVariantAttributes.Commands.Update;
using Market.Application.Modules.Catalog.ProductVariantAttributes.Queries.List;
using Market.Application.Modules.Catalog.ProductVariants.Commands.Create;
using Market.Application.Modules.Catalog.ProductVariants.Commands.Delete;
using Market.Application.Modules.Catalog.ProductVariants.Commands.Update;
using Market.Application.Modules.Catalog.StockMovements.Commands.Create;
using Market.Application.Modules.Catalog.StockMovements.Queries.List;
using Market.Shared.Constants;

namespace Market.API.Controllers;

[ApiController]
[Route("[controller]")]
public class ProductsController(ISender sender) : ControllerBase
{
    [HttpPost]
    [Authorize(Policy = PolicyNames.Admin)]
    public async Task<ActionResult<int>> Create(CreateProductCommand command, CancellationToken ct)
    {
        int id = await sender.Send(command, ct);

        return CreatedAtAction(nameof(GetById), new { id }, new { id });
    }

    [HttpPut("{id:int}")]
    [Authorize(Policy = PolicyNames.Admin)]
    public async Task Update(int id, UpdateProductCommand command, CancellationToken ct)
    {
        // ID from the route takes precedence
        command.Id = id;
        await sender.Send(command, ct);
        // no return -> 204 No Content
    }

    [HttpDelete("{id:int}")]
    [Authorize(Policy = PolicyNames.Admin)]
    public async Task Delete(int id, CancellationToken ct)
    {
        await sender.Send(new DeleteProductCommand { Id = id }, ct);
        // no return -> 204 No Content
    }

    // Public catalog: anonymous visitors can browse products (public "search products" page).
    // Disabled products (and products in disabled categories) are visible only to the administrator.
    [HttpGet("{id:int}")]
    [AllowAnonymous]
    public async Task<GetProductByIdQueryDto> GetById(int id, CancellationToken ct)
    {
        var product = await sender.Send(new GetProductByIdQuery { Id = id }, ct);
        return product; // if NotFoundException -> 404 via middleware
    }

    // Public catalog: anonymous visitors can browse products (public "search products" page).
    // Disabled products (and products in disabled categories) are listed only for the administrator.
    [HttpGet]
    [AllowAnonymous]
    public async Task<PageResult<ListProductsQueryDto>> List([FromQuery] ListProductsQuery query, CancellationToken ct)
    {
        var result = await sender.Send(query, ct);
        return result;
    }

    /// <summary>
    /// Option attributes that exist in the shop (e.g. Boja = Crna), each pair once. The client offers them
    /// as filters for <c>GET /Products?attributeName=...&amp;attributeValue=...</c>.
    /// </summary>
    /// <summary>
    /// At most 8 products whose name contains the typed text, for the list under the search box.
    /// </summary>
    [HttpGet("suggestions")]
    [AllowAnonymous]
    public async Task<List<ListProductSuggestionsQueryDto>> Suggestions([FromQuery] ListProductSuggestionsQuery query, CancellationToken ct)
    {
        return await sender.Send(query, ct);
    }

    [HttpGet("variant-attributes")]
    [AllowAnonymous]
    public async Task<PageResult<ListProductVariantAttributesQueryDto>> ListVariantAttributes(
        [FromQuery] ListProductVariantAttributesQuery query, CancellationToken ct)
    {
        var result = await sender.Send(query, ct);
        return result;
    }

    /// <summary>
    /// Is the product name still free? <c>GET /Products/name-available?name=...&amp;excludeId=5</c>
    /// (excludeId = the product being edited). Create/Update check the same rule again.
    /// </summary>
    [HttpGet("name-available")]
    [Authorize(Policy = PolicyNames.Admin)]
    public async Task<CheckProductNameAvailabilityQueryDto> NameAvailable([FromQuery] CheckProductNameAvailabilityQuery query, CancellationToken ct)
    {
        var result = await sender.Send(query, ct);
        return result;
    }

    /// <summary>
    /// Adds an image to the product's gallery: <c>multipart/form-data</c> with the field <c>file</c>
    /// (JPEG, PNG or WEBP, at most 2 MB). The first image becomes the main image. Returns 201 with the image.
    /// </summary>
    [HttpPost("{id:int}/images")]
    [Authorize(Policy = PolicyNames.Admin)]
    [RequestSizeLimit(CreateProductImageCommand.MaxRequestSizeBytes)]
    [RequestFormLimits(MultipartBodyLengthLimit = CreateProductImageCommand.MaxRequestSizeBytes)]
    public async Task<ActionResult<CreateProductImageCommandDto>> CreateImage(int id, IFormFile? file, CancellationToken ct)
    {
        // IFormFile stays in the API layer: the command gets plain bytes and the declared content type.
        // A missing file becomes empty content, so the validator returns the usual field error on "file".
        var command = new CreateProductImageCommand
        {
            ProductId = id,
            Content = file is null ? [] : await ReadAllBytesAsync(file, ct),
            ContentType = file?.ContentType ?? string.Empty
        };

        var result = await sender.Send(command, ct);

        // A single image has no GET endpoint, so Location points to the product (it lists its images).
        return CreatedAtAction(nameof(GetById), new { id }, result);
    }

    /// <summary>
    /// Makes the image the product's main image.
    /// </summary>
    [HttpPut("{id:int}/images/{imageId:int}/main")]
    [Authorize(Policy = PolicyNames.Admin)]
    public async Task SetMainImage(int id, int imageId, CancellationToken ct)
    {
        await sender.Send(new SetMainProductImageCommand { ProductId = id, ImageId = imageId }, ct);
        // no return -> 204 No Content
    }

    [HttpDelete("{id:int}/images/{imageId:int}")]
    [Authorize(Policy = PolicyNames.Admin)]
    public async Task DeleteImage(int id, int imageId, CancellationToken ct)
    {
        await sender.Send(new DeleteProductImageCommand { ProductId = id, ImageId = imageId }, ct);
        // no return -> 204 No Content
    }

    /// <summary>
    /// Adds a specification (name/value) to the product. Returns 201 with the specification id.
    /// </summary>
    [HttpPost("{id:int}/specifications")]
    [Authorize(Policy = PolicyNames.Admin)]
    public async Task<ActionResult<int>> CreateSpecification(int id, CreateProductSpecificationCommand command, CancellationToken ct)
    {
        // ID from the route takes precedence
        command.ProductId = id;
        int specificationId = await sender.Send(command, ct);

        // A single specification has no GET endpoint, so Location points to the product.
        return CreatedAtAction(nameof(GetById), new { id }, new { id = specificationId });
    }

    /// <summary>
    /// Changes the name and value of one specification of the product.
    /// </summary>
    [HttpPut("{id:int}/specifications/{specId:int}")]
    [Authorize(Policy = PolicyNames.Admin)]
    public async Task UpdateSpecification(int id, int specId, UpdateProductSpecificationCommand command, CancellationToken ct)
    {
        // IDs from the route take precedence
        command.ProductId = id;
        command.Id = specId;
        await sender.Send(command, ct);
        // no return -> 204 No Content
    }

    [HttpDelete("{id:int}/specifications/{specId:int}")]
    [Authorize(Policy = PolicyNames.Admin)]
    public async Task DeleteSpecification(int id, int specId, CancellationToken ct)
    {
        await sender.Send(new DeleteProductSpecificationCommand { Id = specId, ProductId = id }, ct);
        // no return -> 204 No Content
    }

    /// <summary>
    /// Adds an option (e.g. "256 GB") to the product. Returns 201 with the option id.
    /// </summary>
    [HttpPost("{id:int}/variants")]
    [Authorize(Policy = PolicyNames.Admin)]
    public async Task<ActionResult<int>> CreateVariant(int id, CreateProductVariantCommand command, CancellationToken ct)
    {
        // ID from the route takes precedence
        command.ProductId = id;
        int variantId = await sender.Send(command, ct);

        // A single option has no GET endpoint, so Location points to the product.
        return CreatedAtAction(nameof(GetById), new { id }, new { id = variantId });
    }

    /// <summary>
    /// Changes one option of the product.
    /// </summary>
    [HttpPut("{id:int}/variants/{variantId:int}")]
    [Authorize(Policy = PolicyNames.Admin)]
    public async Task UpdateVariant(int id, int variantId, UpdateProductVariantCommand command, CancellationToken ct)
    {
        // IDs from the route take precedence
        command.ProductId = id;
        command.Id = variantId;
        await sender.Send(command, ct);
        // no return -> 204 No Content
    }

    [HttpDelete("{id:int}/variants/{variantId:int}")]
    [Authorize(Policy = PolicyNames.Admin)]
    public async Task DeleteVariant(int id, int variantId, CancellationToken ct)
    {
        await sender.Send(new DeleteProductVariantCommand { Id = variantId, ProductId = id }, ct);
        // no return -> 204 No Content
    }

    /// <summary>
    /// Adds an attribute (e.g. Boja = Crna) to one option of the product. Returns 201 with the attribute id.
    /// </summary>
    [HttpPost("{id:int}/variants/{variantId:int}/attributes")]
    [Authorize(Policy = PolicyNames.Admin)]
    public async Task<ActionResult<int>> CreateVariantAttribute(
        int id, int variantId, CreateProductVariantAttributeCommand command, CancellationToken ct)
    {
        // IDs from the route take precedence
        command.ProductId = id;
        command.VariantId = variantId;
        int attributeId = await sender.Send(command, ct);

        // A single attribute has no GET endpoint, so Location points to the product.
        return CreatedAtAction(nameof(GetById), new { id }, new { id = attributeId });
    }

    /// <summary>
    /// Changes one attribute of a product option.
    /// </summary>
    [HttpPut("{id:int}/variants/{variantId:int}/attributes/{attributeId:int}")]
    [Authorize(Policy = PolicyNames.Admin)]
    public async Task UpdateVariantAttribute(
        int id, int variantId, int attributeId, UpdateProductVariantAttributeCommand command, CancellationToken ct)
    {
        // IDs from the route take precedence
        command.ProductId = id;
        command.VariantId = variantId;
        command.Id = attributeId;
        await sender.Send(command, ct);
        // no return -> 204 No Content
    }

    [HttpDelete("{id:int}/variants/{variantId:int}/attributes/{attributeId:int}")]
    [Authorize(Policy = PolicyNames.Admin)]
    public async Task DeleteVariantAttribute(int id, int variantId, int attributeId, CancellationToken ct)
    {
        await sender.Send(new DeleteProductVariantAttributeCommand { Id = attributeId, VariantId = variantId, ProductId = id }, ct);
        // no return -> 204 No Content
    }

    /// <summary>
    /// Adds an existing tag to the product. The client already knows both ids, so there is no body and no result.
    /// </summary>
    [HttpPost("{id:int}/tags/{tagId:int}")]
    [Authorize(Policy = PolicyNames.Admin)]
    public async Task CreateTag(int id, int tagId, CancellationToken ct)
    {
        await sender.Send(new CreateProductTagCommand { ProductId = id, TagId = tagId }, ct);
        // no return -> 204 No Content
    }

    /// <summary>
    /// Removes the tag from the product. The tag itself stays.
    /// </summary>
    [HttpDelete("{id:int}/tags/{tagId:int}")]
    [Authorize(Policy = PolicyNames.Admin)]
    public async Task DeleteTag(int id, int tagId, CancellationToken ct)
    {
        await sender.Send(new DeleteProductTagCommand { ProductId = id, TagId = tagId }, ct);
        // no return -> 204 No Content
    }

    /// <summary>
    /// Stock history of the product, newest first (staff only).
    /// </summary>
    [HttpGet("{id:int}/stock-movements")]
    [Authorize(Policy = PolicyNames.Employee)]
    public async Task<PageResult<ListStockMovementsQueryDto>> ListStockMovements(int id, [FromQuery] ListStockMovementsQuery query, CancellationToken ct)
    {
        // ID from the route takes precedence
        query.ProductId = id;
        return await sender.Send(query, ct);
    }

    /// <summary>
    /// Manual stock change: restock or correction (staff only). Returns 201 with the movement id.
    /// </summary>
    [HttpPost("{id:int}/stock-movements")]
    [Authorize(Policy = PolicyNames.Employee)]
    public async Task<ActionResult<int>> CreateStockMovement(int id, CreateStockMovementCommand command, CancellationToken ct)
    {
        command.ProductId = id;
        int movementId = await sender.Send(command, ct);

        // A single movement has no GET endpoint, so Location points to the product's stock history.
        return CreatedAtAction(nameof(ListStockMovements), new { id }, new { id = movementId });
    }

    private static async Task<byte[]> ReadAllBytesAsync(IFormFile file, CancellationToken ct)
    {
        using var buffer = new MemoryStream();
        await file.CopyToAsync(buffer, ct);
        return buffer.ToArray();
    }
}
