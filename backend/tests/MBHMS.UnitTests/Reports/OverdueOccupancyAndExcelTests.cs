using System.IO.Compression;
using System.Xml.Linq;
using MBHMS.Application.Common.Interfaces;
using MBHMS.Application.Features.Reports.DTOs;
using MBHMS.Domain.Common;
using MBHMS.Domain.Entities;
using MBHMS.Domain.Enums;
using MBHMS.Domain.Exceptions;
using MBHMS.Infrastructure.Persistence;
using MBHMS.Infrastructure.Persistence.Interceptors;
using MBHMS.Infrastructure.Services;
using Microsoft.EntityFrameworkCore;
using Xunit;

namespace MBHMS.UnitTests.Reports;

public class OverdueOccupancyAndExcelTests
{
    private sealed class FakeDateTimeProvider : IDateTimeProvider
    {
        public DateTimeOffset Current { get; set; } = new(2027, 1, 10, 9, 0, 0, TimeSpan.FromHours(7));
        public DateTime Now => Current.DateTime;
        public DateTimeOffset NowOffset => Current;
        public DateTime UtcNow => Current.UtcDateTime;
        public DateOnly Today => DateOnly.FromDateTime(Current.DateTime);
    }

    private sealed class FakeCurrentUserService : ICurrentUserService
    {
        public Guid? UserId { get; init; }
        public string? Email { get; init; }
        public UserRole? Role { get; init; }
        public IReadOnlyList<Guid> AssignedBuildingIds { get; init; } = Array.Empty<Guid>();
        public bool IsAuthenticated => UserId.HasValue && Role.HasValue;
        public bool IsOwner => IsAuthenticated && Role == UserRole.Owner;
        public bool IsManager => IsAuthenticated && Role == UserRole.Manager;
        public bool IsTenant => IsAuthenticated && Role == UserRole.Tenant;
    }

    private static AppDbContext CreateDb(string dbName, IDateTimeProvider clock, ICurrentUserService currentUser)
    {
        var options = new DbContextOptionsBuilder<AppDbContext>()
            .UseInMemoryDatabase(dbName)
            .Options;

        var auditable = new AuditableEntitySaveChangesInterceptor(clock, currentUser);
        var auditLog = new AuditLogSaveChangesInterceptor(clock, currentUser);
        return new AppDbContext(options, auditable, currentUser, auditLog);
    }

    private sealed record SeedData(
        Guid OwnerId,
        Guid ManagerAId,
        Guid TenantUserId,
        Guid BuildingAId,
        Guid BuildingBId,
        Guid BuildingEmptyId);

