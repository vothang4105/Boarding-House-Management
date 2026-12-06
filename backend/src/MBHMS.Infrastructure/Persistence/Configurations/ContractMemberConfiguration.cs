using MBHMS.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace MBHMS.Infrastructure.Persistence.Configurations;

public class ContractMemberConfiguration : IEntityTypeConfiguration<ContractMember>
{
    public void Configure(EntityTypeBuilder<ContractMember> builder)
    {
        builder.ToTable("ContractMembers");

        builder.HasKey(cm => cm.Id);
        builder.Property(cm => cm.Id).HasDefaultValueSql("gen_random_uuid()");

        builder.Property(cm => cm.FullName)
            .HasMaxLength(150)
            .IsRequired();

        builder.Property(cm => cm.IdentityNumber).HasMaxLength(20);
        builder.Property(cm => cm.PhoneNumber).HasMaxLength(20);
        builder.Property(cm => cm.Relationship).HasMaxLength(50);

        builder.Property(cm => cm.JoinedAt)
            .HasColumnType("date")
            .HasDefaultValueSql("CURRENT_DATE")
            .IsRequired();

        builder.HasOne(cm => cm.Contract)
            .WithMany(c => c.Members)
            .HasForeignKey(cm => cm.ContractId)
            .OnDelete(DeleteBehavior.Cascade);

        builder.HasOne(cm => cm.Tenant)
            .WithMany(t => t.ContractMemberships)
            .HasForeignKey(cm => cm.TenantId)
            .OnDelete(DeleteBehavior.SetNull);

        builder.HasIndex(cm => cm.ContractId);
        builder.HasIndex(cm => cm.TenantId);
        builder.HasIndex(cm => new { cm.ContractId, cm.TenantId })
            .IsUnique()
            .HasFilter("\"TenantId\" IS NOT NULL");

        builder.HasQueryFilter(cm => !cm.Contract.IsDeleted);
    }
}
