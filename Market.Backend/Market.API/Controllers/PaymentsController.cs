using Market.Application.Modules.Sales.Orders.Commands.ConfirmPayment;

namespace Market.API.Controllers;

[ApiController]
[Route("[controller]")]
public class PaymentsController(ISender sender) : ControllerBase
{
    /// <summary>
    /// Called by Stripe, not by our frontend. There is no login, the signature in the header is checked instead.
    /// </summary>
    [HttpPost("webhook")]
    [AllowAnonymous]
    public async Task<IActionResult> Webhook(CancellationToken ct)
    {
        // The raw text is needed, because the signature is calculated from it.
        using var reader = new StreamReader(Request.Body);
        var payload = await reader.ReadToEndAsync(ct);

        await sender.Send(new ConfirmOrderPaymentCommand
        {
            Payload = payload,
            Signature = Request.Headers["Stripe-Signature"].ToString()
        }, ct);

        return Ok();
    }
}