    private static async Task<SeedData> SeedAsync(AppDbContext db)
    {
        var ownerId = Guid.NewGuid();
        var managerAId = Guid.NewGuid();
        var tenantUserId = Guid.NewGuid();
        var buildingAId = Guid.NewGuid();
        var buildingBId = Guid.NewGuid();
        var buildingEmptyId = Guid.NewGuid();

        var roomA1 = Guid.NewGuid();
        var roomA2 = Guid.NewGuid();
        var roomB1 = Guid.NewGuid();
        var roomB2 = Guid.NewGuid();
        var tenantAId = Guid.NewGuid();
        var tenantBId = Guid.NewGuid();
        var contractA1 = Guid.NewGuid();
        var contractB1 = Guid.NewGuid();

        db.Users.AddRange(
            new User { Id = ownerId, Email = "owner@mbhms.vn", PasswordHash = "h", FullName = "Chị Lan", PhoneNumber = "0909123456", Role = UserRole.Owner, IsActive = true },
            new User { Id = managerAId, Email = "mana@mbhms.vn", PasswordHash = "h", FullName = "Trần Quốc Bảo", PhoneNumber = "0912345678", Role = UserRole.Manager, IsActive = true },
            new User { Id = tenantUserId, Email = "tenant@sv.vn", PasswordHash = "h", FullName = "Minh", PhoneNumber = "0987654321", Role = UserRole.Tenant, IsActive = true });

        db.Buildings.AddRange(
            new Building { Id = buildingAId, Name = "Dãy A - ĐHQG", Address = "Thủ Đức", TotalRooms = 2, ManagerId = managerAId },
            new Building { Id = buildingBId, Name = "Dãy B - ĐHQG", Address = "Thủ Đức", TotalRooms = 2, ManagerId = ownerId },
            new Building { Id = buildingEmptyId, Name = "Dãy C - Mới", Address = "Thủ Đức", TotalRooms = 0, ManagerId = ownerId });

        db.Rooms.AddRange(
            new Room { Id = roomA1, BuildingId = buildingAId, RoomNumber = "A101", RoomType = RoomType.Double, AreaSquareMeters = 22, BasePrice = 2500000m, MaxOccupants = 2, Status = RoomStatus.Occupied },
            new Room { Id = roomA2, BuildingId = buildingAId, RoomNumber = "A102", RoomType = RoomType.Single, AreaSquareMeters = 18, BasePrice = 1800000m, MaxOccupants = 1, Status = RoomStatus.Empty },
            new Room { Id = roomB1, BuildingId = buildingBId, RoomNumber = "B201", RoomType = RoomType.Double, AreaSquareMeters = 22, BasePrice = 2600000m, MaxOccupants = 2, Status = RoomStatus.Occupied },
            new Room { Id = roomB2, BuildingId = buildingBId, RoomNumber = "B202", RoomType = RoomType.Single, AreaSquareMeters = 18, BasePrice = 1900000m, MaxOccupants = 1, Status = RoomStatus.Maintenance });

        db.Tenants.AddRange(
            new Tenant { Id = tenantAId, UserId = tenantUserId, FullName = "Nguyễn Văn Minh", IdentityNumber = "079204001111", PhoneNumber = "0987654321", Email = "minh@sv.vn" },
            new Tenant { Id = tenantBId, FullName = "Đỗ Minh Tuấn", IdentityNumber = "079204002222", PhoneNumber = "0908776655", Email = "tuan@sv.vn" });

        db.Contracts.AddRange(
            new Contract
            {
                Id = contractA1,
                ContractCode = "HD-A101",
                RoomId = roomA1,
                RepresentativeTenantId = tenantAId,
                StartDate = new DateOnly(2026, 9, 1),
                EndDate = new DateOnly(2027, 8, 31),
                MonthlyRent = 2500000m,
                DepositAmount = 2500000m,
                Status = ContractStatus.Active
            },
            new Contract
            {
                Id = contractB1,
                ContractCode = "HD-B201",
                RoomId = roomB1,
                RepresentativeTenantId = tenantBId,
                StartDate = new DateOnly(2026, 6, 1),
                EndDate = new DateOnly(2027, 5, 31),
                MonthlyRent = 2600000m,
                DepositAmount = 2600000m,
                Status = ContractStatus.Active
            });

        // Today = 2027-01-10
        db.Invoices.AddRange(
            // A101 quá hạn 5 ngày (DueDate 2027-01-05)
            new Invoice
            {
                Id = Guid.NewGuid(),
                InvoiceCode = "HD202612A101",
                ContractId = contractA1,
                RoomId = roomA1,
                BillingMonth = "2026-12",
                TotalAmount = 3200000m,
                Status = InvoiceStatus.Overdue,
                DueDate = new DateOnly(2027, 1, 5)
            },
            // B201 quá hạn 36 ngày (DueDate 2026-12-05) -> phải đứng đầu khi sort DESC
            new Invoice
            {
                Id = Guid.NewGuid(),
                InvoiceCode = "HD202611B201",
                ContractId = contractB1,
                RoomId = roomB1,
                BillingMonth = "2026-11",
                TotalAmount = 3500000m,
                Status = InvoiceStatus.Overdue,
                DueDate = new DateOnly(2026, 12, 5)
            },
            // Hóa đơn đã PAID -> không thuộc công nợ quá hạn
            new Invoice
            {
                Id = Guid.NewGuid(),
                InvoiceCode = "HD202611A101",
                ContractId = contractA1,
                RoomId = roomA1,
                BillingMonth = "2026-11",
                TotalAmount = 3100000m,
                Status = InvoiceStatus.Paid,
                DueDate = new DateOnly(2026, 12, 5)
            });

        await db.SaveChangesAsync();

        return new SeedData(ownerId, managerAId, tenantUserId, buildingAId, buildingBId, buildingEmptyId);
    }

