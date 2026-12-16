using Market.Domain.Entities.Buyback;

namespace Market.Infrastructure.Database.Configurations.Buyback;

public sealed class BuybackAppraisalConfiguration : IEntityTypeConfiguration<BuybackAppraisalEntity>
{
    public void Configure(EntityTypeBuilder<BuybackAppraisalEntity> builder)
    {
        builder.ToTable("BuybackAppraisals");

        // Optional (string? in the entity).
        builder.Property(x => x.Note)
            .HasMaxLength(BuybackAppraisalEntity.Constraints.NoteMaxLength);

        builder.HasOne(x => x.BuybackRequest)
            .WithOne(x => x.Appraisal)
            .HasForeignKey<BuybackAppraisalEntity>(x => x.BuybackRequestId)
            .OnDelete(DeleteBehavior.Restrict);

        builder.HasOne(x => x.AppraisedByUser)
            .WithMany()
            .HasForeignKey(x => x.AppraisedByUserId)
            .OnDelete(DeleteBehavior.Restrict);

        // One appraisal per request.
        builder.HasIndex(x => x.BuybackRequestId)
            .IsUnique()
            .HasFilter("[IsDeleted] = 0");
    }
}
