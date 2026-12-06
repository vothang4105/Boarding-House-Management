using MBHMS.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace MBHMS.Infrastructure.Persistence.Configurations;

public class BuildingConfiguration : IEntityTypeConfiguration<Building>
{
    public void Configure(EntityTypeBuilder<Building> builder)
    {
        builder.ToTable("Buildings", t =>
        {
            t.HasCheckConstraint("CK_Buildings_TotalRooms", "\"TotalRooms\" >= 0");
        });

        builder.HasKey(b => b.Id);
        builder.Property(b => b.Id).HasDefaultValueSql("gen_random_uuid()");

        builder.Property(b => b.Name)
            .HasMaxLength(100)
            .IsRequired();

        builder.Property(b => b.Address)
            .HasMaxLength(255)
            .IsRequired();

        builder.Property(b => b.TotalRooms)
            .HasDefaultValue(0)
            .IsRequired();

        builder.Property(b => b.ManagerId)
            .IsRequired();

        builder.Property(b => b.IsDeleted)
            .HasDefaultValue(false)
            .IsRequired();

        builder.Property(b => b.CreatedAt)
            .HasDefaultValueSql("now()")
            .IsRequired();

        builder.Property(b => b.UpdatedAt)
            .HasDefaultValueSql("now()")
            .IsRequired();

        builder.HasOne(b => b.Manager)
            .WithMany(u => u.ManagedBuildings)
            .HasForeignKey(b => b.ManagerId)
            .OnDelete(DeleteBehavior.Restrict);

        builder.HasIndex(b => b.ManagerId);

        builder.HasQueryFilter(b => !b.IsDeleted);
    }
}
