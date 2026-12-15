using Market.Application.Abstractions;
using Market.Application.Common.Exceptions;
using Market.Application.Modules.Catalog.Favorites.Commands.Add;
using Market.Application.Modules.Catalog.Favorites.Commands.Remove;
using Market.Application.Modules.Catalog.Favorites.Queries.List;
using Market.Application.Modules.Catalog.Products.Commands.Delete;
using Market.Domain.Entities.Catalog;
using Microsoft.Extensions.Time.Testing;

namespace Market.Tests.FavoriteTests.UnitTests;

/// <summary>
/// Favorite rules: one row per user and product, everyone sees only their own favorites,
/// disabled products are hidden, and deleting a product deletes its favorites.
/// </summary>
public class FavoriteUnitTests
{
    private const int UserId = 7;
    private const int OtherUserId = 8;

    private static DatabaseContext GetInMemoryDbContext()
    {
        var options = new DbContextOptionsBuilder<DatabaseContext>()
            .UseInMemoryDatabase(Guid.NewGuid().ToString()) // Each test gets a new database
            .Options;

        return new DatabaseContext(options, new FakeTimeProvider());
    }

    private static async Task<ProductEntity> AddProductAsync(DatabaseContext context, string name, bool isEnabled = true)
    {
        var category = new ProductCategoryEntity { Name = $"Kategorija {name}", IsEnabled = true };
        var product = new ProductEntity { Name = name, Sku = name, Price = 10m, Category = category, IsEnabled = isEnabled };
        context.Products.Add(product);
        await context.SaveChangesAsync();

        return product;
    }

    private static async Task AddFavoriteAsync(DatabaseContext context, int userId, int productId, int daysAgo = 0)
    {
        context.UserProductFavorites.Add(new UserProductFavoriteEntity
        {
            UserId = userId,
            ProductId = productId,
            FavoritedAt = DateTime.UtcNow.AddDays(-daysAgo)
        });
        await context.SaveChangesAsync();
    }

    [Fact]
    public async Task Add_Twice_KeepsOneRow()
    {
        // Arrange
        await using var context = GetInMemoryDbContext();
        var product = await AddProductAsync(context, "Miš");
        var handler = new AddFavoriteCommandHandler(context, new FakeCurrentUser(UserId));

        // Act
        await handler.Handle(new AddFavoriteCommand { ProductId = product.Id }, CancellationToken.None);
        await handler.Handle(new AddFavoriteCommand { ProductId = product.Id }, CancellationToken.None);

        // Assert
        var favorite = await context.UserProductFavorites.SingleAsync();
        Assert.Equal(UserId, favorite.UserId);
        Assert.Equal(product.Id, favorite.ProductId);
    }

    [Fact]
    public async Task Add_MissingProduct_ThrowsNotFound()
    {
        // Arrange
        await using var context = GetInMemoryDbContext();
        var handler = new AddFavoriteCommandHandler(context, new FakeCurrentUser(UserId));

        // Act + Assert
        await Assert.ThrowsAsync<MarketNotFoundException>(() =>
            handler.Handle(new AddFavoriteCommand { ProductId = 999 }, CancellationToken.None));
    }

    [Fact]
    public async Task Add_DisabledProduct_ThrowsNotFound()
    {
        // Arrange
        await using var context = GetInMemoryDbContext();
        var product = await AddProductAsync(context, "Miš", isEnabled: false);
        var handler = new AddFavoriteCommandHandler(context, new FakeCurrentUser(UserId));

        // Act + Assert
        await Assert.ThrowsAsync<MarketNotFoundException>(() =>
            handler.Handle(new AddFavoriteCommand { ProductId = product.Id }, CancellationToken.None));
    }

