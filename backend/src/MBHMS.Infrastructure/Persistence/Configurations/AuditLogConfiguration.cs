using MBHMS.Domain.Entities;
using MBHMS.Domain.Enums;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace MBHMS.Infrastructure.Persistence.Configurations;

public class AuditLogConfiguration : IEntityTypeConfiguration<AuditLog>
{
    public void Configure(EntityTypeBuilder<AuditLog> builder)
    {
        builder.ToTable("AuditLogs", t =>
        {
            t.HasCheckConstraint("CK_AuditLogs_Action", "\"Action\" IN ('INSERT', 'UPDATE', 'DELETE')");
        });

        builder.HasKey(al => al.Id);
        builder.Property(al => al.Id).HasDefaultValueSql("gen_random_uuid()");

        builder.Property(al => al.EntityName)
            .HasMaxLength(100)
            .IsRequired();

        builder.Property(al => al.EntityId)
            .IsRequired();

        builder.Property(al => al.Action)
            .HasMaxLength(20)
            .HasConversion(
                v => v.ToString().ToUpperInvariant(),
                v => Enum.Parse<AuditAction>(v, true))
            .IsRequired();

        builder.Property(al => al.OldValues)
            .HasColumnType("jsonb");

        builder.Property(al => al.NewValues)
            .HasColumnType("jsonb");

        builder.Property(al => al.Timestamp)
            .HasDefaultValueSql("now()")
            .IsRequired();

        builder.HasOne(al => al.PerformedByUser)
            .WithMany(u => u.PerformedAuditLogs)
            .HasForeignKey(al => al.PerformedByUserId)
            .OnDelete(DeleteBehavior.SetNull);

        builder.HasIndex(al => new { al.EntityName, al.EntityId });
        builder.HasIndex(al => al.PerformedByUserId);
        builder.HasIndex(al => al.Timestamp);
    }
}
