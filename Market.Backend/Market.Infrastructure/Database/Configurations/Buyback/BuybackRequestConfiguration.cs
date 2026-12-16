using Market.Domain.Entities.Buyback;

namespace Market.Infrastructure.Database.Configurations.Buyback;

public sealed class BuybackRequestConfiguration : IEntityTypeConfiguration<BuybackRequestEntity>
{
    public void Configure(EntityTypeBuilder<BuybackRequestEntity> builder)
    {
        builder.ToTable("BuybackRequests");

        builder.Property(x => x.ReferenceNumber)
            .IsRequired()
            .HasMaxLength(BuybackRequestEntity.Constraints.ReferenceNumberMaxLength);

        builder.Property(x => x.DeviceName)
            .IsRequired()
            .HasMaxLength(BuybackRequestEntity.Constraints.DeviceNameMaxLength);

        // Optional (string? in the entity).
        builder.Property(x => x.Brand)
            .HasMaxLength(BuybackRequestEntity.Constraints.BrandMaxLength);

        builder.Property(x => x.Description)
            .IsRequired()
            .HasMaxLength(BuybackRequestEntity.Constraints.DescriptionMaxLength);

        // Concurrency token: two users cannot change the status of the same request at the same time (409).
        builder.Property(x => x.Status)
            .IsConcurrencyToken();

        builder.HasOne(x => x.MarketUser)
            .WithMany()
            .HasForeignKey(x => x.MarketUserId)
            .OnDelete(DeleteBehavior.Restrict);

        builder.HasOne(x => x.ProductCategory)
            .WithMany()
            .HasForeignKey(x => x.ProductCategoryId)
            .OnDelete(DeleteBehavior.Restrict);

        builder.HasIndex(x => x.ReferenceNumber)
            .IsUnique()
            .HasFilter("[IsDeleted] = 0");
    }
}
