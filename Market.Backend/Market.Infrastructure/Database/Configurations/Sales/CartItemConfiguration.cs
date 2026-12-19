using Market.Domain.Entities.Sales;

namespace Market.Infrastructure.Database.Configurations.Sales;

public sealed class CartItemConfiguration : IEntityTypeConfiguration<CartItemEntity>
{
    public void Configure(EntityTypeBuilder<CartItemEntity> builder)
    {
        builder.ToTable("CartItems");

        // Concurrency token: two additions at the same time cannot overwrite each other's quantity (409).
        builder.Property(x => x.Quantity)
            .IsConcurrencyToken();

        builder.HasOne(x => x.Cart)
            .WithMany(x => x.Items)
            .HasForeignKey(x => x.CartId)
            .OnDelete(DeleteBehavior.Restrict);

        // Soft delete never reaches these two rules: DeleteProductCommandHandler and
        // DeleteProductVariantCommandHandler remove the items from all carts.
        builder.HasOne(x => x.Product)
            .WithMany()
            .HasForeignKey(x => x.ProductId)
            .OnDelete(DeleteBehavior.Restrict);

        builder.HasOne(x => x.ProductVariant)
            .WithMany()
            .HasForeignKey(x => x.ProductVariantId)
            .OnDelete(DeleteBehavior.Restrict);

        // The same product and option is one item. SQL Server treats two NULL options as equal, which is what we want.
        builder.HasIndex(x => new { x.CartId, x.ProductId, x.ProductVariantId })
            .IsUnique()
            .HasFilter("[IsDeleted] = 0");
    }
}