    private static string ReadSheetXmlFromXlsx(byte[] xlsxBytes)
    {
        Assert.True(xlsxBytes.Length > 100);
        // ZIP signature 'P' 'K'
        Assert.Equal((byte)'P', xlsxBytes[0]);
        Assert.Equal((byte)'K', xlsxBytes[1]);

        using var ms = new MemoryStream(xlsxBytes);
        using var zip = new ZipArchive(ms, ZipArchiveMode.Read);
        Assert.NotNull(zip.GetEntry("[Content_Types].xml"));
        Assert.NotNull(zip.GetEntry("xl/workbook.xml"));
        Assert.NotNull(zip.GetEntry("xl/styles.xml"));

        var sheetEntry = zip.GetEntry("xl/worksheets/sheet1.xml");
        Assert.NotNull(sheetEntry);
        using var reader = new StreamReader(sheetEntry!.Open());
        var xml = reader.ReadToEnd();
        // Đảm bảo XML hợp lệ không lỗi parse
        var doc = XDocument.Parse(xml);
        Assert.NotNull(doc.Root);
        return xml;
    }

    [Fact]
    public async Task OverdueDebts_ByOwner_SortsByOverdueDaysDescending_AndComputesTotals()
    {
        var dbName = Guid.NewGuid().ToString("N");
        var clock = new FakeDateTimeProvider();
        var owner = new FakeCurrentUserService { UserId = Guid.NewGuid(), Role = UserRole.Owner };

        await using var db = CreateDb(dbName, clock, owner);
        await SeedAsync(db);

        var service = new ReportService(db, owner, clock);
        var report = await service.GetOverdueDebtsReportAsync(buildingId: null);

        Assert.Equal(2, report.TotalOverdueCount);
        Assert.Equal(6700000m, report.TotalOverdueAmount);
        Assert.Equal(36, report.MaxOverdueDays);
        Assert.Equal(20.5m, report.AverageOverdueDays);
        Assert.Equal("HD202611B201", report.Items[0].InvoiceCode);
        Assert.Equal(36, report.Items[0].OverdueDays);
        Assert.Equal("HD202612A101", report.Items[1].InvoiceCode);
        Assert.Equal(5, report.Items[1].OverdueDays);
    }

    [Fact]
    public async Task OverdueDebts_ByOwner_FilterByBuildingId_ScopesCorrectly()
    {
        var dbName = Guid.NewGuid().ToString("N");
        var clock = new FakeDateTimeProvider();
        var owner = new FakeCurrentUserService { UserId = Guid.NewGuid(), Role = UserRole.Owner };

        await using var db = CreateDb(dbName, clock, owner);
        var seed = await SeedAsync(db);

        var service = new ReportService(db, owner, clock);
        var reportA = await service.GetOverdueDebtsReportAsync(seed.BuildingAId);

        Assert.Equal(1, reportA.TotalOverdueCount);
        Assert.Equal(3200000m, reportA.TotalOverdueAmount);
        Assert.Equal("HD202612A101", reportA.Items[0].InvoiceCode);
    }

