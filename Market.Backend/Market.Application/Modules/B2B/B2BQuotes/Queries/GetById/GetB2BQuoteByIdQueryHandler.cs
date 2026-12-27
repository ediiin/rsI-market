namespace Market.Application.Modules.B2B.B2BQuotes.Queries.GetById;

public sealed class GetB2BQuoteByIdQueryHandler(IAppDbContext ctx, IAppCurrentUser currentUser)
    : IRequestHandler<GetB2BQuoteByIdQuery, GetB2BQuoteByIdQueryDto>
{
    public async Task<GetB2BQuoteByIdQueryDto> Handle(GetB2BQuoteByIdQuery request, CancellationToken ct)
    {
        var q = ctx.B2BQuotes
            .AsNoTracking()
            .Where(x => x.Id == request.Id);

        // The staff sees all requests, a customer only their own (somebody else's is 404).
        if (!currentUser.IsAdmin && !currentUser.IsEmployee)
        {
            q = q.Where(x => x.MarketUserId == currentUser.UserId);
        }

        var dto = await q
            .Select(x => new GetB2BQuoteByIdQueryDto
            {
                Id = x.Id,
                ReferenceNumber = x.ReferenceNumber,
                CustomerName = x.MarketUser.Firstname + " " + x.MarketUser.Lastname,
                CompanyName = x.CompanyName,
                CompanyIdNumber = x.CompanyIdNumber,
                ContactName = x.ContactName,
                ContactPhone = x.ContactPhone,
                Note = x.Note,
                Status = x.Status,
                TotalAmount = x.TotalAmount,
                ValidUntilUtc = x.ValidUntilUtc,
                CreatedAtUtc = x.CreatedAtUtc,
                OrderId = ctx.Orders.Where(o => o.B2BQuoteId == x.Id).Select(o => (int?)o.Id).FirstOrDefault(),
                Items = x.Items
                    .OrderBy(i => i.Id)
                    .Select(i => new GetB2BQuoteByIdQueryDtoItem
                    {
                        Id = i.Id,
                        ProductId = i.ProductId,
                        ProductName = i.Product.Name,
                        VariantId = i.ProductVariantId,
                        VariantName = i.ProductVariant == null ? null : i.ProductVariant.Name,
                        RequestedQuantity = i.RequestedQuantity,
                        OfferedQuantity = i.OfferedQuantity,
                        // The same stock that is checked when the offer is made. It is not reserved for this request.
                        AvailableStock = !currentUser.IsAdmin && !currentUser.IsEmployee
                            ? null
                            : (int?)(i.ProductVariant == null ? i.Product.StockQuantity : i.ProductVariant.StockQuantity),
                        UnitPrice = i.UnitPrice,
                        DiscountPercent = i.DiscountPercent
                    }).ToList(),
                StatusHistory = x.StatusHistory
                    .OrderBy(h => h.ChangedAtUtc)
                    .ThenBy(h => h.Id)
                    .Select(h => new GetB2BQuoteByIdQueryDtoStatus
                    {
                        Status = h.Status,
                        ChangedAtUtc = h.ChangedAtUtc,
                        Note = h.Note,
                        ChangedByName = (!currentUser.IsAdmin && !currentUser.IsEmployee) || h.ChangedByUser == null
                            ? null
                            : h.ChangedByUser.Firstname + " " + h.ChangedByUser.Lastname
                    }).ToList()
            })
            .FirstOrDefaultAsync(ct)
            ?? throw new MarketNotFoundException($"B2B zahtjev (ID={request.Id}) nije pronađen.");

        // Rounded the same way as when the request was sent, so the items add up to TotalAmount.
        foreach (var item in dto.Items)
        {
            decimal itemSubtotal = Math.Round(item.UnitPrice * (item.OfferedQuantity ?? item.RequestedQuantity), 2, MidpointRounding.AwayFromZero);
            decimal discountAmount = Math.Round(itemSubtotal * (item.DiscountPercent ?? 0m), 2, MidpointRounding.AwayFromZero);
            item.Total = itemSubtotal - discountAmount;
        }

        return dto;
    }
}
