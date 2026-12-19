using Market.Application.Modules.B2B.B2BQuotes.Commands.Accept;
using Market.Application.Modules.B2B.B2BQuotes.Commands.Cancel;
using Market.Application.Modules.B2B.B2BQuotes.Commands.Create;
using Market.Application.Modules.B2B.B2BQuotes.Commands.Decline;
using Market.Application.Modules.B2B.B2BQuotes.Commands.Offer;
using Market.Application.Modules.B2B.B2BQuotes.Commands.Reject;
using Market.Application.Modules.B2B.B2BQuotes.Queries.GetById;
using Market.Application.Modules.B2B.B2BQuotes.Queries.List;
using Market.Application.Modules.B2B.B2BQuotes.Queries.Preview;
using Market.Shared.Constants;

namespace Market.API.Controllers;

/// <summary>
/// B2B quotes for companies. Every action except the preview needs a login (fallback policy);
/// the handlers check whose request it is. Offer and reject are only for the staff.
/// </summary>
[ApiController]
[Route("[controller]")]
public class B2BQuotesController(ISender sender) : ControllerBase
{
    /// <summary>
    /// Calculates prices and discounts without saving, so the "Za firme" page can show them right away.
    /// POST because the list of items is sent in the body.
    /// </summary>
    [HttpPost("preview")]
    [AllowAnonymous]
    public async Task<PreviewB2BQuoteQueryDto> Preview(PreviewB2BQuoteQuery query, CancellationToken ct)
    {
        return await sender.Send(query, ct);
    }

    [HttpPost]
    public async Task<ActionResult<int>> Create(CreateB2BQuoteCommand command, CancellationToken ct)
    {
        int id = await sender.Send(command, ct);

        return CreatedAtAction(nameof(GetById), new { id }, new { id });
    }

    [HttpPut("{id:int}/cancel")]
    public async Task Cancel(int id, CancelB2BQuoteCommand command, CancellationToken ct)
    {
        // ID from the route takes precedence
        command.Id = id;
        await sender.Send(command, ct);
        // no return -> 204 No Content
    }

    [HttpPut("{id:int}/offer")]
    [Authorize(Policy = PolicyNames.Employee)] // admin or employee
    public async Task Offer(int id, OfferB2BQuoteCommand command, CancellationToken ct)
    {
        // ID from the route takes precedence
        command.Id = id;
        await sender.Send(command, ct);
        // no return -> 204 No Content
    }

    [HttpPut("{id:int}/reject")]
    [Authorize(Policy = PolicyNames.Employee)] // admin or employee
    public async Task Reject(int id, RejectB2BQuoteCommand command, CancellationToken ct)
    {
        // ID from the route takes precedence
        command.Id = id;
        await sender.Send(command, ct);
        // no return -> 204 No Content
    }

    /// <summary>
    /// Creates an order with the agreed prices and returns its ID, so the page can open it.
    /// </summary>
    [HttpPut("{id:int}/accept")]
    public async Task<ActionResult> Accept(int id, AcceptB2BQuoteCommand command, CancellationToken ct)
    {
        // ID from the route takes precedence
        command.Id = id;
        int orderId = await sender.Send(command, ct);

        return Ok(new { orderId });
    }

    [HttpPut("{id:int}/decline")]
    public async Task Decline(int id, DeclineB2BQuoteCommand command, CancellationToken ct)
    {
        // ID from the route takes precedence
        command.Id = id;
        await sender.Send(command, ct);
        // no return -> 204 No Content
    }

    [HttpGet("{id:int}")]
    public async Task<GetB2BQuoteByIdQueryDto> GetById(int id, CancellationToken ct)
    {
        var dto = await sender.Send(new GetB2BQuoteByIdQuery { Id = id }, ct);
        return dto; // if NotFoundException -> 404 via middleware
    }

    [HttpGet]
    public async Task<PageResult<ListB2BQuotesQueryDto>> List([FromQuery] ListB2BQuotesQuery query, CancellationToken ct)
    {
        var result = await sender.Send(query, ct);
        return result;
    }
}
