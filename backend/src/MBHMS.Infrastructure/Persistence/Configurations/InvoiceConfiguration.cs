using MBHMS.Domain.Constants;
using MBHMS.Domain.Entities;
using MBHMS.Domain.Enums;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace MBHMS.Infrastructure.Persistence.Configurations;

public class InvoiceConfiguration : IEntityTypeConfiguration<Invoice>
{
    public void Configure(EntityTypeBuilder<Invoice> builder)
    {
        builder.ToTable("Invoices", t =>
        {
            t.HasCheckConstraint("CK_Invoices_TotalAmount", "\"TotalAmount\" >= 0");
            t.HasCheckConstraint("CK_Invoices_Status", "\"Status\" IN ('DRAFT', 'SENT', 'PAID', 'OVERDUE', 'CANCELLED')");
            t.HasCheckConstraint("CK_Invoices_PaymentMethod", "\"PaymentMethod\" IS NULL OR \"PaymentMethod\" IN ('SEPAY_VIETQR', 'CASH')");
        });

        builder.HasKey(i => i.Id);
        builder.Property(i => i.Id).HasDefaultValueSql("gen_random_uuid()");

        builder.Property(i => i.InvoiceCode)
            .HasMaxLength(50)
            .IsRequired();

        builder.Property(i => i.BillingMonth)
            .HasMaxLength(7)
            .IsRequired();

        builder.Property(i => i.RoomPriceSnapshot).HasPrecision(12, 0).IsRequired();
        builder.Property(i => i.ElectricityUsageKwh).IsRequired();
        builder.Property(i => i.ElectricityPriceSnapshot)
            .HasPrecision(12, 0)
            .HasDefaultValue(BusinessRulesConstants.ElectricityUnitPrice)
            .IsRequired();
        builder.Property(i => i.ElectricityAmount).HasPrecision(12, 0).IsRequired();

        builder.Property(i => i.WaterOccupantsCount).IsRequired();
        builder.Property(i => i.WaterPriceSnapshot)
            .HasPrecision(12, 0)
            .HasDefaultValue(BusinessRulesConstants.WaterUnitPricePerPerson)
            .IsRequired();
        builder.Property(i => i.WaterAmount).HasPrecision(12, 0).IsRequired();

        builder.Property(i => i.InternetOccupantsCount).IsRequired();
        builder.Property(i => i.InternetPriceSnapshot)
            .HasPrecision(12, 0)
            .HasDefaultValue(BusinessRulesConstants.InternetUnitPricePerPerson)
            .IsRequired();
        builder.Property(i => i.InternetAmount).HasPrecision(12, 0).IsRequired();

        builder.Property(i => i.WastePriceSnapshot)
            .HasPrecision(12, 0)
            .HasDefaultValue(BusinessRulesConstants.WasteUnitPricePerRoom)
            .IsRequired();
        builder.Property(i => i.WasteAmount).HasPrecision(12, 0).IsRequired();

        builder.Property(i => i.VehicleCountSnapshot).HasDefaultValue(0).IsRequired();
        builder.Property(i => i.ParkingPriceSnapshot)
            .HasPrecision(12, 0)
            .HasDefaultValue(BusinessRulesConstants.ParkingUnitPricePerVehicle)
            .IsRequired();
        builder.Property(i => i.ParkingAmount).HasPrecision(12, 0).IsRequired();

        builder.Property(i => i.ExtraFeesAmount)
            .HasPrecision(12, 0)
            .HasDefaultValue(0m)
            .IsRequired();

        builder.Property(i => i.TotalAmount)
            .HasPrecision(12, 0)
            .IsRequired();

        builder.Property(i => i.Status)
            .HasMaxLength(20)
            .HasConversion(
                v => v.ToString().ToUpperInvariant(),
                v => Enum.Parse<InvoiceStatus>(v, true))
            .HasDefaultValue(InvoiceStatus.Draft)
            .HasSentinel((InvoiceStatus)0)
            .IsRequired();

        builder.Property(i => i.DueDate)
            .HasColumnType("date")
            .IsRequired();

        builder.Property(i => i.PaymentMethod)
            .HasMaxLength(20)
            .HasConversion(
                v => v == PaymentMethod.SePayVietQR ? "SEPAY_VIETQR" : "CASH",
                v => v == "SEPAY_VIETQR" ? PaymentMethod.SePayVietQR : PaymentMethod.Cash);

        builder.Property(i => i.IsDeleted)
            .HasDefaultValue(false)
            .IsRequired();

        builder.Property(i => i.CreatedAt)
            .HasDefaultValueSql("now()")
            .IsRequired();

        builder.Property(i => i.UpdatedAt)
            .HasDefaultValueSql("now()")
            .IsRequired();

        builder.HasOne(i => i.Contract)
            .WithMany(c => c.Invoices)
            .HasForeignKey(i => i.ContractId)
            .OnDelete(DeleteBehavior.Restrict);

        builder.HasOne(i => i.Room)
            .WithMany(r => r.Invoices)
            .HasForeignKey(i => i.RoomId)
            .OnDelete(DeleteBehavior.Restrict);

        builder.HasIndex(i => i.InvoiceCode).IsUnique();
        builder.HasIndex(i => new { i.BillingMonth, i.Status })
            .HasDatabaseName("IX_Invoices_BillingMonth_Status");
        builder.HasIndex(i => i.ContractId);
        builder.HasIndex(i => i.RoomId);
        builder.HasIndex(i => i.Status);
        builder.HasIndex(i => i.DueDate);

        builder.HasQueryFilter(i => !i.IsDeleted);
    }
}
