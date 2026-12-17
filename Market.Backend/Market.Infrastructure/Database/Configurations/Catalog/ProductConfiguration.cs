namespace Market.Infrastructure.Database.Configurations.Catelog;

public class ProductConfiguration : IEntityTypeConfiguration<ProductEntity>
{
    public void Configure(EntityTypeBuilder<ProductEntity> builder)
    {
        builder
            .ToTable("Products");

        builder
            .Property(x => x.Name)
            .IsRequired()
            .HasMaxLength(ProductEntity.Constraints.NameMaxLength);

        builder
            .Property(x => x.Description)
            .HasMaxLength(ProductEntity.Constraints.DescriptionMaxLength);

        builder
            .Property(x => x.Price)
            .HasPrecision(18, 2);

        // Concurrency token: an UPDATE succeeds only if the stock is still the one we read.
        // If somebody changed it in the meantime, EF throws DbUpdateConcurrencyException (409).
        builder
            .Property(x => x.StockQuantity)
            .IsRequired()
            .IsConcurrencyToken();

        builder
            .Property(x => x.ImageUrl)
            .HasMaxLength(ProductEntity.Constraints.ImageUrlMaxLength);

        builder
            .Property(x => x.Brand)
            .HasMaxLength(ProductEntity.Constraints.BrandMaxLength);

        builder
            .Property(x => x.Sku)
            .IsRequired()
            .HasMaxLength(ProductEntity.Constraints.SkuMaxLength);

        // SKU is unique like the name: the handlers check it first (409), the index is the last guard.
        builder
            .HasIndex(x => x.Sku)
            .IsUnique()
            .HasFilter("[IsDeleted] = 0");

        // Names of new products are unique (the create/update handlers check it first and return 409;
        // this index is the last guard for two simultaneous requests).
        // Used products ([Condition] = 2) are left out: every used item is different, but two can have the same name.
        // Unique only among non-deleted products: a soft-deleted product keeps its row,
        // and without the filter its name could never be used again.
        // The default SQL Server collation is case-insensitive, like the check in the handlers.
        builder
            .HasIndex(x => x.Name)
            .IsUnique()
            .HasFilter("[IsDeleted] = 0 AND [Condition] = 1");

        builder
            .HasOne(x => x.Category)
            .WithMany(x => x.Products)
            .HasForeignKey(x => x.CategoryId)
            // Restrict — the database rejects a hard DELETE of a category that still has products.
            // Soft delete (IsDeleted = true) is an UPDATE and never reaches this FK rule,
            // so the same rule is also checked in DeleteProductCategoryCommandHandler.
            .OnDelete(DeleteBehavior.Restrict);

        // One product per buyback request. Most products have no request, so NULL is left out of the index.
        builder
            .HasOne(x => x.SourceBuybackRequest)
            .WithOne(x => x.Product)
            .HasForeignKey<ProductEntity>(x => x.SourceBuybackRequestId)
            .OnDelete(DeleteBehavior.Restrict);

        builder
            .HasIndex(x => x.SourceBuybackRequestId)
            .IsUnique()
            .HasFilter("[IsDeleted] = 0 AND [SourceBuybackRequestId] IS NOT NULL");
    }
}