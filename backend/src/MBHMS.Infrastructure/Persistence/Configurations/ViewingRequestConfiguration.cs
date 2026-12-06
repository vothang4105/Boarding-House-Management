using MBHMS.Domain.Entities;
using MBHMS.Domain.Enums;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace MBHMS.Infrastructure.Persistence.Configurations;

public class ViewingRequestConfiguration : IEntityTypeConfiguration<ViewingRequest>
{
    public void Configure(EntityTypeBuilder<ViewingRequest> builder)
    {
        builder.ToTable("ViewingRequests", t =>
        {
            t.HasCheckConstraint("CK_ViewingRequests_Status", "\"Status\" IN ('PENDING', 'CONFIRMED', 'COMPLETED', 'CANCELLED')");
        });

        builder.HasKey(vr => vr.Id);
        builder.Property(vr => vr.Id).HasDefaultValueSql("gen_random_uuid()");

        builder.Property(vr => vr.GuestName)
            .HasMaxLength(150)
            .IsRequired();

        builder.Property(vr => vr.GuestPhoneNumber)
            .HasMaxLength(20)
            .IsRequired();

        builder.Property(vr => vr.GuestEmail)
            .HasMaxLength(255);

        builder.Property(vr => vr.PreferredTime)
            .IsRequired();

        builder.Property(vr => vr.Status)
            .HasMaxLength(20)
            .HasConversion(
                v => v.ToString().ToUpperInvariant(),
                v => Enum.Parse<ViewingRequestStatus>(v, true))
            .HasDefaultValue(ViewingRequestStatus.Pending)
            .HasSentinel((ViewingRequestStatus)0)
            .IsRequired();

        builder.Property(vr => vr.CancelReason).HasColumnType("text");
        builder.Property(vr => vr.Note).HasColumnType("text");

        builder.Property(vr => vr.CreatedAt)
            .HasDefaultValueSql("now()")
            .IsRequired();

        builder.Property(vr => vr.UpdatedAt)
            .HasDefaultValueSql("now()")
            .IsRequired();

        builder.HasOne(vr => vr.Room)
            .WithMany(r => r.ViewingRequests)
            .HasForeignKey(vr => vr.RoomId)
            .OnDelete(DeleteBehavior.Cascade);

        builder.HasIndex(vr => vr.RoomId);
        builder.HasIndex(vr => vr.Status);
        builder.HasIndex(vr => vr.PreferredTime);

        builder.HasQueryFilter(vr => !vr.Room.IsDeleted);
    }
}
