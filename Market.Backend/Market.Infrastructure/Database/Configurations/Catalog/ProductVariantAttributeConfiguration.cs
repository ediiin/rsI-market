namespace Market.Infrastructure.Database.Configurations.Catalog;

public sealed class ProductVariantAttributeConfiguration : IEntityTypeConfiguration<ProductVariantAttributeEntity>
{
    public void Configure(EntityTypeBuilder<ProductVariantAttributeEntity> builder)
    {
        builder.ToTable("ProductVariantAttributes");

        builder.Property(x => x.Name)
            .IsRequired()
            .HasMaxLength(ProductVariantAttributeEntity.Constraints.NameMaxLength);

        builder.Property(x => x.Value)
            .IsRequired()
            .HasMaxLength(ProductVariantAttributeEntity.Constraints.ValueMaxLength);

        builder.HasOne(x => x.ProductVariant)
            .WithMany(x => x.Attributes)
            .HasForeignKey(x => x.ProductVariantId)
            .OnDelete(DeleteBehavior.Restrict);

        // The same name can appear only once per option; soft-deleted rows do not count.
        // Starts with ProductVariantId, so it also covers the FK and no separate index is needed.
        builder.HasIndex(x => new { x.ProductVariantId, x.Name })
            .IsUnique()
            .HasFilter("[IsDeleted] = 0");
    }
}
