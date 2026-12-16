using Market.Domain.Entities.Finance;
using Market.Domain.Entities.Sales;

namespace Market.Application.Abstractions;

// Application layer
public interface IAppDbContext
{
    DbSet<ProductEntity> Products { get; }
    DbSet<ProductCategoryEntity> ProductCategories { get; }
    DbSet<PromotionEntity> Promotions { get; }
    DbSet<StockMovementEntity> StockMovements { get; }
    DbSet<ProductImageEntity> ProductImages { get; }
    DbSet<ProductSpecificationEntity> ProductSpecifications { get; }
    DbSet<ProductVariantEntity> ProductVariants { get; }
    DbSet<ProductVariantAttributeEntity> ProductVariantAttributes { get; }
    DbSet<TagEntity> Tags { get; }
    DbSet<ProductTagEntity> ProductTags { get; }
    DbSet<DiscountEntity> Discounts { get; }
    DbSet<ReviewEntity> Reviews { get; }
    DbSet<ReviewReactionEntity> ReviewReactions { get; }
    DbSet<UserProductFavoriteEntity> UserProductFavorites { get; }
    DbSet<MarketUserEntity> Users { get; }
    DbSet<RefreshTokenEntity> RefreshTokens { get; }
    DbSet<PasswordResetTokenEntity> PasswordResetTokens { get; }

    DbSet<OrderEntity> Orders{ get; }
    DbSet<OrderItemEntity> OrderItems { get; }
    DbSet<OrderStatusHistoryEntity> OrderStatusHistories { get; }

    DbSet<CurrencyEntity> Currencies { get; }
    DbSet<ExchangeRateEntity> ExchangeRates { get; }

    DbSet<UserAddressEntity> UserAddresses { get; }

    Task<int> SaveChangesAsync(CancellationToken ct);
}
