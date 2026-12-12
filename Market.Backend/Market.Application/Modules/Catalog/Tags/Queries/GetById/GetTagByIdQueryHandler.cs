namespace Market.Application.Modules.Catalog.Tags.Queries.GetById;

public sealed class GetTagByIdQueryHandler(IAppDbContext ctx) : IRequestHandler<GetTagByIdQuery, GetTagByIdQueryDto>
{
    public async Task<GetTagByIdQueryDto> Handle(GetTagByIdQuery request, CancellationToken ct)
    {
        var tag = await ctx.Tags
            .AsNoTracking()
            .Where(x => x.Id == request.Id)
            .Select(x => new GetTagByIdQueryDto
            {
                Id = x.Id,
                Name = x.Name,
            })
            .FirstOrDefaultAsync(ct);

        if(tag is null)
            throw new MarketNotFoundException($"Tag (ID={request.Id}) nije pronađen.");

        return tag;
    }
}
