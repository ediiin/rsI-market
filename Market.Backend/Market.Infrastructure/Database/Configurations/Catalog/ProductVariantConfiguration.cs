namespace Market.Infrastructure.Database.Configurations.Catalog;

public sealed class ProductVariantConfiguration : IEntityTypeConfiguration<ProductVariantEntity>
{
    public void Configure(EntityTypeBuilder<ProductVariantEntity> builder)
    {
        builder.ToTable("ProductVariants");

        builder.Property(x => x.Name)
            .IsRequired()
            .HasMaxLength(ProductVariantEntity.Constraints.NameMaxLength);

        builder.Property(x => x.Sku)
            .IsRequired()
            .HasMaxLength(ProductVariantEntity.Constraints.SkuMaxLength);

        // The same protection from simultaneous changes as for the product stock.
        builder.Property(x => x.StockQuantity)
            .IsConcurrencyToken();

        builder.HasOne(x => x.Product)
            .WithMany(x => x.Variants)
            .HasForeignKey(x => x.ProductId)
            .OnDelete(DeleteBehavior.Restrict);

        // The same name can appear only once per product; soft-deleted rows do not count.
        // Starts with ProductId, so it also covers the FK and no separate index is needed.
        builder.HasIndex(x => new { x.ProductId, x.Name })
            .IsUnique()
            .HasFilter("[IsDeleted] = 0");

        // The SKU identifies one option in the whole shop, so ProductId is not part of this index.
        builder.HasIndex(x => x.Sku)
            .IsUnique()
            .HasFilter("[IsDeleted] = 0");
    }
}
