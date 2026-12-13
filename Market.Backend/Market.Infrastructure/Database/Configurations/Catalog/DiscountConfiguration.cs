namespace Market.Infrastructure.Database.Configurations.Catalog;

public sealed class DiscountConfiguration : IEntityTypeConfiguration<DiscountEntity>
{
    public void Configure(EntityTypeBuilder<DiscountEntity> builder)
    {
        builder.ToTable("Discounts");

        builder.Property(x => x.Name)
            .IsRequired()
            .HasMaxLength(DiscountEntity.Constraints.NameMaxLength);

        // ProductId and CategoryId are nullable (int?), so both relations are optional.
        // WithMany() is empty: products and categories do not need a list of their discounts.
        builder.HasOne(x => x.Product)
            .WithMany()
            .HasForeignKey(x => x.ProductId)
            .OnDelete(DeleteBehavior.Restrict);

        builder.HasOne(x => x.Category)
            .WithMany()
            .HasForeignKey(x => x.CategoryId)
            .OnDelete(DeleteBehavior.Restrict);
    }
}
