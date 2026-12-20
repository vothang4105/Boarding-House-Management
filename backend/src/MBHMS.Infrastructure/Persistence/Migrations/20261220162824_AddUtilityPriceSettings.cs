using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace MBHMS.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class AddUtilityPriceSettings : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "UtilityPriceSettings",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false, defaultValueSql: "gen_random_uuid()"),
                    ElectricityUnitPrice = table.Column<decimal>(type: "numeric(12,0)", precision: 12, scale: 0, nullable: false),
                    WaterUnitPricePerPerson = table.Column<decimal>(type: "numeric(12,0)", precision: 12, scale: 0, nullable: false),
                    InternetUnitPricePerPerson = table.Column<decimal>(type: "numeric(12,0)", precision: 12, scale: 0, nullable: false),
                    WasteUnitPricePerRoom = table.Column<decimal>(type: "numeric(12,0)", precision: 12, scale: 0, nullable: false),
                    ParkingUnitPricePerVehicle = table.Column<decimal>(type: "numeric(12,0)", precision: 12, scale: 0, nullable: false),
                    CreatedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false, defaultValueSql: "now()"),
                    CreatedBy = table.Column<Guid>(type: "uuid", nullable: true),
                    UpdatedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false, defaultValueSql: "now()"),
                    UpdatedBy = table.Column<Guid>(type: "uuid", nullable: true),
                    IsDeleted = table.Column<bool>(type: "boolean", nullable: false, defaultValue: false),
                    DeletedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    DeletedBy = table.Column<Guid>(type: "uuid", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_UtilityPriceSettings", x => x.Id);
                    table.CheckConstraint("CK_UtilityPriceSettings_Electricity", "\"ElectricityUnitPrice\" >= 0");
                    table.CheckConstraint("CK_UtilityPriceSettings_Internet", "\"InternetUnitPricePerPerson\" >= 0");
                    table.CheckConstraint("CK_UtilityPriceSettings_Parking", "\"ParkingUnitPricePerVehicle\" >= 0");
                    table.CheckConstraint("CK_UtilityPriceSettings_Waste", "\"WasteUnitPricePerRoom\" >= 0");
                    table.CheckConstraint("CK_UtilityPriceSettings_Water", "\"WaterUnitPricePerPerson\" >= 0");
                });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "UtilityPriceSettings");
        }
    }
}
