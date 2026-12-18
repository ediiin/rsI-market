using Market.Domain.Entities.B2B;

namespace Market.Infrastructure.Database.Configurations.B2B;

public sealed class B2BQuoteConfiguration : IEntityTypeConfiguration<B2BQuoteEntity>
{
    public void Configure(EntityTypeBuilder<B2BQuoteEntity> builder)
    {
        builder.ToTable("B2BQuotes");

        builder.Property(x => x.ReferenceNumber)
            .IsRequired()
            .HasMaxLength(B2BQuoteEntity.Constraints.ReferenceNumberMaxLength);

        builder.Property(x => x.CompanyName)
            .IsRequired()
            .HasMaxLength(B2BQuoteEntity.Constraints.CompanyNameMaxLength);

        builder.Property(x => x.CompanyIdNumber)
            .IsRequired()
            .HasMaxLength(B2BQuoteEntity.Constraints.CompanyIdNumberLength);

        builder.Property(x => x.ContactName)
            .IsRequired()
            .HasMaxLength(B2BQuoteEntity.Constraints.ContactNameMaxLength);

        builder.Property(x => x.ContactPhone)
            .IsRequired()
            .HasMaxLength(B2BQuoteEntity.Constraints.ContactPhoneMaxLength);

        // Optional (string? in the entity).
        builder.Property(x => x.Note)
            .HasMaxLength(B2BQuoteEntity.Constraints.NoteMaxLength);

        // Concurrency token: two users cannot change the status of the same quote at the same time (409).
        builder.Property(x => x.Status)
            .IsConcurrencyToken();

        builder.HasOne(x => x.MarketUser)
            .WithMany()
            .HasForeignKey(x => x.MarketUserId)
            .OnDelete(DeleteBehavior.Restrict);

        builder.HasIndex(x => x.ReferenceNumber)
            .IsUnique()
            .HasFilter("[IsDeleted] = 0");
    }
}
