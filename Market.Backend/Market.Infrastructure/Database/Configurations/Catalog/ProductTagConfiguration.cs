namespace Market.Infrastructure.Database.Configurations.Catalog;

public sealed class ProductTagConfiguration : IEntityTypeConfiguration<ProductTagEntity>
{
    public void Configure(EntityTypeBuilder<ProductTagEntity> builder)
    {
        builder.ToTable("ProductTags");

        builder.HasOne(x => x.Product)
            .WithMany(x => x.ProductTags)
            .HasForeignKey(x => x.ProductId)
            .OnDelete(DeleteBehavior.Restrict);

        builder.HasOne(x => x.Tag)
            .WithMany(x => x.ProductTags)
            .HasForeignKey(x => x.TagId)
            .OnDelete(DeleteBehavior.Restrict);

        // A product can have the same tag only once; soft-deleted rows do not count,
        // so a removed tag can be added again.
        builder.HasIndex(x => new { x.ProductId, x.TagId })
            .IsUnique()
            .HasFilter("[IsDeleted] = 0");
    }
}