    [Fact]
    public async Task Add_AfterRemove_CreatesNewRow()
    {
        // Arrange
        await using var context = GetInMemoryDbContext();
        var product = await AddProductAsync(context, "Miš");
        await AddFavoriteAsync(context, UserId, product.Id);
        var user = new FakeCurrentUser(UserId);

        // Act
        await new RemoveFavoriteCommandHandler(context, user)
            .Handle(new RemoveFavoriteCommand { ProductId = product.Id }, CancellationToken.None);
        await new AddFavoriteCommandHandler(context, user)
            .Handle(new AddFavoriteCommand { ProductId = product.Id }, CancellationToken.None);

        // Assert: the removed row stays in the table, hidden by the global filter
        Assert.Equal(1, await context.UserProductFavorites.CountAsync());
        Assert.Equal(2, await context.UserProductFavorites.IgnoreQueryFilters().CountAsync());
    }

    [Fact]
    public async Task Remove_FavoriteOfAnotherUser_ThrowsNotFound()
    {
        // Arrange
        await using var context = GetInMemoryDbContext();
        var product = await AddProductAsync(context, "Miš");
        await AddFavoriteAsync(context, OtherUserId, product.Id);
        var handler = new RemoveFavoriteCommandHandler(context, new FakeCurrentUser(UserId));

        // Act + Assert
        await Assert.ThrowsAsync<MarketNotFoundException>(() =>
            handler.Handle(new RemoveFavoriteCommand { ProductId = product.Id }, CancellationToken.None));
        Assert.Equal(1, await context.UserProductFavorites.CountAsync());
    }

    [Fact]
    public async Task List_ReturnsOnlyOwnFavorites_NewestFirst()
    {
        // Arrange
        await using var context = GetInMemoryDbContext();
        var older = await AddProductAsync(context, "Stariji");
        var newer = await AddProductAsync(context, "Noviji");
        var foreign = await AddProductAsync(context, "Tuđi");
        await AddFavoriteAsync(context, UserId, newer.Id, daysAgo: 1);
        await AddFavoriteAsync(context, UserId, older.Id, daysAgo: 5);
        await AddFavoriteAsync(context, OtherUserId, foreign.Id);
        var handler = new ListFavoritesQueryHandler(context, new FakeCurrentUser(UserId), TimeProvider.System);

        // Act
        var result = await handler.Handle(new ListFavoritesQuery(), CancellationToken.None);

        // Assert
        Assert.Equal(["Noviji", "Stariji"], result.Items.Select(x => x.Name));
    }

    [Fact]
    public async Task List_DisabledProduct_IsHiddenAndComesBack()
    {
        // Arrange
        await using var context = GetInMemoryDbContext();
        var product = await AddProductAsync(context, "Miš");
        await AddFavoriteAsync(context, UserId, product.Id);
        var handler = new ListFavoritesQueryHandler(context, new FakeCurrentUser(UserId), TimeProvider.System);

        // Act
        product.IsEnabled = false;
        await context.SaveChangesAsync();
        var whileDisabled = await handler.Handle(new ListFavoritesQuery(), CancellationToken.None);

        product.IsEnabled = true;
        await context.SaveChangesAsync();
        var afterEnabling = await handler.Handle(new ListFavoritesQuery(), CancellationToken.None);

        // Assert
        Assert.Empty(whileDisabled.Items);
        Assert.Single(afterEnabling.Items);
    }

    [Fact]
    public async Task DeleteProduct_DeletesOnlyItsOwnFavorites()
    {
        // Arrange
        await using var context = GetInMemoryDbContext();
        var deleted = await AddProductAsync(context, "Obrisani");
        var other = await AddProductAsync(context, "Drugi");
        await AddFavoriteAsync(context, UserId, deleted.Id);
        await AddFavoriteAsync(context, OtherUserId, deleted.Id);
        await AddFavoriteAsync(context, UserId, other.Id);
        var handler = new DeleteProductCommandHandler(context, new FakeCurrentUser(UserId, isAdmin: true));

        // Act
        await handler.Handle(new DeleteProductCommand { Id = deleted.Id }, CancellationToken.None);

        // Assert
        Assert.Equal(other.Id, (await context.UserProductFavorites.SingleAsync()).ProductId);
    }

    private sealed class FakeCurrentUser(int userId, bool isAdmin = false) : IAppCurrentUser
    {
        public int? UserId => userId;
        public string? Email => null;
        public bool IsAuthenticated => true;
        public bool IsAdmin => isAdmin;
        public bool IsManager => false;
        public bool IsEmployee => false;
    }
}
