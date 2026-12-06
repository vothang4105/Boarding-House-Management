using MBHMS.Domain.Entities;
using MBHMS.Domain.Enums;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace MBHMS.Infrastructure.Persistence.Configurations;

public class PaymentTransactionConfiguration : IEntityTypeConfiguration<PaymentTransaction>
{
    public void Configure(EntityTypeBuilder<PaymentTransaction> builder)
    {
        builder.ToTable("PaymentTransactions", t =>
        {
            t.HasCheckConstraint("CK_PaymentTransactions_Amount", "\"Amount\" > 0");
            t.HasCheckConstraint("CK_PaymentTransactions_PaymentMethod", "\"PaymentMethod\" IN ('SEPAY_VIETQR', 'CASH')");
        });

        builder.HasKey(pt => pt.Id);
        builder.Property(pt => pt.Id).HasDefaultValueSql("gen_random_uuid()");

        builder.Property(pt => pt.ExternalTransactionId)
            .HasMaxLength(100)
            .IsRequired();

        builder.Property(pt => pt.Amount)
            .HasPrecision(12, 0)
            .IsRequired();

        builder.Property(pt => pt.PaymentMethod)
            .HasMaxLength(20)
            .HasConversion(
                v => v == PaymentMethod.SePayVietQR ? "SEPAY_VIETQR" : "CASH",
                v => v == "SEPAY_VIETQR" ? PaymentMethod.SePayVietQR : PaymentMethod.Cash)
            .IsRequired();

        builder.Property(pt => pt.TransactionDate).IsRequired();

        builder.Property(pt => pt.GatewayResponsePayload)
            .HasColumnType("jsonb");

        builder.Property(pt => pt.CreatedAt)
            .HasDefaultValueSql("now()")
            .IsRequired();

        builder.HasOne(pt => pt.Invoice)
            .WithMany(i => i.PaymentTransactions)
            .HasForeignKey(pt => pt.InvoiceId)
            .OnDelete(DeleteBehavior.Cascade);

        builder.HasIndex(pt => pt.ExternalTransactionId).IsUnique();
        builder.HasIndex(pt => pt.InvoiceId);
        builder.HasIndex(pt => pt.TransactionDate);

        builder.HasQueryFilter(pt => !pt.Invoice.IsDeleted);
    }
}
