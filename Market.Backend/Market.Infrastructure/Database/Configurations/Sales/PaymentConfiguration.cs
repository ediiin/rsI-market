using Market.Domain.Entities.Finance;
using Market.Domain.Entities.Sales;

namespace Market.Infrastructure.Database.Configurations.Sales;

public sealed class PaymentConfiguration : IEntityTypeConfiguration<PaymentEntity>
{
    public void Configure(EntityTypeBuilder<PaymentEntity> builder)
    {
        builder.ToTable("Payments");

        // If the payment was changed in the meantime, the save fails (409). Example: the customer
        // chooses a card at the same moment when an employee ships the order as cash on delivery.
        builder.Property(x => x.Method).IsConcurrencyToken();
        builder.Property(x => x.Status).IsConcurrencyToken();
        builder.Property(x => x.Amount).IsConcurrencyToken();

        // Also a concurrency token: if the customer opens a payment page at the same moment when the order
        // is cancelled, the second save fails (409) and no open page is left for a cancelled order.
        builder.Property(x => x.StripeSessionId)
            .HasMaxLength(PaymentEntity.Constraints.StripeIdMaxLength)
            .IsConcurrencyToken();

        builder.Property(x => x.StripePaymentIntentId)
            .HasMaxLength(PaymentEntity.Constraints.StripeIdMaxLength);

        builder.Property(x => x.StripeRefundId)
            .HasMaxLength(PaymentEntity.Constraints.StripeIdMaxLength);

        // The same precision as in ExchangeRates, because it is a copy of that rate.
        builder.Property(x => x.ExchangeRate)
            .HasPrecision(ExchangeRateEntity.Constraints.RatePrecision, ExchangeRateEntity.Constraints.RateScale);

        builder.HasOne(x => x.Order)
            .WithOne(x => x.Payment)
            .HasForeignKey<PaymentEntity>(x => x.OrderId)
            .OnDelete(DeleteBehavior.Restrict);

        builder.HasOne(x => x.Currency)
            .WithMany()
            .HasForeignKey(x => x.CurrencyId)
            .OnDelete(DeleteBehavior.Restrict);

        // One payment per order.
        builder.HasIndex(x => x.OrderId)
            .IsUnique()
            .HasFilter("[IsDeleted] = 0");

        // The webhook finds the payment by this id.
        builder.HasIndex(x => x.StripeSessionId)
            .IsUnique()
            .HasFilter("[IsDeleted] = 0 AND [StripeSessionId] IS NOT NULL");
    }
}
