using MBHMS.Domain.Entities;
using MBHMS.Domain.Enums;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace MBHMS.Infrastructure.Persistence.Configurations;

public class TicketConfiguration : IEntityTypeConfiguration<Ticket>
{
    public void Configure(EntityTypeBuilder<Ticket> builder)
    {
        builder.ToTable("Tickets", t =>
        {
            t.HasCheckConstraint("CK_Tickets_Severity", "\"Severity\" IN ('LOW', 'MEDIUM', 'HIGH', 'URGENT')");
            t.HasCheckConstraint("CK_Tickets_Status", "\"Status\" IN ('NEW', 'IN_PROGRESS', 'RESOLVED', 'CLOSED')");
            t.HasCheckConstraint("CK_Tickets_Rating", "\"Rating\" IS NULL OR (\"Rating\" BETWEEN 1 AND 5)");
        });

        builder.HasKey(t => t.Id);
        builder.Property(t => t.Id).HasDefaultValueSql("gen_random_uuid()");

        builder.Property(t => t.TicketCode)
            .HasMaxLength(50)
            .IsRequired();

        builder.Property(t => t.Title)
            .HasMaxLength(200)
            .IsRequired();

        builder.Property(t => t.Description)
            .HasColumnType("text")
            .IsRequired();

        builder.Property(t => t.Severity)
            .HasMaxLength(20)
            .HasConversion(
                v => v.ToString().ToUpperInvariant(),
                v => Enum.Parse<TicketSeverity>(v, true))
            .HasDefaultValue(TicketSeverity.Medium)
            .HasSentinel((TicketSeverity)0)
            .IsRequired();

        builder.Property(t => t.Status)
            .HasMaxLength(20)
            .HasConversion(
                v => v == TicketStatus.InProgress ? "IN_PROGRESS" : v.ToString().ToUpperInvariant(),
                v => v == "IN_PROGRESS" ? TicketStatus.InProgress : Enum.Parse<TicketStatus>(v, true))
            .HasDefaultValue(TicketStatus.New)
            .HasSentinel((TicketStatus)0)
            .IsRequired();

        builder.Property(t => t.ImageKey1).HasMaxLength(500);
        builder.Property(t => t.ImageKey2).HasMaxLength(500);
        builder.Property(t => t.ImageKey3).HasMaxLength(500);

        builder.Property(t => t.Rating).HasColumnType("smallint");
        builder.Property(t => t.RatingComment).HasColumnType("text");

        builder.Property(t => t.CreatedAt)
            .HasDefaultValueSql("now()")
            .IsRequired();

        builder.Property(t => t.UpdatedAt)
            .HasDefaultValueSql("now()")
            .IsRequired();

        builder.HasOne(t => t.Room)
            .WithMany(r => r.Tickets)
            .HasForeignKey(t => t.RoomId)
            .OnDelete(DeleteBehavior.Restrict);

        builder.HasOne(t => t.Tenant)
            .WithMany(tn => tn.Tickets)
            .HasForeignKey(t => t.TenantId)
            .OnDelete(DeleteBehavior.Restrict);

        builder.HasIndex(t => t.TicketCode).IsUnique();
        builder.HasIndex(t => t.RoomId);
        builder.HasIndex(t => t.TenantId);
        builder.HasIndex(t => t.Status);
        builder.HasIndex(t => t.Severity);

        builder.HasQueryFilter(t => !t.Room.IsDeleted && !t.Tenant.IsDeleted);
    }
}
