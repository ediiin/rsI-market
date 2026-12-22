using Market.Domain.Entities.B2B;
using Market.Domain.Entities.Buyback;
using Market.Domain.Entities.Finance;
using Market.Domain.Entities.Sales;
using Market.Domain.Entities.Settings;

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
    DbSet<PaymentEntity> Payments { get; }
    DbSet<CartEntity> Carts { get; }
    DbSet<CartItemEntity> CartItems { get; }

    DbSet<CurrencyEntity> Currencies { get; }
    DbSet<ExchangeRateEntity> ExchangeRates { get; }

    DbSet<UserAddressEntity> UserAddresses { get; }

    DbSet<BuybackRequestEntity> BuybackRequests { get; }
    DbSet<BuybackPhotoEntity> BuybackPhotos { get; }
    DbSet<AppointmentEntity> Appointments { get; }
    DbSet<BuybackAppraisalEntity> BuybackAppraisals { get; }
    DbSet<BuybackStatusHistoryEntity> BuybackStatusHistories { get; }

    DbSet<B2BQuoteEntity> B2BQuotes { get; }
    DbSet<B2BQuoteItemEntity> B2BQuoteItems { get; }
    DbSet<B2BQuoteStatusHistoryEntity> B2BQuoteStatusHistories { get; }

    DbSet<ShopSettingsEntity> ShopSettings { get; }

    Task<int> SaveChangesAsync(CancellationToken ct);
}
