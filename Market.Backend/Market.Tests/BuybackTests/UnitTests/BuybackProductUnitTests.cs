using Market.Application.Abstractions;
using Market.Application.Common.Exceptions;
using Market.Application.Modules.Buyback.BuybackRequests.Commands.CreateProduct;
using Market.Application.Modules.Buyback.BuybackRequests.Queries.GetById;
using Market.Domain.Entities.Buyback;
using Market.Domain.Entities.Catalog;
using Market.Domain.Entities.Identity;
using Microsoft.Extensions.Time.Testing;

namespace Market.Tests.BuybackTests.UnitTests;

/// <summary>
/// Putting a bought item up for sale: only the staff, only a completed request, only once, always with photos.
/// </summary>
public class BuybackProductUnitTests
{
    private const int EmployeeId = 100;

    private static readonly byte[] Png = [0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A, 0x00];

    private readonly FakeTimeProvider _clock = new(new DateTimeOffset(2026, 12, 17, 12, 0, 0, TimeSpan.Zero));

    // One database per test; every context below is a new request to the same database.
    private readonly string _databaseName = Guid.NewGuid().ToString();

    private readonly FakeFileStorage _storage = new();

    private DatabaseContext NewContext()
    {
        var options = new DbContextOptionsBuilder<DatabaseContext>()
            .UseInMemoryDatabase(_databaseName)
            .Options;

        return new DatabaseContext(options, _clock);
    }

    private async Task<BuybackRequestEntity> AddRequestAsync(BuybackStatus status = BuybackStatus.Completed,
        bool isCategoryEnabled = true, string referenceNumber = "BUY-TEST-1")
    {
        await using var context = NewContext();
        var request = new BuybackRequestEntity
        {
            ReferenceNumber = referenceNumber, DeviceName = "ps5", Brand = "Sony", Description = "Ispravno", CustomerConditionGrade = 5, Status = status,
            MarketUser = new MarketUserEntity { Firstname = "Nina", Lastname = "Kupac", Email = $"{referenceNumber}@test.local", PasswordHash = "x" },
            ProductCategory = new ProductCategoryEntity { Name = "Konzole", IsEnabled = isCategoryEnabled },
            Appraisal = new BuybackAppraisalEntity { AppraisedByUserId = EmployeeId, ConditionGrade = 4, FinalPrice = 350m, PayoutMethod = PayoutMethod.Cash }
        };
        context.BuybackRequests.Add(request);
        await context.SaveChangesAsync();

        return request;
    }

    private static CreateBuybackProductCommand NewCommand(int id, int photoCount = 2)
    {
        return new CreateBuybackProductCommand
        {
            Id = id,
            Name = " PlayStation 5 Slim ",
            Price = 450m,
            Description = " Očuvan, uz njega ide kontroler ",
            WarrantyMonths = 6,
            Photos = Enumerable.Range(0, photoCount)
                .Select(_ => new CreateBuybackProductCommandPhoto { Content = Png, ContentType = "image/png" })
                .ToList()
        };
    }

    private async Task<int> CreateProductAsync(int id, FakeUser? user = null)
    {
        await using var context = NewContext();
        return await new CreateBuybackProductCommandHandler(context, user ?? new FakeUser(EmployeeId), _storage, _clock)
            .Handle(NewCommand(id), CancellationToken.None);
    }

    [Fact]
    public async Task CreateProduct_SavesUsedProductImagesStockAndHistory()
    {
        // Arrange
        var request = await AddRequestAsync();

        // Act
        var productId = await CreateProductAsync(request.Id);

        // Assert
        await using var context = NewContext();
        var product = await context.Products.Include(x => x.Images).SingleAsync(x => x.Id == productId);
        Assert.Equal("PlayStation 5 Slim", product.Name);
        Assert.Equal("Očuvan, uz njega ide kontroler", product.Description);
        Assert.Equal(450m, product.Price);
        Assert.Equal(6, product.WarrantyMonths);
        Assert.Equal("Sony", product.Brand);
        Assert.Equal("BUY-TEST-1", product.Sku);
        Assert.Equal(request.ProductCategoryId, product.CategoryId);
        Assert.Equal(ProductCondition.Used, product.Condition);
        Assert.Equal(4, product.ConditionGrade); // from the check in the store, not the customer's 5
        Assert.True(product.IsEnabled);
        Assert.Equal(request.Id, product.SourceBuybackRequestId);

        Assert.Equal(2, product.Images.Count);
        Assert.Equal(_storage.Files[0], Assert.Single(product.Images, x => x.IsMain).ImageUrl);
        Assert.Equal(_storage.Files[0], product.ImageUrl);

        Assert.Equal(1, product.StockQuantity);
        var movement = await context.StockMovements.SingleAsync();
        Assert.Equal(StockMovementType.Buyback, movement.Type);
        Assert.Equal(1, movement.Quantity);
        Assert.Equal(1, movement.StockAfter);
        Assert.Equal(EmployeeId, movement.CreatedByUserId);

        Assert.Equal(BuybackStatus.Listed, (await context.BuybackRequests.SingleAsync()).Status);
        var history = await context.BuybackStatusHistories.SingleAsync();
        Assert.Equal(BuybackStatus.Listed, history.Status);
        Assert.Equal(EmployeeId, history.ChangedByUserId);
    }

