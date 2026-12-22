using MBHMS.Domain.Entities;
using MBHMS.Infrastructure.Persistence;
using MBHMS.Infrastructure.Persistence.Interceptors;
using MBHMS.Infrastructure.Services;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata;
using Xunit;

namespace MBHMS.UnitTests.Infrastructure;

public class DomainSchemaModelTests
{
    private static AppDbContext CreateContext()
    {
        var options = new DbContextOptionsBuilder<AppDbContext>()
            .UseNpgsql("Host=localhost;Database=dummy_schema_test;Username=postgres;Password=postgres")
            .Options;

        var interceptor = new AuditableEntitySaveChangesInterceptor(new DateTimeProvider());
        return new AppDbContext(options, interceptor);
    }

    [Fact]
    public void DomainAssembly_ShouldHaveZeroExternalNuGetDependencies()
    {
        var referencedAssemblies = typeof(User).Assembly
            .GetReferencedAssemblies()
            .Select(a => a.Name ?? string.Empty)
            .ToList();

        Assert.All(referencedAssemblies, name =>
            Assert.True(
                name.StartsWith("System", StringComparison.Ordinal) ||
                name.Equals("netstandard", StringComparison.Ordinal),
                $"MBHMS.Domain không được phép tham chiếu thư viện ngoài: {name}"));
    }

    [Fact]
    public void Model_ShouldContainExactlySeventeenPascalCaseTables()
    {
        using var context = CreateContext();

        var expectedTables = new[]
        {
            "Users", "Buildings", "Rooms", "RoomImages", "ViewingRequests",
            "Tenants", "Contracts", "ContractMembers",
            "ElectricityReadings", "UtilityPriceSettings",
            "Invoices", "InvoiceExtraFees", "PaymentTransactions",
            "Tickets", "TicketComments", "Notifications", "AuditLogs"
        };

        var actualTables = context.Model.GetEntityTypes()
            .Select(e => e.GetTableName())
            .Where(t => t != null)
            .OrderBy(t => t)
            .ToArray();

        Assert.Equal(17, actualTables.Length);
        Assert.Equal(expectedTables.OrderBy(t => t).ToArray(), actualTables);
    }

    [Fact]
    public void MoneyColumns_ShouldAllUseNumericPrecisionTwelveScaleZero()
    {
        using var context = CreateContext();
        var model = context.Model;

        var moneyTargets = new (Type Entity, string Property)[]
        {
            (typeof(Room), nameof(Room.BasePrice)),
            (typeof(Contract), nameof(Contract.MonthlyRent)),
            (typeof(Contract), nameof(Contract.DepositAmount)),
            (typeof(Contract), nameof(Contract.RefundedDepositAmount)),
            (typeof(UtilityPriceSetting), nameof(UtilityPriceSetting.ElectricityUnitPrice)),
            (typeof(UtilityPriceSetting), nameof(UtilityPriceSetting.WaterUnitPricePerPerson)),
            (typeof(UtilityPriceSetting), nameof(UtilityPriceSetting.InternetUnitPricePerPerson)),
            (typeof(UtilityPriceSetting), nameof(UtilityPriceSetting.WasteUnitPricePerRoom)),
            (typeof(UtilityPriceSetting), nameof(UtilityPriceSetting.ParkingUnitPricePerVehicle)),
            (typeof(Invoice), nameof(Invoice.RoomPriceSnapshot)),
            (typeof(Invoice), nameof(Invoice.ElectricityPriceSnapshot)),
            (typeof(Invoice), nameof(Invoice.ElectricityAmount)),
            (typeof(Invoice), nameof(Invoice.WaterPriceSnapshot)),
            (typeof(Invoice), nameof(Invoice.WaterAmount)),
            (typeof(Invoice), nameof(Invoice.InternetPriceSnapshot)),
            (typeof(Invoice), nameof(Invoice.InternetAmount)),
            (typeof(Invoice), nameof(Invoice.WastePriceSnapshot)),
            (typeof(Invoice), nameof(Invoice.WasteAmount)),
            (typeof(Invoice), nameof(Invoice.ParkingPriceSnapshot)),
            (typeof(Invoice), nameof(Invoice.ParkingAmount)),
            (typeof(Invoice), nameof(Invoice.ExtraFeesAmount)),
            (typeof(Invoice), nameof(Invoice.TotalAmount)),
            (typeof(InvoiceExtraFee), nameof(InvoiceExtraFee.Amount)),
            (typeof(PaymentTransaction), nameof(PaymentTransaction.Amount))
        };

        foreach (var (entity, propertyName) in moneyTargets)
        {
            var prop = model.FindEntityType(entity)?.FindProperty(propertyName);
            Assert.NotNull(prop);
            Assert.Equal(12, prop.GetPrecision());
            Assert.Equal(0, prop.GetScale());
        }
    }

