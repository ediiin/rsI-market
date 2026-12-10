namespace Market.Infrastructure.Database.Configurations.Catalog;

public sealed class ProductImageConfiguration : IEntityTypeConfiguration<ProductImageEntity>
{
    public void Configure(EntityTypeBuilder<ProductImageEntity> builder)
    {
        builder.ToTable("ProductImages");

        builder.Property(x => x.ImageUrl)
            .IsRequired()
            .HasMaxLength(ProductImageEntity.Constraints.ImageUrlMaxLength);

        builder.HasOne(x => x.Product)
            .WithMany(x => x.Images)
            .HasForeignKey(x => x.ProductId)
            .OnDelete(DeleteBehavior.Restrict);
    }
}
