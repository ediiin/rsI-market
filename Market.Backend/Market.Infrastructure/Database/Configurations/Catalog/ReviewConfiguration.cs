namespace Market.Infrastructure.Database.Configurations.Catalog;

public sealed class ReviewConfiguration : IEntityTypeConfiguration<ReviewEntity>
{
    public void Configure(EntityTypeBuilder<ReviewEntity> builder)
    {
        builder.ToTable("Reviews");

        builder.Property(x => x.Comment)
            .HasMaxLength(ReviewEntity.Constraints.CommentMaxLength);

        builder.HasOne(x => x.Product)
            .WithMany(x => x.Reviews)
            .HasForeignKey(x => x.ProductId)
            .OnDelete(DeleteBehavior.Restrict);

        // WithMany() is empty: a user does not need a list of their reviews.
        builder.HasOne(x => x.MarketUser)
            .WithMany()
            .HasForeignKey(x => x.MarketUserId)
            .OnDelete(DeleteBehavior.Restrict);

        // One review per customer and product; soft-deleted rows do not count,
        // so a customer who deleted their review can write a new one.
        builder.HasIndex(x => new { x.ProductId, x.MarketUserId })
            .IsUnique()
            .HasFilter("[IsDeleted] = 0");
    }
}
