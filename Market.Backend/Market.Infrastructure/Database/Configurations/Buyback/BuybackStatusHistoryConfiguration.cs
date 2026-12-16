using Market.Domain.Entities.Buyback;

namespace Market.Infrastructure.Database.Configurations.Buyback;

public sealed class BuybackStatusHistoryConfiguration : IEntityTypeConfiguration<BuybackStatusHistoryEntity>
{
    public void Configure(EntityTypeBuilder<BuybackStatusHistoryEntity> builder)
    {
        builder.ToTable("BuybackStatusHistories");

        // Optional (string? in the entity).
        builder.Property(x => x.Note)
            .HasMaxLength(BuybackStatusHistoryEntity.Constraints.NoteMaxLength);

        builder.HasOne(x => x.BuybackRequest)
            .WithMany(x => x.StatusHistory)
            .HasForeignKey(x => x.BuybackRequestId)
            .OnDelete(DeleteBehavior.Restrict);

        builder.HasOne(x => x.ChangedByUser)
            .WithMany()
            .HasForeignKey(x => x.ChangedByUserId)
            .OnDelete(DeleteBehavior.Restrict);
    }
}
