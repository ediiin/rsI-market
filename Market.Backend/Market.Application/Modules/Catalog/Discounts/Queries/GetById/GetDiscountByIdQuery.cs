namespace Market.Application.Modules.Catalog.Discounts.Queries.GetById;

public sealed class GetDiscountByIdQuery : IRequest<GetDiscountByIdQueryDto>
{
    public int Id { get; set; }
}