    [Fact]
    public async Task CreateProduct_ProductIdIsInRequestDetails()
    {
        // Arrange
        var request = await AddRequestAsync();
        var query = new GetBuybackRequestByIdQuery { Id = request.Id };

        // Act
        await using var context = NewContext();
        var handler = new GetBuybackRequestByIdQueryHandler(context, new FakeUser(EmployeeId));
        var before = await handler.Handle(query, CancellationToken.None);
        var productId = await CreateProductAsync(request.Id);
        var after = await handler.Handle(query, CancellationToken.None);

        // Assert
        Assert.Null(before.ProductId);
        Assert.Equal(productId, after.ProductId);
    }

    [Fact]
    public async Task CreateProduct_TwoUsedItems_CanHaveTheSameName()
    {
        // Arrange
        var first = await AddRequestAsync();
        var second = await AddRequestAsync(referenceNumber: "BUY-TEST-2");

        // Act
        await CreateProductAsync(first.Id);
        await CreateProductAsync(second.Id);

        // Assert
        await using var context = NewContext();
        Assert.Equal(["BUY-TEST-1", "BUY-TEST-2"],
            await context.Products.Where(x => x.Name == "PlayStation 5 Slim").OrderBy(x => x.Id).Select(x => x.Sku).ToListAsync());
    }

    [Theory]
    [InlineData(BuybackStatus.Submitted)]
    [InlineData(BuybackStatus.AppointmentScheduled)]
    [InlineData(BuybackStatus.Rejected)]
    [InlineData(BuybackStatus.Cancelled)]
    [InlineData(BuybackStatus.Listed)]
    public async Task CreateProduct_NotCompleted_ThrowsAndSavesNoPhotos(BuybackStatus status)
    {
        // Arrange
        var request = await AddRequestAsync(status);

        // Act
        var ex = await Assert.ThrowsAsync<MarketBusinessRuleException>(() => CreateProductAsync(request.Id));

        // Assert
        Assert.Equal("buyback.product.notCompleted", ex.Code);
        Assert.Empty(_storage.Files);
    }

    [Fact]
    public async Task CreateProduct_DisabledCategoryCustomerOrUnknownId_Throws()
    {
        // Arrange
        var request = await AddRequestAsync(isCategoryEnabled: false);

        // Act + Assert
        var disabled = await Assert.ThrowsAsync<MarketBusinessRuleException>(() => CreateProductAsync(request.Id));
        Assert.Equal("product.category.disabled", disabled.Code);
        await Assert.ThrowsAsync<MarketForbiddenException>(() => CreateProductAsync(request.Id, new FakeUser(request.MarketUserId, isEmployee: false)));
        await Assert.ThrowsAsync<MarketNotFoundException>(() => CreateProductAsync(999));
    }

    [Fact]
    public async Task CreateProduct_SecondPhotoFails_DeletesTheFirstAndSavesNothing()
    {
        // Arrange
        var request = await AddRequestAsync();
        _storage.FailOnSave = 2;

        // Act + Assert
        await Assert.ThrowsAsync<IOException>(() => CreateProductAsync(request.Id));
        Assert.Empty(_storage.Files);
        Assert.Equal(1, _storage.DeletedCount);

        await using var context = NewContext();
        Assert.False(await context.Products.AnyAsync());
        Assert.Equal(BuybackStatus.Completed, (await context.BuybackRequests.SingleAsync()).Status);
    }

    [Theory]
    [InlineData(0, false)]
    [InlineData(1, true)]
    [InlineData(8, true)]
    [InlineData(9, false)]
    public void Validator_PhotoCount_MustBeOneToEight(int count, bool isValid)
    {
        // Act
        var result = new CreateBuybackProductCommandValidator().Validate(NewCommand(1, count));

        // Assert
        Assert.Equal(isValid, result.IsValid);
        Assert.All(result.Errors, e => Assert.Equal("Photos", e.PropertyName));
    }

    [Fact]
    public void Validator_WrongValues_ReturnsErrorForEveryField()
    {
        // Arrange: a text file declared as PNG
        var command = new CreateBuybackProductCommand
        {
            Id = 1, Name = " ", Price = 0, Description = new string('a', 1001), WarrantyMonths = 61,
            Photos = [new CreateBuybackProductCommandPhoto { Content = "this is text"u8.ToArray(), ContentType = "image/png" }]
        };

        // Act
        var result = new CreateBuybackProductCommandValidator().Validate(command);

        // Assert
        Assert.Equal(["Name", "Price", "Description", "WarrantyMonths", "Photos"], result.Errors.Select(x => x.PropertyName));
    }

    private sealed class FakeUser(int userId, bool isEmployee = true) : IAppCurrentUser
    {
        public int? UserId => userId;
        public string? Email => null;
        public bool IsAuthenticated => true;
        public bool IsAdmin => false;
        public bool IsManager => false;
        public bool IsEmployee => isEmployee;
    }

    /// <summary>Remembers the files instead of writing them to the disk.</summary>
    private sealed class FakeFileStorage : IFileStorage
    {
        public List<string> Files { get; } = [];
        public int DeletedCount { get; private set; }

        /// <summary>Which save throws, e.g. 3 = the third one. 0 = none.</summary>
        public int FailOnSave { get; set; }

        private int _saveCount;

        public Task<string> SaveAsync(Stream content, string folder, string extension, CancellationToken ct = default)
        {
            _saveCount++;
            if (_saveCount == FailOnSave)
                throw new IOException("Disk is full.");

            var url = $"/uploads/{folder}/{_saveCount}{extension}";
            Files.Add(url);
            return Task.FromResult(url);
        }

        public Task DeleteAsync(string relativeUrl, CancellationToken ct = default)
        {
            Files.Remove(relativeUrl);
            DeletedCount++;
            return Task.CompletedTask;
        }
    }
}
