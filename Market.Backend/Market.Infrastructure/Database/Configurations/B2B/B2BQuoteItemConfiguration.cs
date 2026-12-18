using Market.Domain.Entities.B2B;

namespace Market.Infrastructure.Database.Configurations.B2B;

public sealed class B2BQuoteItemConfiguration : IEntityTypeConfiguration<B2BQuoteItemEntity>
{
    public void Configure(EntityTypeBuilder<B2BQuoteItemEntity> builder)
    {
        builder.ToTable("B2BQuoteItems");

        builder.HasOne(x => x.B2BQuote)
            .WithMany(x => x.Items)
            .HasForeignKey(x => x.B2BQuoteId)
            .OnDelete(DeleteBehavior.Restrict);

        // Soft delete never reaches this rule, so it is also checked in DeleteProductCommandHandler.
        builder.HasOne(x => x.Product)
            .WithMany()
            .HasForeignKey(x => x.ProductId)
            .OnDelete(DeleteBehavior.Restrict);

        // Optional (int? in the entity). The same rule is also checked in DeleteProductVariantCommandHandler.
        builder.HasOne(x => x.ProductVariant)
            .WithMany()
            .HasForeignKey(x => x.ProductVariantId)
            .OnDelete(DeleteBehavior.Restrict);
    }
}
