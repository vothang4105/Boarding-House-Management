using MBHMS.Domain.Entities;
using MBHMS.Domain.Enums;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace MBHMS.Infrastructure.Persistence.Configurations;

public class RoomConfiguration : IEntityTypeConfiguration<Room>
{
    public void Configure(EntityTypeBuilder<Room> builder)
    {
        builder.ToTable("Rooms", t =>
        {
            t.HasCheckConstraint("CK_Rooms_AreaSquareMeters", "\"AreaSquareMeters\" > 0");
            t.HasCheckConstraint("CK_Rooms_BasePrice", "\"BasePrice\" >= 0");
            t.HasCheckConstraint("CK_Rooms_RoomType", "\"RoomType\" IN ('SINGLE', 'DOUBLE', 'FAMILY')");
            t.HasCheckConstraint("CK_Rooms_MaxOccupants", "\"MaxOccupants\" IN (1, 2, 4)");
            t.HasCheckConstraint("CK_Rooms_Status", "\"Status\" IN ('EMPTY', 'OCCUPIED', 'DEPOSITED', 'MAINTENANCE')");
        });

        builder.HasKey(r => r.Id);
        builder.Property(r => r.Id).HasDefaultValueSql("gen_random_uuid()");

        builder.Property(r => r.RoomNumber)
            .HasMaxLength(20)
            .IsRequired();

        builder.Property(r => r.AreaSquareMeters)
            .HasPrecision(5, 2)
            .IsRequired();

        builder.Property(r => r.BasePrice)
            .HasPrecision(12, 0)
            .IsRequired();

        builder.Property(r => r.RoomType)
            .HasMaxLength(20)
            .HasConversion(
                v => v.ToString().ToUpperInvariant(),
                v => Enum.Parse<RoomType>(v, true))
            .IsRequired();

        builder.Property(r => r.MaxOccupants)
            .IsRequired();

        builder.Property(r => r.Status)
            .HasMaxLength(20)
            .HasConversion(
                v => v.ToString().ToUpperInvariant(),
                v => Enum.Parse<RoomStatus>(v, true))
            .HasDefaultValue(RoomStatus.Empty)
            .HasSentinel((RoomStatus)0)
            .IsRequired();

        builder.Property(r => r.IsDeleted)
            .HasDefaultValue(false)
            .IsRequired();

        builder.Property(r => r.CreatedAt)
            .HasDefaultValueSql("now()")
            .IsRequired();

        builder.Property(r => r.UpdatedAt)
            .HasDefaultValueSql("now()")
            .IsRequired();

        builder.HasOne(r => r.Building)
            .WithMany(b => b.Rooms)
            .HasForeignKey(r => r.BuildingId)
            .OnDelete(DeleteBehavior.Cascade);

        builder.HasIndex(r => new { r.BuildingId, r.RoomNumber }).IsUnique();
        builder.HasIndex(r => new { r.BuildingId, r.Status })
            .HasDatabaseName("IX_Rooms_BuildingId_Status");
        builder.HasIndex(r => r.Status);

        builder.HasQueryFilter(r => !r.IsDeleted);
    }
}