    [Fact]
    public void JsonbColumns_ShouldBeConfiguredAsJsonb()
    {
        using var context = CreateContext();
        var model = context.Model;

        Assert.Equal("jsonb", model.FindEntityType(typeof(PaymentTransaction))!
            .FindProperty(nameof(PaymentTransaction.GatewayResponsePayload))!.GetColumnType());
        Assert.Equal("jsonb", model.FindEntityType(typeof(AuditLog))!
            .FindProperty(nameof(AuditLog.OldValues))!.GetColumnType());
        Assert.Equal("jsonb", model.FindEntityType(typeof(AuditLog))!
            .FindProperty(nameof(AuditLog.NewValues))!.GetColumnType());
    }

    [Fact]
    public void PerformanceCompositeIndexes_AndCriticalUniqueIndexes_ShouldExist()
    {
        using var context = CreateContext();
        var model = context.Model;

        var roomIndexes = model.FindEntityType(typeof(Room))!.GetIndexes().ToList();
        Assert.Contains(roomIndexes, i => i.GetDatabaseName() == "IX_Rooms_BuildingId_Status");
        Assert.Contains(roomIndexes, i => i.IsUnique && i.Properties.Select(p => p.Name).SequenceEqual(new[] { "BuildingId", "RoomNumber" }));

        var invoiceIndexes = model.FindEntityType(typeof(Invoice))!.GetIndexes().ToList();
        Assert.Contains(invoiceIndexes, i => i.GetDatabaseName() == "IX_Invoices_BillingMonth_Status");
        Assert.Contains(invoiceIndexes, i => i.IsUnique && i.Properties.Single().Name == nameof(Invoice.InvoiceCode));

        var notificationIndexes = model.FindEntityType(typeof(Notification))!.GetIndexes().ToList();
        Assert.Contains(notificationIndexes, i => i.GetDatabaseName() == "IX_Notifications_UserId_IsRead");

        var readingIndexes = model.FindEntityType(typeof(ElectricityReading))!.GetIndexes().ToList();
        Assert.Contains(readingIndexes, i => i.IsUnique && i.Properties.Single().Name == nameof(ElectricityReading.ClientSyncId));
        Assert.Contains(readingIndexes, i => i.IsUnique && i.GetDatabaseName() == "IX_ElectricityReadings_RoomId_BillingMonth");

        var txIndexes = model.FindEntityType(typeof(PaymentTransaction))!.GetIndexes().ToList();
        Assert.Contains(txIndexes, i => i.IsUnique && i.Properties.Single().Name == nameof(PaymentTransaction.ExternalTransactionId));

        var tenantIndexes = model.FindEntityType(typeof(Tenant))!.GetIndexes().ToList();
        Assert.Contains(tenantIndexes, i => i.IsUnique && i.Properties.Single().Name == nameof(Tenant.IdentityNumber));
    }

    [Fact]
    public void CoreForeignKeys_ShouldEnforceExpectedDeleteBehaviors()
    {
        using var context = CreateContext();
        var model = context.Model;

        var buildingManagerFk = model.FindEntityType(typeof(Building))!
            .GetForeignKeys().Single(fk => fk.Properties.Single().Name == nameof(Building.ManagerId));
        Assert.Equal(DeleteBehavior.Restrict, buildingManagerFk.DeleteBehavior);

        var contractRoomFk = model.FindEntityType(typeof(Contract))!
            .GetForeignKeys().Single(fk => fk.Properties.Single().Name == nameof(Contract.RoomId));
        Assert.Equal(DeleteBehavior.Restrict, contractRoomFk.DeleteBehavior);

        var contractSelfFk = model.FindEntityType(typeof(Contract))!
            .GetForeignKeys().Single(fk => fk.Properties.Single().Name == nameof(Contract.PreviousContractId));
        Assert.Equal(DeleteBehavior.SetNull, contractSelfFk.DeleteBehavior);

        var invoiceContractFk = model.FindEntityType(typeof(Invoice))!
            .GetForeignKeys().Single(fk => fk.Properties.Single().Name == nameof(Invoice.ContractId));
        Assert.Equal(DeleteBehavior.Restrict, invoiceContractFk.DeleteBehavior);

        var auditUserFk = model.FindEntityType(typeof(AuditLog))!
            .GetForeignKeys().Single(fk => fk.Properties.Single().Name == nameof(AuditLog.PerformedByUserId));
        Assert.Equal(DeleteBehavior.SetNull, auditUserFk.DeleteBehavior);
    }
}
