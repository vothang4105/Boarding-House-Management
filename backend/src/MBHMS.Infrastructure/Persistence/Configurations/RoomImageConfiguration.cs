using MBHMS.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace MBHMS.Infrastructure.Persistence.Configurations;

public class RoomImageConfiguration : IEntityTypeConfiguration<RoomImage>
{
    public void Configure(EntityTypeBuilder<RoomImage> builder)
    {
        builder.ToTable("RoomImages", t =>
        {
            t.HasCheckConstraint("CK_RoomImages_DisplayOrder", "\"DisplayOrder\" BETWEEN 0 AND 4");
        });

        builder.HasKey(ri => ri.Id);
        builder.Property(ri => ri.Id).HasDefaultValueSql("gen_random_uuid()");

        builder.Property(ri => ri.ImageKey)
            .HasMaxLength(500)
            .IsRequired();

        builder.Property(ri => ri.IsPrimary)
            .HasDefaultValue(false)
            .IsRequired();

        builder.Property(ri => ri.DisplayOrder)
            .HasDefaultValue(0)
            .IsRequired();

        builder.Property(ri => ri.CreatedAt)
            .HasDefaultValueSql("now()")
            .IsRequired();

        builder.HasOne(ri => ri.Room)
            .WithMany(r => r.Images)
            .HasForeignKey(ri => ri.RoomId)
            .OnDelete(DeleteBehavior.Cascade);

        builder.HasIndex(ri => ri.RoomId);

        builder.HasQueryFilter(ri => !ri.Room.IsDeleted);
    }
}
