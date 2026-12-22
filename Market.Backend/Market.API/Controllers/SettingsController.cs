using Market.Application.Modules.Settings.ShopSettings.Commands.Update;
using Market.Application.Modules.Settings.ShopSettings.Queries.Get;
using Market.Shared.Constants;

namespace Market.API.Controllers;

/// <summary>
/// Shop settings: values that change how the shop works, without a code change.
/// </summary>
[ApiController]
[Route("[controller]")]
public class SettingsController(ISender sender) : ControllerBase
{
    /// <summary>
    /// Current settings. Public, because the checkout shows the courier price.
    /// </summary>
    [HttpGet]
    [AllowAnonymous]
    public async Task<GetShopSettingsQueryDto> Get(CancellationToken ct)
    {
        var result = await sender.Send(new GetShopSettingsQuery(), ct);
        return result;
    }

    [HttpPut]
    [Authorize(Policy = PolicyNames.Admin)]
    public async Task Update(UpdateShopSettingsCommand command, CancellationToken ct)
    {
        await sender.Send(command, ct);
        // no return -> 204 No Content
    }
}