    [Fact]
    public async Task OverdueDebts_ByManager_AutoScopedToAssignedBuilding_BR14()
    {
        var dbName = Guid.NewGuid().ToString("N");
        var clock = new FakeDateTimeProvider();
        var ownerSeed = new FakeCurrentUserService { UserId = Guid.NewGuid(), Role = UserRole.Owner };

        await using var seedDb = CreateDb(dbName, clock, ownerSeed);
        var seed = await SeedAsync(seedDb);

        var managerA = new FakeCurrentUserService
        {
            UserId = seed.ManagerAId,
            Role = UserRole.Manager,
            AssignedBuildingIds = new[] { seed.BuildingAId }
        };
        await using var db = CreateDb(dbName, clock, managerA);
        var service = new ReportService(db, managerA, clock);

        var report = await service.GetOverdueDebtsReportAsync(buildingId: null);

        Assert.Equal(1, report.TotalOverdueCount);
        Assert.Equal("HD202612A101", report.Items[0].InvoiceCode);
        Assert.DoesNotContain(report.Items, i => i.BuildingId == seed.BuildingBId);
    }

    [Fact]
    public async Task OverdueDebts_ByManager_RequestingUnassignedBuilding_ThrowsForbidden()
    {
        var dbName = Guid.NewGuid().ToString("N");
        var clock = new FakeDateTimeProvider();
        var ownerSeed = new FakeCurrentUserService { UserId = Guid.NewGuid(), Role = UserRole.Owner };

        await using var seedDb = CreateDb(dbName, clock, ownerSeed);
        var seed = await SeedAsync(seedDb);

        var managerA = new FakeCurrentUserService
        {
            UserId = seed.ManagerAId,
            Role = UserRole.Manager,
            AssignedBuildingIds = new[] { seed.BuildingAId }
        };
        await using var db = CreateDb(dbName, clock, managerA);
        var service = new ReportService(db, managerA, clock);

        await Assert.ThrowsAsync<ForbiddenAccessException>(() =>
            service.GetOverdueDebtsReportAsync(seed.BuildingBId));
    }

    [Fact]
    public async Task OverdueDebts_ByTenant_ThrowsForbidden()
    {
        var dbName = Guid.NewGuid().ToString("N");
        var clock = new FakeDateTimeProvider();
        var tenant = new FakeCurrentUserService { UserId = Guid.NewGuid(), Role = UserRole.Tenant };

        await using var db = CreateDb(dbName, clock, tenant);
        var service = new ReportService(db, tenant, clock);

        await Assert.ThrowsAsync<ForbiddenAccessException>(() =>
            service.GetOverdueDebtsReportAsync(buildingId: null));
    }

    [Fact]
    public async Task Occupancy_ByOwner_ReturnsCurrentBuildingBreakdownAndMonthlyTrend()
    {
        var dbName = Guid.NewGuid().ToString("N");
        var clock = new FakeDateTimeProvider();
        var owner = new FakeCurrentUserService { UserId = Guid.NewGuid(), Role = UserRole.Owner };

        await using var db = CreateDb(dbName, clock, owner);
        await SeedAsync(db);

        var service = new ReportService(db, owner, clock);
        var report = await service.GetOccupancyReportAsync(new OccupancyReportQueryDto { Months = 12 });

        Assert.Equal(4, report.TotalRooms);
        Assert.Equal(2, report.OccupiedRooms);
        Assert.Equal(1, report.EmptyRooms);
        Assert.Equal(50.0m, report.CurrentOccupancyRatePercent);
        Assert.Equal(3, report.Buildings.Count);
        Assert.Equal(12, report.MonthlySeries.Count);

        // Tháng 2026-07: chỉ có B201 có hợp đồng (StartDate 2026-06-01) -> 1/4 = 25%
        var jul2026 = report.MonthlySeries.Single(m => m.BillingMonth == "2026-07");
        Assert.Equal(1, jul2026.OccupiedRooms);
        Assert.Equal(25.0m, jul2026.OccupancyRatePercent);

        // Tháng 2026-10: cả A101 & B201 đều có hợp đồng -> 2/4 = 50%
        var oct2026 = report.MonthlySeries.Single(m => m.BillingMonth == "2026-10");
        Assert.Equal(2, oct2026.OccupiedRooms);
        Assert.Equal(50.0m, oct2026.OccupancyRatePercent);
    }

