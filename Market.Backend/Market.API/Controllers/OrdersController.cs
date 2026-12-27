using Market.Application.Modules.Sales.Orders.Commands.Cancel;
using Market.Application.Modules.Sales.Orders.Commands.ChangePayment;
using Market.Application.Modules.Sales.Orders.Commands.Create;
using Market.Application.Modules.Sales.Orders.Commands.RefundPayment;
using Market.Application.Modules.Sales.Orders.Commands.StartPayment;
using Market.Application.Modules.Sales.Orders.Commands.Status;
using Market.Application.Modules.Sales.Orders.Commands.Update;
using Market.Application.Modules.Sales.Orders.Queries.GetById;
using Market.Application.Modules.Sales.Orders.Queries.List;
using Market.Application.Modules.Sales.Orders.Queries.ListWithItems;
using Market.Shared.Constants;

namespace Market.API.Controllers;

[ApiController]
[Route("[controller]")]
public class OrdersController(ISender sender) : ControllerBase
{
    [HttpPost]
    public async Task<ActionResult<int>> Create(CreateOrderCommand command, CancellationToken ct)
    {
        int id = await sender.Send(command, ct);

        return CreatedAtAction(nameof(GetById), new { id }, new { id });
    }

    [HttpPut("{id:int}")]
    public async Task Update(int id, UpdateOrderCommand command, CancellationToken ct)
    {
        // ID from the route takes precedence
        command.Id = id;
        await sender.Send(command, ct);
        // no return -> 204 No Content
    }

    [HttpGet("{id:int}")]
    public async Task<GetOrderByIdQueryDto> GetById(int id, CancellationToken ct)
    {
        var dto = await sender.Send(new GetOrderByIdQuery { Id = id }, ct);
        return dto; // if NotFoundException -> 404 via middleware
    }
    [HttpGet]
    public async Task<PageResult<ListOrdersQueryDto>> List([FromQuery] ListOrdersQuery query, CancellationToken ct)
    {
        var result = await sender.Send(query, ct);
        return result;
    }

    [HttpGet("with-items")]
    public async Task<PageResult<ListOrdersWithItemsQueryDto>> ListWithItems([FromQuery] ListOrdersWithItemsQuery query, CancellationToken ct)
    {
        var result = await sender.Send(query, ct);
        return result;
    }

    /// <summary>
    /// The customer changes the payment method or currency of their own order, before it is paid.
    /// </summary>
    [HttpPut("{id:int}/payment")]
    public async Task ChangePayment(int id, ChangeOrderPaymentCommand command, CancellationToken ct)
    {
        command.Id = id;
        await sender.Send(command, ct);
        // no return -> 204 No Content
    }

    /// <summary>
    /// Address of the Stripe page on which the customer pays their own confirmed order by card.
    /// </summary>
    [HttpPost("{id:int}/payment/checkout")]
    public async Task<StartOrderPaymentCommandDto> StartPayment(int id, CancellationToken ct)
    {
        return await sender.Send(new StartOrderPaymentCommand { Id = id }, ct);
    }

    /// <summary>
    /// The admin sends the whole card payment of a cancelled order back to the card.
    /// </summary>
    [HttpPost("{id:int}/payment/refund")]
    [Authorize(Policy = PolicyNames.Admin)]
    public async Task RefundPayment(int id, CancellationToken ct)
    {
        await sender.Send(new RefundOrderPaymentCommand { Id = id }, ct);
    }

    /// <summary>
    /// The customer cancels their own order, before it is paid or shipped.
    /// </summary>
    [HttpPut("{id:int}/cancel")]
    public async Task Cancel(int id, CancelOrderCommand command, CancellationToken ct)
    {
        command.Id = id;
        await sender.Send(command, ct);
        // no return -> 204 No Content
    }

    [HttpPut("{id:int}/change-status")]
    [Authorize(Policy = PolicyNames.Employee)] // admin or employee
    public async Task ChangeStatus(int id, [FromBody] ChangeOrderStatusCommand command, CancellationToken ct)
    {
        command.Id = id;
        await sender.Send(command, ct);
        // no return -> 204 No Content
    }
}