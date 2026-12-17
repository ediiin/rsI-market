using Market.Domain.Entities.Buyback;

namespace Market.Infrastructure.Database.Configurations.Buyback;

public sealed class AppointmentConfiguration : IEntityTypeConfiguration<AppointmentEntity>
{
    public void Configure(EntityTypeBuilder<AppointmentEntity> builder)
    {
        builder.ToTable("Appointments");

        // If the time or the status was changed in the meantime, the save fails (409). Example: the customer
        // chooses a new time at the same moment when an employee rejects the request.
        builder.Property(x => x.StartsAtUtc).IsConcurrencyToken();
        builder.Property(x => x.Status).IsConcurrencyToken();

        builder.HasOne(x => x.BuybackRequest)
            .WithOne(x => x.Appointment)
            .HasForeignKey<AppointmentEntity>(x => x.BuybackRequestId)
            .OnDelete(DeleteBehavior.Restrict);

        // One appointment per request.
        builder.HasIndex(x => x.BuybackRequestId)
            .IsUnique()
            .HasFilter("[IsDeleted] = 0");

        // Two customers cannot have the same time. A cancelled appointment (Status 3) does not take the time.
        builder.HasIndex(x => x.StartsAtUtc)
            .IsUnique()
            .HasFilter("[Status] = 1 AND [IsDeleted] = 0");
    }
}
