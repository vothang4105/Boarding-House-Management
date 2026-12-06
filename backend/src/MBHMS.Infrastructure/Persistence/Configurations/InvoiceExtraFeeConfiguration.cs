using MBHMS.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace MBHMS.Infrastructure.Persistence.Configurations;

public class InvoiceExtraFeeConfiguration : IEntityTypeConfiguration<InvoiceExtraFee>
{
    public void Configure(EntityTypeBuilder<InvoiceExtraFee> builder)
    {
        builder.ToTable("InvoiceExtraFees", t =>
        {
            t.HasCheckConstraint("CK_InvoiceExtraFees_Amount", "\"Amount\" <> 0");
        });

        builder.HasKey(ef => ef.Id);
        builder.Property(ef => ef.Id).HasDefaultValueSql("gen_random_uuid()");

        builder.Property(ef => ef.FeeName)
            .HasMaxLength(150)
            .IsRequired();

        builder.Property(ef => ef.Amount)
            .HasPrecision(12, 0)
            .IsRequired();

        builder.Property(ef => ef.Description)
            .HasColumnType("text");

        builder.Property(ef => ef.CreatedAt)
            .HasDefaultValueSql("now()")
            .IsRequired();

        builder.HasOne(ef => ef.Invoice)
            .WithMany(i => i.ExtraFees)
            .HasForeignKey(ef => ef.InvoiceId)
            .OnDelete(DeleteBehavior.Cascade);

        builder.HasIndex(ef => ef.InvoiceId);

        builder.HasQueryFilter(ef => !ef.Invoice.IsDeleted);
    }
}
