namespace Market.Application.Modules.Catalog.Products.Queries.Suggestions;

public sealed class ListProductSuggestionsQueryHandler(IAppDbContext ctx)
    : IRequestHandler<ListProductSuggestionsQuery, List<ListProductSuggestionsQueryDto>>
{
    /// <summary>The list under the search box stays short.</summary>
    private const int MaxSuggestions = 8;

    public async Task<List<ListProductSuggestionsQueryDto>> Handle(ListProductSuggestionsQuery request, CancellationToken ct)
    {
        var term = request.Term.Trim().ToLower();

        return await ctx.Products
            .AsNoTracking()
            // Only what a customer can see, also for the admin, because this is the shop's search box.
            .Where(x => x.IsEnabled && x.Category!.IsEnabled && x.Name.ToLower().Contains(term))
            // Names that start with the term come first: "sams" shows "Samsung ..." before "Monitor Samsung ...".
            .OrderBy(x => x.Name.ToLower().StartsWith(term) ? 0 : 1)
            .ThenBy(x => x.Name)
            .ThenBy(x => x.Id)
            .Take(MaxSuggestions)
            .Select(x => new ListProductSuggestionsQueryDto
            {
                Id = x.Id,
                Name = x.Name,
                CategoryName = x.Category!.Name,
                ImageUrl = x.ImageUrl
            })
            .ToListAsync(ct);
    }
}
