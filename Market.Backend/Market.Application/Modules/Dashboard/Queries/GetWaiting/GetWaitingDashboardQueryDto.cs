namespace Market.Application.Modules.Dashboard.Queries.GetWaiting;

public sealed class GetWaitingDashboardQueryDto
{
    /// <summary>Orders nobody confirmed yet.</summary>
    public required int NewOrders { get; init; }

    /// <summary>Cash orders to be sent, and card orders the customer has to pay.</summary>
    public required int ConfirmedOrders { get; init; }

    /// <summary>Orders paid by card, to be sent or picked up.</summary>
    public required int PaidOrders { get; init; }

    /// <summary>Cancelled orders whose money has to go back to the card.</summary>
    public required int RefundsToMake { get; init; }

    /// <summary>B2B requests without an answer.</summary>
    public required int B2BRequests { get; init; }

    /// <summary>Buyback requests without an answer.</summary>
    public required int BuybackRequests { get; init; }

    public required int LowStockProducts { get; init; }
}
