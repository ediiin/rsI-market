namespace Market.Application.Modules.Catalog.Tags.Queries.GetById;

public sealed class GetTagByIdQueryDto
{
    public required int Id { get; init; }
    public required string Name { get; init; }
}
