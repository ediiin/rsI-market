using Market.Domain.Entities.B2B;
using Market.Domain.Entities.Buyback;
using Market.Domain.Entities.Sales;

namespace Market.Application.Modules.Dashboard.Queries.GetWaiting;

public sealed class GetWaitingDashboardQueryHandler(IAppDbContext ctx)
    : IRequestHandler<GetWaitingDashboardQuery, GetWaitingDashboardQueryDto>
{
    public async Task<GetWaitingDashboardQueryDto> Handle(GetWaitingDashboardQuery request, CancellationToken ct)
    {
        // Set by the administrator in the shop settings.
        var lowStockThreshold = await ctx.ShopSettings.Select(x => x.LowStockThreshold).SingleAsync(ct);

        return new GetWaitingDashboardQueryDto
        {
            NewOrders = await ctx.Orders.CountAsync(x => x.Status == OrderStatusType.Draft, ct),
            ConfirmedOrders = await ctx.Orders.CountAsync(x => x.Status == OrderStatusType.Confirmed, ct),
            PaidOrders = await ctx.Orders.CountAsync(x => x.Status == OrderStatusType.Paid, ct),

            // Only orders the refund endpoint accepts, see RefundOrderPaymentCommandHandler.
            RefundsToMake = await ctx.Orders.CountAsync(x => x.Status == OrderStatusType.Cancelled
                && x.Payment!.Method == PaymentMethodType.Card
                && x.Payment.Status == PaymentStatusType.Paid
                && x.Payment.StripePaymentIntentId != null, ct),

            B2BRequests = await ctx.B2BQuotes.CountAsync(x => x.Status == B2BQuoteStatus.Submitted, ct),
            BuybackRequests = await ctx.BuybackRequests.CountAsync(x => x.Status == BuybackStatus.Submitted, ct),

            // The same rule as OnlyLowStock in ListProductsQueryHandler, so the number matches that list.
            LowStockProducts = await ctx.Products
                .CountAsync(x => x.Condition == ProductCondition.New && x.StockQuantity <= lowStockThreshold, ct)
        };
    }
}
