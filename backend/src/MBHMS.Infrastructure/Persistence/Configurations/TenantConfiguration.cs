using MBHMS.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace MBHMS.Infrastructure.Persistence.Configurations;

public class TenantConfiguration : IEntityTypeConfiguration<Tenant>
{
    public void Configure(EntityTypeBuilder<Tenant> builder)
    {
        builder.ToTable("Tenants", t =>
        {
            t.HasCheckConstraint("CK_Tenants_IdentityNumber", "length(\"IdentityNumber\") = 12");
        });

        builder.HasKey(t => t.Id);
        builder.Property(t => t.Id).HasDefaultValueSql("gen_random_uuid()");

        builder.Property(t => t.FullName)
            .HasMaxLength(150)
            .IsRequired();

        builder.Property(t => t.PhoneNumber)
            .HasMaxLength(20)
            .IsRequired();

        builder.Property(t => t.Email).HasMaxLength(255);
        builder.Property(t => t.DateOfBirth).HasColumnType("date");

        builder.Property(t => t.IdentityNumber)
            .HasMaxLength(20)
            .IsRequired();

        builder.Property(t => t.IdentityCardFrontKey).HasMaxLength(500);
        builder.Property(t => t.IdentityCardBackKey).HasMaxLength(500);
        builder.Property(t => t.PermanentAddress).HasMaxLength(255);

        builder.Property(t => t.IsDeleted)
            .HasDefaultValue(false)
            .IsRequired();

        builder.Property(t => t.CreatedAt)
            .HasDefaultValueSql("now()")
            .IsRequired();

        builder.Property(t => t.UpdatedAt)
            .HasDefaultValueSql("now()")
            .IsRequired();

        builder.HasOne(t => t.User)
            .WithOne(u => u.TenantProfile)
            .HasForeignKey<Tenant>(t => t.UserId)
            .OnDelete(DeleteBehavior.SetNull);

        builder.HasIndex(t => t.IdentityNumber).IsUnique();
        builder.HasIndex(t => t.UserId);

        builder.HasQueryFilter(t => !t.IsDeleted);
    }
}
