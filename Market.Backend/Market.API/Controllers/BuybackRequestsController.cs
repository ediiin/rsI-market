using Market.Application.Modules.Buyback.BuybackRequests.Commands.Cancel;
using Market.Application.Modules.Buyback.BuybackRequests.Commands.Complete;
using Market.Application.Modules.Buyback.BuybackRequests.Commands.Create;
using Market.Application.Modules.Buyback.BuybackRequests.Commands.CreateProduct;
using Market.Application.Modules.Buyback.BuybackRequests.Commands.PreApprove;
using Market.Application.Modules.Buyback.BuybackRequests.Commands.Reject;
using Market.Application.Modules.Buyback.BuybackRequests.Commands.RejectAfterAppointment;
using Market.Application.Modules.Buyback.BuybackRequests.Commands.ScheduleAppointment;
using Market.Application.Modules.Buyback.BuybackRequests.Queries.GetById;
using Market.Application.Modules.Buyback.BuybackRequests.Queries.List;
using Market.Shared.Constants;

namespace Market.API.Controllers;

/// <summary>
/// Buyback of used items. Every action needs a login (fallback policy);
/// the handlers check whose request it is.
/// </summary>
[ApiController]
[Route("[controller]")]
public class BuybackRequestsController(ISender sender) : ControllerBase
{
    /// <summary>
    /// Sends a request: <c>multipart/form-data</c> with the fields and 4 to 8 files named <c>photos</c>
    /// (JPEG, PNG or WEBP, at most 2 MB each).
    /// </summary>
    [HttpPost]
    [RequestSizeLimit(CreateBuybackRequestCommand.MaxRequestSizeBytes)]
    [RequestFormLimits(MultipartBodyLengthLimit = CreateBuybackRequestCommand.MaxRequestSizeBytes)]
    public async Task<ActionResult<int>> Create(
        [FromForm] int productCategoryId,
        [FromForm] string? deviceName,
        [FromForm] string? brand,
        [FromForm] string? description,
        [FromForm] int customerConditionGrade,
        [FromForm] decimal? expectedPrice,
        List<IFormFile>? photos,
        CancellationToken ct)
    {
        // IFormFile stays in the API layer: the command gets plain bytes and the declared content type.
        // Missing fields become empty values, so the validator returns the usual field errors.
        var command = new CreateBuybackRequestCommand
        {
            ProductCategoryId = productCategoryId,
            DeviceName = deviceName ?? string.Empty,
            Brand = brand,
            Description = description ?? string.Empty,
            CustomerConditionGrade = customerConditionGrade,
            ExpectedPrice = expectedPrice
        };

        foreach (var photo in photos ?? [])
        {
            using var buffer = new MemoryStream();
            await photo.CopyToAsync(buffer, ct);
            command.Photos.Add(new CreateBuybackRequestCommandPhoto { Content = buffer.ToArray(), ContentType = photo.ContentType });
        }

        int id = await sender.Send(command, ct);

        return CreatedAtAction(nameof(GetById), new { id }, new { id });
    }

    [HttpPut("{id:int}/cancel")]
    public async Task Cancel(int id, CancelBuybackRequestCommand command, CancellationToken ct)
    {
        // ID from the route takes precedence
        command.Id = id;
        await sender.Send(command, ct);
        // no return -> 204 No Content
    }

    [HttpPut("{id:int}/pre-approve")]
    [Authorize(Policy = PolicyNames.Employee)] // admin or employee
    public async Task PreApprove(int id, PreApproveBuybackRequestCommand command, CancellationToken ct)
    {
        // ID from the route takes precedence
        command.Id = id;
        await sender.Send(command, ct);
        // no return -> 204 No Content
    }

    [HttpPut("{id:int}/reject")]
    [Authorize(Policy = PolicyNames.Employee)] // admin or employee
    public async Task Reject(int id, RejectBuybackRequestCommand command, CancellationToken ct)
    {
        // ID from the route takes precedence
        command.Id = id;
        await sender.Send(command, ct);
        // no return -> 204 No Content
    }

