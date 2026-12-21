using Market.Domain.Entities.Sales;

namespace Market.Application.Modules.Sales.Orders.Queries.GetById;

public sealed class GetOrderByIdQueryHandler(IAppDbContext ctx, IAppCurrentUser currentUser)
        : IRequestHandler<GetOrderByIdQuery, GetOrderByIdQueryDto>
{

    public async Task<GetOrderByIdQueryDto> Handle(GetOrderByIdQuery request, CancellationToken ct)
    {
        var q = ctx.Orders
            .Where(c => c.Id == request.Id);

        // The staff sees all orders, a customer only their own.
        if (!currentUser.IsAdmin && !currentUser.IsEmployee)
        {
            q = q.Where(x => x.MarketUserId == currentUser.UserId);
        }

        var dto = await q
            .Select(x => new GetOrderByIdQueryDto
            {
                Id = x.Id,
                ReferenceNumber = x.ReferenceNumber,
                User = new GetByIdOrderQueryDtoUser
                {
                    UserFirstname = x.MarketUser!.Firstname,
                    UserLastname = x.MarketUser!.Lastname,
                    UserAddress = x.MarketUser!.Address,
                    UserCity = x.MarketUser!.City,
                },
                OrderedAtUtc = x.OrderedAtUtc,
                PaidAtUtc = x.PaidAtUtc,
                Status = x.Status,
                TotalAmount = x.TotalAmount,
                Note = x.Note,
                DeliveryMethod = x.DeliveryMethod,
                DeliveryPrice = x.DeliveryPrice,
                DeliveryAddress = x.DeliveryMethod != DeliveryMethodType.Courier ? null : new GetByIdOrderQueryDtoAddress
                {
                    RecipientName = x.DeliveryRecipientName!,
                    Phone = x.DeliveryPhone,
                    Street = x.DeliveryStreet!,
                    City = x.DeliveryCity!,
                    PostalCode = x.DeliveryPostalCode!,
                    Country = x.DeliveryCountry!
                },
                B2BQuoteId = x.B2BQuoteId,
                Payment = x.Payment == null ? null : new GetByIdOrderQueryDtoPayment
                {
                    Method = x.Payment.Method,
                    Status = x.Payment.Status,
                    CurrencyCode = x.Payment.Currency.Code,
                    Amount = x.Payment.Amount,
                    ExchangeRate = x.Payment.ExchangeRate,
                    RefundedAtUtc = x.Payment.RefundedAtUtc
                },
                //"x.Items" ili "ctx.OrderItems.Where(x => x.OrderId == x.Id)"
                Items = x.Items.Select(i => new GetByIdOrderQueryDtoItem
                {
                    Id = i.Id,
                    Product = new GetByIdOrderQueryDtoItemProduct
                    {
                        ProductId = i.ProductId,
                        ProductName = i.Product!.Name,
                        ProductCategoryName = i.Product!.Category!.Name
                    },
                    VariantId = i.ProductVariantId,
                    VariantName = i.ProductVariant == null ? null : i.ProductVariant.Name,
                    Quantity = i.Quantity,
                    UnitPrice = i.UnitPrice,
                    Subtotal = i.Subtotal,
                    DiscountAmount = i.DiscountAmount,
                    DiscountPercent = i.DiscountPercent,
                    Total = i.Total
                }).ToList(),
                StatusHistory = x.StatusHistory
                    .OrderBy(h => h.ChangedAtUtc)
                    .ThenBy(h => h.Id)
                    .Select(h => new GetByIdOrderQueryDtoStatus
                    {
                        Status = h.Status,
                        ChangedAtUtc = h.ChangedAtUtc,
                        Note = h.Note,
                        ChangedByName = (!currentUser.IsAdmin && !currentUser.IsEmployee) || h.ChangedByUser == null
                            ? null
                            : h.ChangedByUser.Firstname + " " + h.ChangedByUser.Lastname
                    }).ToList()
            }).FirstOrDefaultAsync(ct);

        if (dto == null)
        {
            throw new MarketNotFoundException($"Narudžba (ID={request.Id}) nije pronađena.");
        }

        return dto;
    }
}
