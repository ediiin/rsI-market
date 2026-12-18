using Market.Domain.Entities.B2B;

namespace Market.Infrastructure.Database.Configurations.B2B;

public sealed class B2BQuoteStatusHistoryConfiguration : IEntityTypeConfiguration<B2BQuoteStatusHistoryEntity>
{
    public void Configure(EntityTypeBuilder<B2BQuoteStatusHistoryEntity> builder)
    {
        builder.ToTable("B2BQuoteStatusHistories");

        // Optional (string? in the entity).
        builder.Property(x => x.Note)
            .HasMaxLength(B2BQuoteStatusHistoryEntity.Constraints.NoteMaxLength);

        builder.HasOne(x => x.B2BQuote)
            .WithMany(x => x.StatusHistory)
            .HasForeignKey(x => x.B2BQuoteId)
            .OnDelete(DeleteBehavior.Restrict);

        builder.HasOne(x => x.ChangedByUser)
            .WithMany()
            .HasForeignKey(x => x.ChangedByUserId)
            .OnDelete(DeleteBehavior.Restrict);
    }
}
