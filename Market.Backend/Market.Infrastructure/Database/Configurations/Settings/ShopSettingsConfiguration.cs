using Market.Domain.Entities.Settings;

namespace Market.Infrastructure.Database.Configurations.Settings;

public sealed class ShopSettingsConfiguration : IEntityTypeConfiguration<ShopSettingsEntity>
{
    public void Configure(EntityTypeBuilder<ShopSettingsEntity> builder)
    {
        builder
            .ToTable("ShopSettings");
    }
}
