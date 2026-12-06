using MBHMS.Domain.Entities;
using MBHMS.Domain.Enums;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace MBHMS.Infrastructure.Persistence.Configurations;

public class ContractConfiguration : IEntityTypeConfiguration<Contract>
{
    public void Configure(EntityTypeBuilder<Contract> builder)
    {
        builder.ToTable("Contracts", t =>
        {
            t.HasCheckConstraint("CK_Contracts_Dates", "\"EndDate\" > \"StartDate\"");
            t.HasCheckConstraint("CK_Contracts_MonthlyRent", "\"MonthlyRent\" > 0");
            t.HasCheckConstraint("CK_Contracts_DepositAmount", "\"DepositAmount\" >= 0");
            t.HasCheckConstraint("CK_Contracts_VehicleCount", "\"VehicleCount\" >= 0");
            t.HasCheckConstraint("CK_Contracts_Status", "\"Status\" IN ('DRAFT', 'ACTIVE', 'EXPIRED', 'TERMINATED')");
            t.HasCheckConstraint("CK_Contracts_RefundedDeposit", "\"RefundedDepositAmount\" IS NULL OR \"RefundedDepositAmount\" >= 0");
        });

        builder.HasKey(c => c.Id);
        builder.Property(c => c.Id).HasDefaultValueSql("gen_random_uuid()");

        builder.Property(c => c.ContractCode)
            .HasMaxLength(50)
            .IsRequired();

        builder.Property(c => c.StartDate).HasColumnType("date").IsRequired();
        builder.Property(c => c.EndDate).HasColumnType("date").IsRequired();
        builder.Property(c => c.ActualEndDate).HasColumnType("date");

        builder.Property(c => c.MonthlyRent)
            .HasPrecision(12, 0)
            .IsRequired();

        builder.Property(c => c.DepositAmount)
            .HasPrecision(12, 0)
            .IsRequired();

        builder.Property(c => c.VehicleCount)
            .HasDefaultValue(0)
            .IsRequired();

        builder.Property(c => c.SignedPdfKey).HasMaxLength(500);

        builder.Property(c => c.Status)
            .HasMaxLength(20)
            .HasConversion(
                v => v.ToString().ToUpperInvariant(),
                v => Enum.Parse<ContractStatus>(v, true))
            .HasDefaultValue(ContractStatus.Draft)
            .HasSentinel((ContractStatus)0)
            .IsRequired();

        builder.Property(c => c.TerminationReason).HasColumnType("text");

        builder.Property(c => c.RefundedDepositAmount)
            .HasPrecision(12, 0);

        builder.Property(c => c.IsDeleted)
            .HasDefaultValue(false)
            .IsRequired();

        builder.Property(c => c.CreatedAt)
            .HasDefaultValueSql("now()")
            .IsRequired();

        builder.Property(c => c.UpdatedAt)
            .HasDefaultValueSql("now()")
            .IsRequired();

        builder.HasOne(c => c.Room)
            .WithMany(r => r.Contracts)
            .HasForeignKey(c => c.RoomId)
            .OnDelete(DeleteBehavior.Restrict);

        builder.HasOne(c => c.RepresentativeTenant)
            .WithMany(t => t.RepresentativeContracts)
            .HasForeignKey(c => c.RepresentativeTenantId)
            .OnDelete(DeleteBehavior.Restrict);

        builder.HasOne(c => c.PreviousContract)
            .WithOne(c => c.RenewedContract)
            .HasForeignKey<Contract>(c => c.PreviousContractId)
            .OnDelete(DeleteBehavior.SetNull);

        builder.HasIndex(c => c.ContractCode).IsUnique();
        builder.HasIndex(c => c.RoomId);
        builder.HasIndex(c => c.RepresentativeTenantId);
        builder.HasIndex(c => c.Status);
        builder.HasIndex(c => new { c.StartDate, c.EndDate });

        builder.HasQueryFilter(c => !c.IsDeleted);
    }
}
