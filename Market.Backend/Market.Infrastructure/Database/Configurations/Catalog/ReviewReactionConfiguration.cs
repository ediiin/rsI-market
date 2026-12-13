namespace Market.Infrastructure.Database.Configurations.Catalog;

public sealed class ReviewReactionConfiguration : IEntityTypeConfiguration<ReviewReactionEntity>
{
    public void Configure(EntityTypeBuilder<ReviewReactionEntity> builder)
    {
        builder.ToTable("ReviewReactions");

        builder.HasOne(x => x.Review)
            .WithMany(x => x.Reactions)
            .HasForeignKey(x => x.ReviewId)
            .OnDelete(DeleteBehavior.Restrict);

        // WithMany() is empty: a user does not need a list of their reactions.
        builder.HasOne(x => x.MarketUser)
            .WithMany()
            .HasForeignKey(x => x.MarketUserId)
            .OnDelete(DeleteBehavior.Restrict);

        // One reaction per user and review; soft-deleted rows do not count,
        // so a user who removed their reaction can react again.
        builder.HasIndex(x => new { x.ReviewId, x.MarketUserId })
            .IsUnique()
            .HasFilter("[IsDeleted] = 0");
    }
}
