namespace Market.Infrastructure.Database.Configurations.Identity;

public sealed class UserAddressConfiguration : IEntityTypeConfiguration<UserAddressEntity>
{
    public void Configure(EntityTypeBuilder<UserAddressEntity> builder)
    {
        builder.ToTable("UserAddresses");

        builder.Property(x => x.Label)
            .IsRequired()
            .HasMaxLength(UserAddressEntity.Constraints.LabelMaxLength);

        builder.Property(x => x.RecipientName)
            .IsRequired()
            .HasMaxLength(UserAddressEntity.Constraints.RecipientNameMaxLength);

        // Optional (string? in the entity).
        builder.Property(x => x.Phone)
            .HasMaxLength(UserAddressEntity.Constraints.PhoneMaxLength);

        builder.Property(x => x.Street)
            .IsRequired()
            .HasMaxLength(UserAddressEntity.Constraints.StreetMaxLength);

        builder.Property(x => x.City)
            .IsRequired()
            .HasMaxLength(UserAddressEntity.Constraints.CityMaxLength);

        builder.Property(x => x.PostalCode)
            .IsRequired()
            .HasMaxLength(UserAddressEntity.Constraints.PostalCodeMaxLength);

        builder.Property(x => x.Country)
            .IsRequired()
            .HasMaxLength(UserAddressEntity.Constraints.CountryMaxLength);

        builder.HasOne(x => x.MarketUser)
            .WithMany()
            .HasForeignKey(x => x.MarketUserId)
            .OnDelete(DeleteBehavior.Restrict);

        builder.HasIndex(x => x.MarketUserId);

        // Last line of defense for "at most one default address per user".
        // The handlers keep this rule; the filter ignores soft-deleted rows.
        builder.HasIndex(x => x.MarketUserId, "IX_UserAddresses_MarketUserId_Default")
            .IsUnique()
            .HasFilter("[IsDefault] = 1 AND [IsDeleted] = 0");
    }
}
