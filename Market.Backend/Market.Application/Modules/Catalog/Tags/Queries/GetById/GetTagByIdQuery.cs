namespace Market.Application.Modules.Catalog.Tags.Queries.GetById;

public sealed class GetTagByIdQuery : IRequest<GetTagByIdQueryDto>
{
    public int Id { get; set; }
}
