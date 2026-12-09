namespace Market.Infrastructure.Database.Configurations.Catalog;

public sealed class StockMovementConfiguration : IEntityTypeConfiguration<StockMovementEntity>
{
    public void Configure(EntityTypeBuilder<StockMovementEntity> builder)
    {
        builder.ToTable("StockMovements");

        // Optional (string? in the entity).
        builder.Property(x => x.Note)
            .HasMaxLength(StockMovementEntity.Constraints.NoteMaxLength);

        builder.HasOne(x => x.Product)
            .WithMany()
            .HasForeignKey(x => x.ProductId)
            .OnDelete(DeleteBehavior.Restrict);

        builder.HasOne(x => x.CreatedByUser)
            .WithMany()
            .HasForeignKey(x => x.CreatedByUserId)
            .OnDelete(DeleteBehavior.Restrict);

        // The history of one product is always read newest first.
        builder.HasIndex(x => new { x.ProductId, x.CreatedAtUtc });
    }
}
