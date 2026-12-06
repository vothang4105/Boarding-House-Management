using MBHMS.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace MBHMS.Infrastructure.Persistence.Configurations;

public class TicketCommentConfiguration : IEntityTypeConfiguration<TicketComment>
{
    public void Configure(EntityTypeBuilder<TicketComment> builder)
    {
        builder.ToTable("TicketComments");

        builder.HasKey(tc => tc.Id);
        builder.Property(tc => tc.Id).HasDefaultValueSql("gen_random_uuid()");

        builder.Property(tc => tc.Content)
            .HasColumnType("text")
            .IsRequired();

        builder.Property(tc => tc.CreatedAt)
            .HasDefaultValueSql("now()")
            .IsRequired();

        builder.HasOne(tc => tc.Ticket)
            .WithMany(t => t.Comments)
            .HasForeignKey(tc => tc.TicketId)
            .OnDelete(DeleteBehavior.Cascade);

        builder.HasOne(tc => tc.User)
            .WithMany(u => u.TicketComments)
            .HasForeignKey(tc => tc.UserId)
            .OnDelete(DeleteBehavior.Cascade);

        builder.HasIndex(tc => tc.TicketId);
        builder.HasIndex(tc => tc.UserId);

        builder.HasQueryFilter(tc => !tc.User.IsDeleted && !tc.Ticket.Room.IsDeleted && !tc.Ticket.Tenant.IsDeleted);
    }
}
