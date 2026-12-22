using Market.Application.Abstractions;
using Market.Domain.Entities.B2B;
using Market.Domain.Entities.Buyback;
using Market.Domain.Entities.Finance;
using Market.Domain.Entities.Sales;
using Market.Domain.Entities.Settings;

namespace Market.Infrastructure.Database;

public partial class DatabaseContext : DbContext, IAppDbContext
{
    public DbSet<ProductCategoryEntity> ProductCategories => Set<ProductCategoryEntity>();
    public DbSet<ProductEntity> Products => Set<ProductEntity>();
    public DbSet<PromotionEntity> Promotions => Set<PromotionEntity>();
    public DbSet<StockMovementEntity> StockMovements => Set<StockMovementEntity>();
    public DbSet<ProductImageEntity> ProductImages => Set<ProductImageEntity>();
    public DbSet<ProductSpecificationEntity> ProductSpecifications => Set<ProductSpecificationEntity>();
    public DbSet<ProductVariantEntity> ProductVariants => Set<ProductVariantEntity>();
    public DbSet<ProductVariantAttributeEntity> ProductVariantAttributes => Set<ProductVariantAttributeEntity>();
    public DbSet<TagEntity> Tags => Set<TagEntity>();
    public DbSet<ProductTagEntity> ProductTags => Set<ProductTagEntity>();
    public DbSet<DiscountEntity> Discounts => Set<DiscountEntity>();
    public DbSet<ReviewEntity> Reviews => Set<ReviewEntity>();
    public DbSet<ReviewReactionEntity> ReviewReactions => Set<ReviewReactionEntity>();
    public DbSet<UserProductFavoriteEntity> UserProductFavorites => Set<UserProductFavoriteEntity>();
    public DbSet<MarketUserEntity> Users => Set<MarketUserEntity>();
    public DbSet<RefreshTokenEntity> RefreshTokens => Set<RefreshTokenEntity>();
    public DbSet<PasswordResetTokenEntity> PasswordResetTokens => Set<PasswordResetTokenEntity>();

    public DbSet<OrderEntity> Orders => Set<OrderEntity>();
    public DbSet<OrderItemEntity> OrderItems => Set<OrderItemEntity>();
    public DbSet<OrderStatusHistoryEntity> OrderStatusHistories => Set<OrderStatusHistoryEntity>();
    public DbSet<PaymentEntity> Payments => Set<PaymentEntity>();
    public DbSet<CartEntity> Carts => Set<CartEntity>();
    public DbSet<CartItemEntity> CartItems => Set<CartItemEntity>();

    public DbSet<CurrencyEntity> Currencies => Set<CurrencyEntity>();
    public DbSet<ExchangeRateEntity> ExchangeRates => Set<ExchangeRateEntity>();

    public DbSet<UserAddressEntity> UserAddresses => Set<UserAddressEntity>();

    public DbSet<BuybackRequestEntity> BuybackRequests => Set<BuybackRequestEntity>();
    public DbSet<BuybackPhotoEntity> BuybackPhotos => Set<BuybackPhotoEntity>();
    public DbSet<AppointmentEntity> Appointments => Set<AppointmentEntity>();
    public DbSet<BuybackAppraisalEntity> BuybackAppraisals => Set<BuybackAppraisalEntity>();
    public DbSet<BuybackStatusHistoryEntity> BuybackStatusHistories => Set<BuybackStatusHistoryEntity>();

    public DbSet<B2BQuoteEntity> B2BQuotes => Set<B2BQuoteEntity>();
    public DbSet<B2BQuoteItemEntity> B2BQuoteItems => Set<B2BQuoteItemEntity>();
    public DbSet<B2BQuoteStatusHistoryEntity> B2BQuoteStatusHistories => Set<B2BQuoteStatusHistoryEntity>();

    public DbSet<ShopSettingsEntity> ShopSettings => Set<ShopSettingsEntity>();

    private readonly TimeProvider _clock;
    public DatabaseContext(DbContextOptions<DatabaseContext> options, TimeProvider clock) : base(options)
    {
        _clock = clock;
    }
}
