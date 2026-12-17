namespace Market.Application.Modules.Buyback.BuybackRequests.Queries.GetById;

public sealed class GetBuybackRequestByIdQueryHandler(IAppDbContext ctx, IAppCurrentUser currentUser)
    : IRequestHandler<GetBuybackRequestByIdQuery, GetBuybackRequestByIdQueryDto>
{
    public async Task<GetBuybackRequestByIdQueryDto> Handle(GetBuybackRequestByIdQuery request, CancellationToken ct)
    {
        var q = ctx.BuybackRequests
            .AsNoTracking()
            .Where(x => x.Id == request.Id);

        // The staff sees all requests, a customer only their own (somebody else's is 404).
        if (!currentUser.IsAdmin && !currentUser.IsEmployee)
        {
            q = q.Where(x => x.MarketUserId == currentUser.UserId);
        }

        var dto = await q
            .Select(x => new GetBuybackRequestByIdQueryDto
            {
                Id = x.Id,
                ReferenceNumber = x.ReferenceNumber,
                CustomerName = x.MarketUser.Firstname + " " + x.MarketUser.Lastname,
                ProductCategoryId = x.ProductCategoryId,
                ProductCategoryName = x.ProductCategory.Name,
                DeviceName = x.DeviceName,
                Brand = x.Brand,
                Description = x.Description,
                CustomerConditionGrade = x.CustomerConditionGrade,
                ExpectedPrice = x.ExpectedPrice,
                EstimatedPrice = x.EstimatedPrice,
                Status = x.Status,
                CreatedAtUtc = x.CreatedAtUtc,
                PhotoUrls = x.Photos.OrderBy(p => p.Id).Select(p => p.ImageUrl).ToList(),
                Appointment = x.Appointment == null ? null : new GetBuybackRequestByIdQueryDtoAppointment
                {
                    StartsAtUtc = x.Appointment.StartsAtUtc,
                    Status = x.Appointment.Status
                },
                Appraisal = x.Appraisal == null ? null : new GetBuybackRequestByIdQueryDtoAppraisal
                {
                    ConditionGrade = x.Appraisal.ConditionGrade,
                    FinalPrice = x.Appraisal.FinalPrice,
                    PayoutMethod = x.Appraisal.PayoutMethod,
                    Note = x.Appraisal.Note
                },
                ProductId = x.Product == null ? null : x.Product.Id,
                StatusHistory = x.StatusHistory
                    .OrderBy(h => h.ChangedAtUtc)
                    .ThenBy(h => h.Id)
                    .Select(h => new GetBuybackRequestByIdQueryDtoStatus
                    {
                        Status = h.Status,
                        ChangedAtUtc = h.ChangedAtUtc,
                        Note = h.Note,
                        ChangedByName = (!currentUser.IsAdmin && !currentUser.IsEmployee) || h.ChangedByUser == null
                            ? null
                            : h.ChangedByUser.Firstname + " " + h.ChangedByUser.Lastname
                    }).ToList()
            })
            .FirstOrDefaultAsync(ct);

        return dto ?? throw new MarketNotFoundException($"Zahtjev za otkup (ID={request.Id}) nije pronađen.");
    }
}
