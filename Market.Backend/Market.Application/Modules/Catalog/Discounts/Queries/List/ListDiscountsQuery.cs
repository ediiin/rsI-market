namespace Market.Application.Modules.Catalog.Discounts.Queries.List;

public sealed class ListDiscountsQuery : BasePagedQuery<ListDiscountsQueryDto>
{
    /// <summary>Search by discount name (contains, case-insensitive). (optional)</summary>
    public string? Search { get; init; }

    /// <summary>Only switched on (true) or only switched off (false) discounts. (optional)</summary>
    public bool? IsActive { get; init; }
}
