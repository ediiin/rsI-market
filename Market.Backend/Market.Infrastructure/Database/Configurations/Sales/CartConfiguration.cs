using Market.Domain.Entities.Sales;

namespace Market.Infrastructure.Database.Configurations.Sales;

public sealed class CartConfiguration : IEntityTypeConfiguration<CartEntity>
{
    public void Configure(EntityTypeBuilder<CartEntity> builder)
    {
        builder.ToTable("Carts");

        builder.HasOne(x => x.MarketUser)
            .WithMany()
            .HasForeignKey(x => x.MarketUserId)
            .OnDelete(DeleteBehavior.Restrict);

        // One cart per user.
        builder.HasIndex(x => x.MarketUserId)
            .IsUnique()
            .HasFilter("[IsDeleted] = 0");
    }
}