    [Fact]
    public async Task Occupancy_FilterByBuildingId_AndCustomMonths_WorksAccurately()
    {
        var dbName = Guid.NewGuid().ToString("N");
        var clock = new FakeDateTimeProvider();
        var owner = new FakeCurrentUserService { UserId = Guid.NewGuid(), Role = UserRole.Owner };

        await using var db = CreateDb(dbName, clock, owner);
        var seed = await SeedAsync(db);

        var service = new ReportService(db, owner, clock);
        var reportA = await service.GetOccupancyReportAsync(new OccupancyReportQueryDto
        {
            Months = 6,
            BuildingId = seed.BuildingAId
        });

        Assert.Equal(6, reportA.MonthlySeries.Count);
        Assert.Single(reportA.Buildings);
        Assert.Equal(2, reportA.TotalRooms);
        Assert.Equal(1, reportA.OccupiedRooms);
        Assert.Equal(50.0m, reportA.CurrentOccupancyRatePercent);
    }

    [Fact]
    public async Task Occupancy_ZeroRoomsBuilding_ReturnsZeroWithoutDivideByZero()
    {
        var dbName = Guid.NewGuid().ToString("N");
        var clock = new FakeDateTimeProvider();
        var owner = new FakeCurrentUserService { UserId = Guid.NewGuid(), Role = UserRole.Owner };

        await using var db = CreateDb(dbName, clock, owner);
        var seed = await SeedAsync(db);

        var service = new ReportService(db, owner, clock);
        var reportEmpty = await service.GetOccupancyReportAsync(new OccupancyReportQueryDto
        {
            Months = 6,
            BuildingId = seed.BuildingEmptyId
        });

        Assert.Equal(0, reportEmpty.TotalRooms);
        Assert.Equal(0m, reportEmpty.CurrentOccupancyRatePercent);
        Assert.All(reportEmpty.MonthlySeries, m => Assert.Equal(0m, m.OccupancyRatePercent));
    }

    [Fact]
    public async Task Occupancy_InvalidMonthsOrManagerRole_ThrowsExpectedExceptions()
    {
        var dbName = Guid.NewGuid().ToString("N");
        var clock = new FakeDateTimeProvider();
        var owner = new FakeCurrentUserService { UserId = Guid.NewGuid(), Role = UserRole.Owner };

        await using var db = CreateDb(dbName, clock, owner);
        var ownerSvc = new ReportService(db, owner, clock);

        var ex = await Assert.ThrowsAsync<BusinessRuleException>(() =>
            ownerSvc.GetOccupancyReportAsync(new OccupancyReportQueryDto { Months = 30 }));
        Assert.Equal("FR-42", ex.RuleCode);

        var manager = new FakeCurrentUserService { UserId = Guid.NewGuid(), Role = UserRole.Manager };
        var mgrSvc = new ReportService(db, manager, clock);
        await Assert.ThrowsAsync<ForbiddenAccessException>(() =>
            mgrSvc.GetOccupancyReportAsync(new OccupancyReportQueryDto()));
    }

    [Fact]
    public async Task ExportExcel_Revenue_ProducesValidOpenXmlXlsxWithExpectedHeadersAndRows()
    {
        var dbName = Guid.NewGuid().ToString("N");
        var clock = new FakeDateTimeProvider();
        var owner = new FakeCurrentUserService { UserId = Guid.NewGuid(), Role = UserRole.Owner };

        await using var db = CreateDb(dbName, clock, owner);
        await SeedAsync(db);

        var service = new ReportService(db, owner, clock);
        var file = await service.ExportReportExcelAsync(new ExportReportExcelQueryDto
        {
            ReportType = "revenue",
            Months = 12
        });

        Assert.Equal("MBHMS_BaoCao_DoanhThu_202701.xlsx", file.FileName);
        Assert.Equal("application/vnd.openxmlformats-officedocument.spreadsheetml.sheet", file.ContentType);

        var sheetXml = ReadSheetXmlFromXlsx(file.Content);
        Assert.Contains("Doanh thu đã thu", sheetXml);
        Assert.Contains("3100000", sheetXml);
        Assert.Contains("TỔNG CỘNG", sheetXml);
    }

