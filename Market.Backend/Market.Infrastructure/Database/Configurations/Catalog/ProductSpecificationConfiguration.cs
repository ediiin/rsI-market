namespace Market.Infrastructure.Database.Configurations.Catalog;

public sealed class ProductSpecificationConfiguration : IEntityTypeConfiguration<ProductSpecificationEntity>
{
    public void Configure(EntityTypeBuilder<ProductSpecificationEntity> builder)
    {
        builder.ToTable("ProductSpecifications");

        builder.Property(x => x.Name)
            .IsRequired()
            .HasMaxLength(ProductSpecificationEntity.Constraints.NameMaxLength);

        builder.Property(x => x.Value)
            .IsRequired()
            .HasMaxLength(ProductSpecificationEntity.Constraints.ValueMaxLength);

        builder.HasOne(x => x.Product)
            .WithMany(x => x.Specifications)
            .HasForeignKey(x => x.ProductId)
            .OnDelete(DeleteBehavior.Restrict);

        // The same name can appear only once per product; soft-deleted rows do not count.
        // Starts with ProductId, so it also covers the FK and no separate index is needed.
        builder.HasIndex(x => new { x.ProductId, x.Name })
            .IsUnique()
            .HasFilter("[IsDeleted] = 0");
    }
}
