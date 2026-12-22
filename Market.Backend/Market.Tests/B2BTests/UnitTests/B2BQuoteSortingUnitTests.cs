using Market.Application.Abstractions;
using Market.Application.Common;
using Market.Application.Modules.B2B.B2BQuotes.Queries.List;
using Market.Domain.Entities.B2B;
using Market.Domain.Entities.Identity;
using Microsoft.Extensions.Time.Testing;

namespace Market.Tests.B2BTests.UnitTests;

/// <summary>
/// Sorting of the staff B2B table by the clicked column, in both directions, with Id as the second key.
/// </summary>
public class B2BQuoteSortingUnitTests
{
    private readonly FakeTimeProvider _clock = new(new DateTimeOffset(2026, 12, 18, 12, 0, 0, TimeSpan.Zero));

    // One database per test; every context below is a new request to the same database.
    private readonly string _databaseName = Guid.NewGuid().ToString();

    private DatabaseContext NewContext()
    {
        var options = new DbContextOptionsBuilder<DatabaseContext>()
            .UseInMemoryDatabase(_databaseName)
            .Options;

        return new DatabaseContext(options, _clock);
    }

    /// <summary>
    /// Three requests, one hour apart:
    /// Beta (900 KM, no offer), Alfa (2,500 KM, valid until 5.1.), Gama (900 KM, valid until 10.1.).
    /// Beta and Gama have the same amount, so Id decides between them.
    /// </summary>
    private async Task AddQuotesAsync()
    {
        await using var context = NewContext();
        var user = new MarketUserEntity { Firstname = "Nina", Lastname = "Kupac", Email = "nina@test.local", PasswordHash = "x" };
        context.Users.Add(user);
        await context.SaveChangesAsync();

        foreach (var (company, amount, validUntil) in new (string, decimal, DateTime?)[]
        {
            ("Beta", 900m, null),
            ("Alfa", 2500m, new DateTime(2027, 1, 5, 0, 0, 0, DateTimeKind.Utc)),
            ("Gama", 900m, new DateTime(2027, 1, 10, 0, 0, 0, DateTimeKind.Utc))
        })
        {
            context.B2BQuotes.Add(new B2BQuoteEntity
            {
                ReferenceNumber = $"B2B-{company}", MarketUserId = user.Id, CompanyName = company,
                CompanyIdNumber = "4200000000001", ContactName = "Nina", ContactPhone = "061",
                Status = validUntil is null ? B2BQuoteStatus.Submitted : B2BQuoteStatus.Offered,
                TotalAmount = amount, ValidUntilUtc = validUntil
            });
            await context.SaveChangesAsync();
            _clock.Advance(TimeSpan.FromHours(1));
        }
    }

    private async Task<List<string>> ListAsync(ListB2BQuotesQuery query)
    {
        await using var context = NewContext();
        var page = await new ListB2BQuotesQueryHandler(context, new FakeEmployee()).Handle(query, CancellationToken.None);
        return page.Items.Select(x => x.CompanyName).ToList();
    }

    [Theory]
    [InlineData(B2BQuoteSortBy.CreatedAt, true, "Gama,Alfa,Beta")]
    [InlineData(B2BQuoteSortBy.CreatedAt, false, "Beta,Alfa,Gama")]
    [InlineData(B2BQuoteSortBy.TotalAmount, false, "Beta,Gama,Alfa")]  // same amount: smaller Id first
    [InlineData(B2BQuoteSortBy.TotalAmount, true, "Alfa,Gama,Beta")]   // same amount: bigger Id first
    [InlineData(B2BQuoteSortBy.ValidUntil, false, "Beta,Alfa,Gama")]   // no offer yet comes first
    [InlineData(B2BQuoteSortBy.ValidUntil, true, "Gama,Alfa,Beta")]
    [InlineData(B2BQuoteSortBy.CompanyName, false, "Alfa,Beta,Gama")]
    [InlineData(B2BQuoteSortBy.CompanyName, true, "Gama,Beta,Alfa")]
    public async Task List_SortsByColumnInBothDirections(B2BQuoteSortBy sortBy, bool descending, string expected)
    {
        // Arrange
        await AddQuotesAsync();

        // Act
        var companies = await ListAsync(new ListB2BQuotesQuery { SortBy = sortBy, SortDescending = descending });

        // Assert
        Assert.Equal(expected.Split(','), companies);
    }

    [Fact]
    public async Task List_WithoutSorting_NewestFirst()
    {
        // Arrange
        await AddQuotesAsync();

        // Act
        var companies = await ListAsync(new ListB2BQuotesQuery());

        // Assert
        Assert.Equal(["Gama", "Alfa", "Beta"], companies);
    }

    [Fact]
    public async Task List_SameAmountOnTwoPages_KeepsOrder_AndWorksWithStatusFilter()
    {
        // Arrange
        await AddQuotesAsync();

        // Act
        var firstPage = await ListAsync(new ListB2BQuotesQuery
        {
            SortBy = B2BQuoteSortBy.TotalAmount, SortDescending = false, Paging = new PageRequest { Page = 1, PageSize = 1 }
        });
        var secondPage = await ListAsync(new ListB2BQuotesQuery
        {
            SortBy = B2BQuoteSortBy.TotalAmount, SortDescending = false, Paging = new PageRequest { Page = 2, PageSize = 1 }
        });
        var offered = await ListAsync(new ListB2BQuotesQuery
        {
            Status = B2BQuoteStatus.Offered, SortBy = B2BQuoteSortBy.TotalAmount, SortDescending = true
        });

        // Assert
        Assert.Equal(["Beta"], firstPage);
        Assert.Equal(["Gama"], secondPage);
        Assert.Equal(["Alfa", "Gama"], offered);
    }

    private sealed class FakeEmployee : IAppCurrentUser
    {
        public int? UserId => 999;
        public string? Email => null;
        public bool IsAuthenticated => true;
        public bool IsAdmin => false;
        public bool IsManager => false;
        public bool IsEmployee => true;
    }
}
