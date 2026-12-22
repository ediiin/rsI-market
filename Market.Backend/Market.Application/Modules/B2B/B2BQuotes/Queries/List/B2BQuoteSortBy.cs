namespace Market.Application.Modules.B2B.B2BQuotes.Queries.List;

/// <summary>
/// Column of the B2B quote table the staff clicked to sort by.
/// </summary>
public enum B2BQuoteSortBy
{
    /// <summary>When the request arrived.</summary>
    CreatedAt = 1,

    TotalAmount = 2,

    /// <summary>Requests without an offer have no date yet.</summary>
    ValidUntil = 3,

    CompanyName = 4
}
