namespace Market.Application.Modules.Identity.UserAddresses.Queries.GetById;

public sealed class GetUserAddressByIdQuery : IRequest<GetUserAddressByIdQueryDto>
{
    public int Id { get; set; }
}
