using Market.Domain.Entities.Sales;
using Microsoft.EntityFrameworkCore;

namespace Market.Infrastructure.Database.Configurations.Sales;

public class OrderConfiguration : IEntityTypeConfiguration<OrderEntity>
{
    public void Configure(EntityTypeBuilder<OrderEntity> builder)
    {
        builder
            .ToTable("Orders");

        builder
            .Property(x => x.ReferenceNumber)
            .HasMaxLength(OrderEntity.Constraints.ReferenceMaxLength);

        builder
            .Property(x => x.Note)
            .HasMaxLength(OrderEntity.Constraints.NoteMaxLength);

        // Concurrency token: two users cannot change the status of the same order at the same time (409).
        builder
            .Property(x => x.Status)
            .IsConcurrencyToken();

        // Every saved change of the order also changes this time, so an order that was
        // changed in the meantime cannot be confirmed with its old items (409).
        builder
            .Property(x => x.ModifiedAtUtc)
            .IsConcurrencyToken();

        // The address is a copy of UserAddress, so the lengths are the same.
        builder
            .Property(x => x.DeliveryRecipientName)
            .HasMaxLength(UserAddressEntity.Constraints.RecipientNameMaxLength);

        builder
            .Property(x => x.DeliveryPhone)
            .HasMaxLength(UserAddressEntity.Constraints.PhoneMaxLength);

        builder
            .Property(x => x.DeliveryStreet)
            .HasMaxLength(UserAddressEntity.Constraints.StreetMaxLength);

        builder
            .Property(x => x.DeliveryCity)
            .HasMaxLength(UserAddressEntity.Constraints.CityMaxLength);

        builder
            .Property(x => x.DeliveryPostalCode)
            .HasMaxLength(UserAddressEntity.Constraints.PostalCodeMaxLength);

        builder
            .Property(x => x.DeliveryCountry)
            .HasMaxLength(UserAddressEntity.Constraints.CountryMaxLength);

        builder
          .HasOne(x => x.MarketUser)
          .WithMany() // ako nemamo navigaciju, onda stavimo samo WithMany()
          .HasForeignKey(x => x.MarketUserId)
          // Restrict — the database rejects a hard DELETE of a user that has orders.
          // Soft delete (IsDeleted = true) is an UPDATE and never reaches this FK rule.
          .OnDelete(DeleteBehavior.Restrict);

        builder
            .HasOne(x => x.B2BQuote)
            .WithMany()
            .HasForeignKey(x => x.B2BQuoteId)
            .OnDelete(DeleteBehavior.Restrict);

        // One accepted quote gives at most one order (the last line of defense behind the status check).
        builder
            .HasIndex(x => x.B2BQuoteId)
            .IsUnique()
            .HasFilter("[IsDeleted] = 0 AND [B2BQuoteId] IS NOT NULL");
    }
}