    [Fact]
    public async Task ExportExcel_OverdueDebts_ProducesValidOpenXmlXlsxWithOverdueRows()
    {
        var dbName = Guid.NewGuid().ToString("N");
        var clock = new FakeDateTimeProvider();
        var owner = new FakeCurrentUserService { UserId = Guid.NewGuid(), Role = UserRole.Owner };

        await using var db = CreateDb(dbName, clock, owner);
        await SeedAsync(db);

        var service = new ReportService(db, owner, clock);
        var file = await service.ExportReportExcelAsync(new ExportReportExcelQueryDto
        {
            ReportType = "overdue-debts"
        });

        Assert.Equal("MBHMS_BaoCao_CongNo_202701.xlsx", file.FileName);
        var sheetXml = ReadSheetXmlFromXlsx(file.Content);
        Assert.Contains("HD202611B201", sheetXml);
        Assert.Contains("HD202612A101", sheetXml);
        Assert.Contains("6700000", sheetXml);
    }

    [Fact]
    public async Task ExportExcel_Occupancy_ProducesValidOpenXmlXlsxWithOccupancyRows()
    {
        var dbName = Guid.NewGuid().ToString("N");
        var clock = new FakeDateTimeProvider();
        var owner = new FakeCurrentUserService { UserId = Guid.NewGuid(), Role = UserRole.Owner };

        await using var db = CreateDb(dbName, clock, owner);
        await SeedAsync(db);

        var service = new ReportService(db, owner, clock);
        var file = await service.ExportReportExcelAsync(new ExportReportExcelQueryDto
        {
            ReportType = "occupancy",
            Months = 12
        });

        Assert.Equal("MBHMS_BaoCao_LapDay_202701.xlsx", file.FileName);
        var sheetXml = ReadSheetXmlFromXlsx(file.Content);
        Assert.Contains("Dãy A - ĐHQG", sheetXml);
        Assert.Contains("Dãy B - ĐHQG", sheetXml);
        Assert.Contains("Tỷ lệ lấp đầy", sheetXml);
    }

    [Fact]
    public async Task ExportExcel_InvalidReportType_ThrowsBusinessRuleException_FR43()
    {
        var dbName = Guid.NewGuid().ToString("N");
        var clock = new FakeDateTimeProvider();
        var owner = new FakeCurrentUserService { UserId = Guid.NewGuid(), Role = UserRole.Owner };

        await using var db = CreateDb(dbName, clock, owner);
        var service = new ReportService(db, owner, clock);

        var ex = await Assert.ThrowsAsync<BusinessRuleException>(() =>
            service.ExportReportExcelAsync(new ExportReportExcelQueryDto { ReportType = "unknown" }));

        Assert.Equal("FR-43", ex.RuleCode);
    }

    [Fact]
    public async Task ExportExcel_ByManagerOrTenant_ThrowsForbiddenAccessException()
    {
        var dbName = Guid.NewGuid().ToString("N");
        var clock = new FakeDateTimeProvider();

        var manager = new FakeCurrentUserService { UserId = Guid.NewGuid(), Role = UserRole.Manager };
        await using (var dbMgr = CreateDb(dbName, clock, manager))
        {
            var svc = new ReportService(dbMgr, manager, clock);
            await Assert.ThrowsAsync<ForbiddenAccessException>(() =>
                svc.ExportReportExcelAsync(new ExportReportExcelQueryDto { ReportType = "revenue" }));
        }

        var tenant = new FakeCurrentUserService { UserId = Guid.NewGuid(), Role = UserRole.Tenant };
        await using var dbTenant = CreateDb(dbName, clock, tenant);
        var tenantSvc = new ReportService(dbTenant, tenant, clock);
        await Assert.ThrowsAsync<ForbiddenAccessException>(() =>
            tenantSvc.ExportReportExcelAsync(new ExportReportExcelQueryDto { ReportType = "overdue-debts" }));
    }
}
