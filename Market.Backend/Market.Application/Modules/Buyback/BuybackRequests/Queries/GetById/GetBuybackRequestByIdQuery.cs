namespace Market.Application.Modules.Buyback.BuybackRequests.Queries.GetById;

public sealed class GetBuybackRequestByIdQuery : IRequest<GetBuybackRequestByIdQueryDto>
{
    public int Id { get; set; }
}
