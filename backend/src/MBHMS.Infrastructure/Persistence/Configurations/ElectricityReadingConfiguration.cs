using MBHMS.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace MBHMS.Infrastructure.Persistence.Configurations;

public class ElectricityReadingConfiguration : IEntityTypeConfiguration<ElectricityReading>
{
    public void Configure(EntityTypeBuilder<ElectricityReading> builder)
    {
        builder.ToTable("ElectricityReadings", t =>
        {
            t.HasCheckConstraint("CK_ElectricityReadings_OldIndex", "\"OldIndex\" >= 0");
            t.HasCheckConstraint("CK_ElectricityReadings_NewIndex", "\"NewIndex\" >= \"OldIndex\"");
            t.HasCheckConstraint("CK_ElectricityReadings_UsageKwh", "\"UsageKwh\" = \"NewIndex\" - \"OldIndex\"");
        });

        builder.HasKey(er => er.Id);
        builder.Property(er => er.Id).HasDefaultValueSql("gen_random_uuid()");

        builder.Property(er => er.BillingMonth)
            .HasMaxLength(7)
            .IsRequired();

        builder.Property(er => er.OldIndex).IsRequired();
        builder.Property(er => er.NewIndex).IsRequired();
        builder.Property(er => er.UsageKwh).IsRequired();

        builder.Property(er => er.MeterPhotoKey).HasMaxLength(500);

        builder.Property(er => er.IsAbnormal)
            .HasDefaultValue(false)
            .IsRequired();

        builder.Property(er => er.ClientSyncId).IsRequired();
        builder.Property(er => er.RecordedAt).IsRequired();

        builder.Property(er => er.CreatedAt)
            .HasDefaultValueSql("now()")
            .IsRequired();

        builder.HasOne(er => er.Room)
            .WithMany(r => r.ElectricityReadings)
            .HasForeignKey(er => er.RoomId)
            .OnDelete(DeleteBehavior.Restrict);

        builder.HasOne(er => er.RecordedByUser)
            .WithMany(u => u.RecordedReadings)
            .HasForeignKey(er => er.RecordedByUserId)
            .OnDelete(DeleteBehavior.Restrict);

        builder.HasIndex(er => new { er.RoomId, er.BillingMonth })
            .IsUnique()
            .HasDatabaseName("IX_ElectricityReadings_RoomId_BillingMonth");

        builder.HasIndex(er => er.ClientSyncId).IsUnique();
        builder.HasIndex(er => er.BillingMonth);

        builder.HasQueryFilter(er => !er.Room.IsDeleted && !er.RecordedByUser.IsDeleted);
    }
}
