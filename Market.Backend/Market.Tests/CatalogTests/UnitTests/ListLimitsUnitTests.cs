using Market.Application.Common;
using Market.Application.Modules.B2B.B2BQuotes.Queries.List;
using Market.Application.Modules.Buyback.BuybackRequests.Queries.List;
using Market.Application.Modules.Catalog.Discounts.Queries.List;
using Market.Application.Modules.Catalog.ProductCategories.Queries.List;
using Market.Application.Modules.Catalog.Products.Queries.List;
using Market.Application.Modules.Catalog.Promotions.Queries.List;
using Market.Application.Modules.Catalog.Tags.Queries.List;
using Market.Application.Modules.Identity.UserAddresses.Queries.List;
using Market.Application.Modules.Sales.Orders.Queries.List;
using Market.Application.Modules.Sales.Orders.Queries.ListWithItems;

namespace Market.Tests.CatalogTests.UnitTests;

/// <summary>
/// Limits shared by the lists: the page number and the length of the search text.
/// </summary>
public class ListLimitsUnitTests
{
    [Theory]
    [InlineData(-5, 1)]
    [InlineData(0, 1)]
    [InlineData(3, 3)]
    [InlineData(1_000_000, 1_000_000)]
    [InlineData(int.MaxValue, 1_000_000)]
    public void Page_OutsideTheLimits_IsMovedToTheNearestLimit(int sent, int expected)
    {
        // Act
        var paging = new PageRequest { Page = sent, PageSize = PageRequest.MaxPageSize };

        // Assert: the number of skipped rows must never become negative (too big for an int)
        Assert.Equal(expected, paging.Page);
        Assert.Equal((expected - 1) * 1000L, paging.SkipCount);
    }

    [Theory]
    [InlineData(200, true)]
    [InlineData(201, false)]
    public void Search_HasAtMost200Characters_OnEveryList(int length, bool isValid)
    {
        // Arrange
        var search = new string('a', length);

        // Act
        var results = new[]
        {
            new ListB2BQuotesQueryValidator().Validate(new ListB2BQuotesQuery { Search = search }),
            new ListBuybackRequestsQueryValidator().Validate(new ListBuybackRequestsQuery { Search = search }),
            new ListDiscountsQueryValidator().Validate(new ListDiscountsQuery { Search = search }),
            new ListProductCategoriesQueryValidator().Validate(new ListProductCategoriesQuery { Search = search }),
            new ListProductsQueryValidator().Validate(new ListProductsQuery { Search = search }),
            new ListPromotionsQueryValidator().Validate(new ListPromotionsQuery { Search = search }),
            new ListTagsQueryValidator().Validate(new ListTagsQuery { Search = search }),
            new ListUserAddressesQueryValidator().Validate(new ListUserAddressesQuery { Search = search }),
            new ListOrdersQueryValidator().Validate(new ListOrdersQuery { Search = search }),
            new ListOrdersWithItemsQueryValidator().Validate(new ListOrdersWithItemsQuery { Search = search })
        };

        // Assert
        Assert.All(results, result => Assert.Equal(isValid, result.IsValid));
    }
}
