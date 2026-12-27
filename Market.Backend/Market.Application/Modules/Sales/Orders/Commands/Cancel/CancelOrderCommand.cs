namespace Market.Application.Modules.Sales.Orders.Commands.Cancel;

/// <summary>
/// The customer gives up their own order. Allowed only before it is paid or shipped.
/// </summary>
public sealed class CancelOrderCommand : IRequest<Unit>
{
    [JsonIgnore]
    public int Id { get; set; }

    /// <summary>Why the order is cancelled. (optional)</summary>
    public string? Note { get; set; }
}
