using MBHMS.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace MBHMS.Infrastructure.Persistence.Configurations;

public class UtilityPriceSettingConfiguration : IEntityTypeConfiguration<UtilityPriceSetting>
{
    public void Configure(EntityTypeBuilder<UtilityPriceSetting> builder)
    {
        builder.ToTable("UtilityPriceSettings", t =>
        {
            t.HasCheckConstraint("CK_UtilityPriceSettings_Electricity", "\"ElectricityUnitPrice\" >= 0");
            t.HasCheckConstraint("CK_UtilityPriceSettings_Water", "\"WaterUnitPricePerPerson\" >= 0");
            t.HasCheckConstraint("CK_UtilityPriceSettings_Internet", "\"InternetUnitPricePerPerson\" >= 0");
            t.HasCheckConstraint("CK_UtilityPriceSettings_Waste", "\"WasteUnitPricePerRoom\" >= 0");
            t.HasCheckConstraint("CK_UtilityPriceSettings_Parking", "\"ParkingUnitPricePerVehicle\" >= 0");
        });

        builder.HasKey(x => x.Id);
        builder.Property(x => x.Id).HasDefaultValueSql("gen_random_uuid()");

        builder.Property(x => x.ElectricityUnitPrice)
            .HasPrecision(12, 0)
            .IsRequired();

        builder.Property(x => x.WaterUnitPricePerPerson)
            .HasPrecision(12, 0)
            .IsRequired();

        builder.Property(x => x.InternetUnitPricePerPerson)
            .HasPrecision(12, 0)
            .IsRequired();

        builder.Property(x => x.WasteUnitPricePerRoom)
            .HasPrecision(12, 0)
            .IsRequired();

        builder.Property(x => x.ParkingUnitPricePerVehicle)
            .HasPrecision(12, 0)
            .IsRequired();

        builder.Property(x => x.IsDeleted)
            .HasDefaultValue(false)
            .IsRequired();

        builder.Property(x => x.CreatedAt)
            .HasDefaultValueSql("now()")
            .IsRequired();

        builder.Property(x => x.UpdatedAt)
            .HasDefaultValueSql("now()")
            .IsRequired();

        builder.HasQueryFilter(x => !x.IsDeleted);
    }
}
