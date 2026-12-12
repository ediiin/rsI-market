namespace Market.Infrastructure.Database.Configurations.Catalog;

public sealed class TagConfiguration : IEntityTypeConfiguration<TagEntity>
{
    public void Configure(EntityTypeBuilder<TagEntity> builder)
    {
        builder.ToTable("Tags");

        builder.Property(x => x.Name)
            .IsRequired()
            .HasMaxLength(TagEntity.Constraints.NameMaxLength);

        // The same name can exist only once; soft-deleted tags do not count.
        builder.HasIndex(x => x.Name)
            .IsUnique()
            .HasFilter("[IsDeleted] = 0");
    }
}

