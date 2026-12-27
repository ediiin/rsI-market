namespace Market.Application.Modules.Dashboard.Queries.ListSalesByCustomer;

public sealed class ListSalesByCustomerQueryDto
{
    public required int CustomerId { get; init; }
    public required string CustomerName { get; init; }
    public required string Email { get; init; }

    /// <summary>Paid orders in the period that are not cancelled.</summary>
    public required int SalesCount { get; init; }

    /// <summary>When the customer paid for the last time in the period.</summary>
    public required DateTime LastPurchaseAtUtc { get; init; }

    /// <summary>Without delivery.</summary>
    public required decimal Revenue { get; init; }
}
