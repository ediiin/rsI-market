using Market.Domain.Entities.Buyback;

namespace Market.Infrastructure.Database.Configurations.Buyback;

public sealed class BuybackPhotoConfiguration : IEntityTypeConfiguration<BuybackPhotoEntity>
{
    public void Configure(EntityTypeBuilder<BuybackPhotoEntity> builder)
    {
        builder.ToTable("BuybackPhotos");

        builder.Property(x => x.ImageUrl)
            .IsRequired()
            .HasMaxLength(BuybackPhotoEntity.Constraints.ImageUrlMaxLength);

        builder.HasOne(x => x.BuybackRequest)
            .WithMany(x => x.Photos)
            .HasForeignKey(x => x.BuybackRequestId)
            .OnDelete(DeleteBehavior.Restrict);
    }
}
