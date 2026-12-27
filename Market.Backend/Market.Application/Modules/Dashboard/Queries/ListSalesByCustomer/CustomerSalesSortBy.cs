namespace Market.Application.Modules.Dashboard.Queries.ListSalesByCustomer;

/// <summary>
/// Column of the report the admin clicked to sort by.
/// </summary>
public enum CustomerSalesSortBy
{
    Revenue = 1,

    SalesCount = 2,

    LastPurchase = 3,

    CustomerName = 4
}
