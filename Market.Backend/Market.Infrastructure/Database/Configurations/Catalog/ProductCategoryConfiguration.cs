namespace Market.Infrastructure.Database.Configurations.Catelog;

public class ProductCategoryConfiguration : IEntityTypeConfiguration<ProductCategoryEntity>
{
    public void Configure(EntityTypeBuilder<ProductCategoryEntity> builder)
    {
        builder
            .ToTable("ProductCategories");

        builder
            .Property(x => x.Name)
            .IsRequired()
            .HasMaxLength(ProductCategoryEntity.Constraints.NameMaxLength);

        builder
            .Property(x => x.IsEnabled)
            .IsRequired();

        // Self-reference: a category points to another row of the same table (decision D4).
        // Restrict — the database rejects a hard DELETE of a category that still has subcategories.
        // Soft delete never reaches this FK, so DeleteProductCategoryCommandHandler checks the same rule.
        builder
            .HasOne(x => x.ParentCategory)
            .WithMany(x => x.Subcategories)
            .HasForeignKey(x => x.ParentCategoryId)
            .OnDelete(DeleteBehavior.Restrict);

    }
}