    /// <summary>
    /// Schedules the appointment or changes its time (the customer of the request).
    /// </summary>
    [HttpPut("{id:int}/appointment")]
    public async Task ScheduleAppointment(int id, ScheduleAppointmentCommand command, CancellationToken ct)
    {
        // ID from the route takes precedence
        command.Id = id;
        await sender.Send(command, ct);
        // no return -> 204 No Content
    }

    /// <summary>
    /// Rejects a scheduled request once the appointment has started: the customer did not come,
    /// the item is not as described, or they did not agree on the price.
    /// </summary>
    [HttpPut("{id:int}/reject-after-appointment")]
    [Authorize(Policy = PolicyNames.Employee)] // admin or employee
    public async Task RejectAfterAppointment(int id, RejectAfterAppointmentCommand command, CancellationToken ct)
    {
        // ID from the route takes precedence
        command.Id = id;
        await sender.Send(command, ct);
        // no return -> 204 No Content
    }

    /// <summary>
    /// Completes a scheduled request in the store: the real condition, the agreed price and how the customer was paid.
    /// </summary>
    [HttpPut("{id:int}/complete")]
    [Authorize(Policy = PolicyNames.Employee)] // admin or employee
    public async Task Complete(int id, CompleteBuybackRequestCommand command, CancellationToken ct)
    {
        // ID from the route takes precedence
        command.Id = id;
        await sender.Send(command, ct);
        // no return -> 204 No Content
    }

    /// <summary>
    /// Puts a bought item up for sale as a used product: <c>multipart/form-data</c> with the fields and 1 to 8 new files
    /// named <c>photos</c> (JPEG, PNG or WEBP, at most 2 MB each; the first one is the main image). Returns 201 with the product id.
    /// </summary>
    [HttpPost("{id:int}/product")]
    [Authorize(Policy = PolicyNames.Employee)] // admin or employee
    [RequestSizeLimit(CreateBuybackProductCommand.MaxRequestSizeBytes)]
    [RequestFormLimits(MultipartBodyLengthLimit = CreateBuybackProductCommand.MaxRequestSizeBytes)]
    public async Task<ActionResult<int>> CreateProduct(
        int id,
        [FromForm] string? name,
        [FromForm] decimal price,
        [FromForm] string? description,
        [FromForm] int warrantyMonths,
        List<IFormFile>? photos,
        CancellationToken ct)
    {
        var command = new CreateBuybackProductCommand
        {
            Id = id,
            Name = name ?? string.Empty,
            Price = price,
            Description = description,
            WarrantyMonths = warrantyMonths
        };

        // The same as in Create: the command gets plain bytes, not IFormFile.
        foreach (var photo in photos ?? [])
        {
            using var buffer = new MemoryStream();
            await photo.CopyToAsync(buffer, ct);
            command.Photos.Add(new CreateBuybackProductCommandPhoto { Content = buffer.ToArray(), ContentType = photo.ContentType });
        }

        int productId = await sender.Send(command, ct);

        // The created resource is the product, so Location points to GET /Products/{id}.
        return CreatedAtAction(nameof(ProductsController.GetById), "Products", new { id = productId }, new { id = productId });
    }

    [HttpGet("{id:int}")]
    public async Task<GetBuybackRequestByIdQueryDto> GetById(int id, CancellationToken ct)
    {
        var dto = await sender.Send(new GetBuybackRequestByIdQuery { Id = id }, ct);
        return dto; // if NotFoundException -> 404 via middleware
    }

    [HttpGet]
    public async Task<PageResult<ListBuybackRequestsQueryDto>> List([FromQuery] ListBuybackRequestsQuery query, CancellationToken ct)
    {
        var result = await sender.Send(query, ct);
        return result;
    }
}
