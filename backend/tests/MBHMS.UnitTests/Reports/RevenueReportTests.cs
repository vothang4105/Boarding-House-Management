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

public class RevenueReportTests
{
    private sealed class FakeDateTimeProvider : IDateTimeProvider
    {
        public DateTimeOffset Current { get; set; } = new(2027, 1, 9, 10, 0, 0, TimeSpan.FromHours(7));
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

    private sealed record SeedData(Guid OwnerId, Guid BuildingAId, Guid BuildingBId);

    private static async Task<SeedData> SeedAsync(AppDbContext db)
    {
        var ownerId = Guid.NewGuid();
        var buildingAId = Guid.NewGuid();
        var buildingBId = Guid.NewGuid();
        var roomAId = Guid.NewGuid();
        var roomBId = Guid.NewGuid();
        var tenantId = Guid.NewGuid();
        var contractAId = Guid.NewGuid();
        var contractBId = Guid.NewGuid();

        db.Users.Add(new User
        {
            Id = ownerId,
            Email = "owner@mbhms.vn",
            PasswordHash = "h",
            FullName = "Chị Lan",
            PhoneNumber = "0909123456",
            Role = UserRole.Owner,
            IsActive = true
        });

        db.Buildings.AddRange(
            new Building { Id = buildingAId, Name = "Dãy A - ĐHQG", Address = "Thủ Đức", TotalRooms = 24, ManagerId = ownerId },
            new Building { Id = buildingBId, Name = "Dãy B - ĐHQG", Address = "Thủ Đức", TotalRooms = 20, ManagerId = ownerId });

        db.Rooms.AddRange(
            new Room { Id = roomAId, BuildingId = buildingAId, RoomNumber = "A101", RoomType = RoomType.Double, AreaSquareMeters = 22, BasePrice = 2500000m, MaxOccupants = 2, Status = RoomStatus.Occupied },
            new Room { Id = roomBId, BuildingId = buildingBId, RoomNumber = "B201", RoomType = RoomType.Single, AreaSquareMeters = 18, BasePrice = 2000000m, MaxOccupants = 1, Status = RoomStatus.Occupied });

        db.Tenants.Add(new Tenant
        {
            Id = tenantId,
            FullName = "Nguyễn Văn Minh",
            IdentityNumber = "079204001111",
            PhoneNumber = "0987654321",
            Email = "minh@sv.vn"
        });

        db.Contracts.AddRange(
            new Contract { Id = contractAId, ContractCode = "HD-A101", RoomId = roomAId, RepresentativeTenantId = tenantId, StartDate = new DateOnly(2025, 1, 1), EndDate = new DateOnly(2027, 12, 31), MonthlyRent = 2500000m, DepositAmount = 2500000m, Status = ContractStatus.Active },
            new Contract { Id = contractBId, ContractCode = "HD-B201", RoomId = roomBId, RepresentativeTenantId = tenantId, StartDate = new DateOnly(2025, 1, 1), EndDate = new DateOnly(2027, 12, 31), MonthlyRent = 2000000m, DepositAmount = 2000000m, Status = ContractStatus.Active });

        var deletedInvoice = new Invoice
        {
            Id = Guid.NewGuid(),
            InvoiceCode = "HD202701DEL",
            ContractId = contractAId,
            RoomId = roomAId,
            BillingMonth = "2027-01",
            TotalAmount = 9000000m,
            Status = InvoiceStatus.Paid,
            DueDate = new DateOnly(2027, 2, 5)
        };

        db.Invoices.AddRange(
            // Tháng 2026-11: A PAID 3.000.000 + B PAID 2.400.000 = 5.400.000 (BestMonth)
            new Invoice { Id = Guid.NewGuid(), InvoiceCode = "HD202611A101", ContractId = contractAId, RoomId = roomAId, BillingMonth = "2026-11", TotalAmount = 3000000m, Status = InvoiceStatus.Paid, DueDate = new DateOnly(2026, 12, 5) },
            new Invoice { Id = Guid.NewGuid(), InvoiceCode = "HD202611B201", ContractId = contractBId, RoomId = roomBId, BillingMonth = "2026-11", TotalAmount = 2400000m, Status = InvoiceStatus.Paid, DueDate = new DateOnly(2026, 12, 5) },
            // Tháng 2026-12: A PAID 3.200.000 + B OVERDUE 2.500.000
            new Invoice { Id = Guid.NewGuid(), InvoiceCode = "HD202612A101", ContractId = contractAId, RoomId = roomAId, BillingMonth = "2026-12", TotalAmount = 3200000m, Status = InvoiceStatus.Paid, DueDate = new DateOnly(2027, 1, 5) },
            new Invoice { Id = Guid.NewGuid(), InvoiceCode = "HD202612B201", ContractId = contractBId, RoomId = roomBId, BillingMonth = "2026-12", TotalAmount = 2500000m, Status = InvoiceStatus.Overdue, DueDate = new DateOnly(2027, 1, 5) },
            // Tháng 2027-01: A PAID 3.400.000 + B SENT 2.600.000 + DRAFT 1.000.000 + CANCELLED 1.500.000
            new Invoice { Id = Guid.NewGuid(), InvoiceCode = "HD202701A101", ContractId = contractAId, RoomId = roomAId, BillingMonth = "2027-01", TotalAmount = 3400000m, Status = InvoiceStatus.Paid, DueDate = new DateOnly(2027, 2, 5) },
            new Invoice { Id = Guid.NewGuid(), InvoiceCode = "HD202701B201", ContractId = contractBId, RoomId = roomBId, BillingMonth = "2027-01", TotalAmount = 2600000m, Status = InvoiceStatus.Sent, DueDate = new DateOnly(2027, 2, 5) },
            new Invoice { Id = Guid.NewGuid(), InvoiceCode = "HD202701DRF", ContractId = contractAId, RoomId = roomAId, BillingMonth = "2027-01", TotalAmount = 1000000m, Status = InvoiceStatus.Draft, DueDate = new DateOnly(2027, 2, 5) },
            new Invoice { Id = Guid.NewGuid(), InvoiceCode = "HD202701CAN", ContractId = contractAId, RoomId = roomAId, BillingMonth = "2027-01", TotalAmount = 1500000m, Status = InvoiceStatus.Cancelled, DueDate = new DateOnly(2027, 2, 5) },
            // Ngoài cửa sổ 12 tháng (2025-12) -> phải bị loại trừ khỏi cửa sổ 2026-02..2027-01
            new Invoice { Id = Guid.NewGuid(), InvoiceCode = "HD202512A101", ContractId = contractAId, RoomId = roomAId, BillingMonth = "2025-12", TotalAmount = 4000000m, Status = InvoiceStatus.Paid, DueDate = new DateOnly(2026, 1, 5) },
            deletedInvoice);

        await db.SaveChangesAsync();

        deletedInvoice.IsDeleted = true;
        await db.SaveChangesAsync();

        return new SeedData(ownerId, buildingAId, buildingBId);
    }

    [Fact]
    public async Task GetRevenueReport_Default12Months_ReturnsContinuousZeroFilledChronologicalSeries()
    {
        var dbName = Guid.NewGuid().ToString("N");
        var clock = new FakeDateTimeProvider();
        var owner = new FakeCurrentUserService { UserId = Guid.NewGuid(), Role = UserRole.Owner };

        await using var db = CreateDb(dbName, clock, owner);
        await SeedAsync(db);

        var service = new ReportService(db, owner, clock);
        var report = await service.GetRevenueReportAsync(new RevenueReportQueryDto());

        Assert.Equal("VND", report.Currency);
        Assert.Equal(12, report.Months);
        Assert.Equal(12, report.Series.Count);
        Assert.Equal("2026-02", report.Series[0].BillingMonth);
        Assert.Equal("02/2026", report.Series[0].MonthLabel);
        Assert.Equal("2027-01", report.Series[11].BillingMonth);
        Assert.Equal("01/2027", report.Series[11].MonthLabel);
        // Tháng không có hóa đơn được zero-fill sạch
        Assert.Equal(0m, report.Series[0].PaidAmount);
        Assert.Equal(0m, report.Series[0].ExpectedAmount);
    }

    [Fact]
    public async Task GetRevenueReport_AggregatesPaidPendingOverdueAndCumulativeTotalsAccurately()
    {
        var dbName = Guid.NewGuid().ToString("N");
        var clock = new FakeDateTimeProvider();
        var owner = new FakeCurrentUserService { UserId = Guid.NewGuid(), Role = UserRole.Owner };

        await using var db = CreateDb(dbName, clock, owner);
        await SeedAsync(db);

        var service = new ReportService(db, owner, clock);
        var report = await service.GetRevenueReportAsync(new RevenueReportQueryDto { Months = 12 });

        // Paid: 5.400.000 (11/2026) + 3.200.000 (12/2026) + 3.400.000 (01/2027) = 12.000.000
        Assert.Equal(12000000m, report.TotalCollected12Months);
        // Overdue: 2.500.000 (12/2026)
        Assert.Equal(2500000m, report.TotalOverdue12Months);
        // Expected: 12.000.000 + 2.600.000 (SENT) + 2.500.000 (OVERDUE) = 17.100.000
        Assert.Equal(17100000m, report.TotalExpected12Months);

        var jan2027 = report.Series.Single(s => s.BillingMonth == "2027-01");
        Assert.Equal(3400000m, jan2027.PaidAmount);
        Assert.Equal(2600000m, jan2027.PendingAmount);
        Assert.Equal(0m, jan2027.OverdueAmount);
        Assert.Equal(1, jan2027.PaidCount);
        Assert.Equal(1, jan2027.UnpaidCount);
    }

    [Fact]
    public async Task GetRevenueReport_IdentifiesBestMonthAndAverageMonthlyRevenue()
    {
        var dbName = Guid.NewGuid().ToString("N");
        var clock = new FakeDateTimeProvider();
        var owner = new FakeCurrentUserService { UserId = Guid.NewGuid(), Role = UserRole.Owner };

        await using var db = CreateDb(dbName, clock, owner);
        await SeedAsync(db);

        var service = new ReportService(db, owner, clock);
        var report = await service.GetRevenueReportAsync(new RevenueReportQueryDto { Months = 12 });

        Assert.Equal(1000000m, report.AverageMonthlyRevenue); // 12.000.000 / 12
        Assert.NotNull(report.BestMonth);
        Assert.Equal("2026-11", report.BestMonth!.BillingMonth);
        Assert.Equal("11/2026", report.BestMonth.MonthLabel);
        Assert.Equal(5400000m, report.BestMonth.PaidAmount);
    }

    [Fact]
    public async Task GetRevenueReport_FilterByBuildingId_ScopesRevenueToSingleBuilding()
    {
        var dbName = Guid.NewGuid().ToString("N");
        var clock = new FakeDateTimeProvider();
        var owner = new FakeCurrentUserService { UserId = Guid.NewGuid(), Role = UserRole.Owner };

        await using var db = CreateDb(dbName, clock, owner);
        var seed = await SeedAsync(db);

        var service = new ReportService(db, owner, clock);
        var reportA = await service.GetRevenueReportAsync(new RevenueReportQueryDto
        {
            Months = 12,
            BuildingId = seed.BuildingAId
        });

        Assert.Equal(seed.BuildingAId, reportA.BuildingId);
        Assert.Equal("Dãy A - ĐHQG", reportA.BuildingName);
        Assert.Equal(9600000m, reportA.TotalCollected12Months); // 3.0 + 3.2 + 3.4
        Assert.Equal(0m, reportA.TotalOverdue12Months);
        Assert.Equal("2027-01", reportA.BestMonth!.BillingMonth);
    }

    [Fact]
    public async Task GetRevenueReport_CustomMonthsWindow_ReturnsRequestedNumberOfMonths()
    {
        var dbName = Guid.NewGuid().ToString("N");
        var clock = new FakeDateTimeProvider();
        var owner = new FakeCurrentUserService { UserId = Guid.NewGuid(), Role = UserRole.Owner };

        await using var db = CreateDb(dbName, clock, owner);
        await SeedAsync(db);

        var service = new ReportService(db, owner, clock);
        var report6 = await service.GetRevenueReportAsync(new RevenueReportQueryDto { Months = 6 });

        Assert.Equal(6, report6.Months);
        Assert.Equal(6, report6.Series.Count);
        Assert.Equal("2026-08", report6.Series[0].BillingMonth);
        Assert.Equal("2027-01", report6.Series[5].BillingMonth);
        Assert.Equal(2000000m, report6.AverageMonthlyRevenue); // 12.000.000 / 6
    }

    [Fact]
    public async Task GetRevenueReport_ExcludesDraftCancelledDeletedAndOutOfWindowInvoices()
    {
        var dbName = Guid.NewGuid().ToString("N");
        var clock = new FakeDateTimeProvider();
        var owner = new FakeCurrentUserService { UserId = Guid.NewGuid(), Role = UserRole.Owner };

        await using var db = CreateDb(dbName, clock, owner);
        await SeedAsync(db);

        var service = new ReportService(db, owner, clock);
        var report = await service.GetRevenueReportAsync(new RevenueReportQueryDto { Months = 12 });

        // Không cộng 1M Draft, 1.5M Cancelled, 9M Deleted, 4M của 2025-12
        Assert.Equal(12000000m, report.TotalCollected12Months);
        Assert.Equal(17100000m, report.TotalExpected12Months);
    }

    [Fact]
    public async Task GetRevenueReport_WhenNoInvoicesExist_ReturnsZeroTotalsAndNullBestMonth()
    {
        var dbName = Guid.NewGuid().ToString("N");
        var clock = new FakeDateTimeProvider();
        var owner = new FakeCurrentUserService { UserId = Guid.NewGuid(), Role = UserRole.Owner };

        await using var db = CreateDb(dbName, clock, owner);

        var service = new ReportService(db, owner, clock);
        var report = await service.GetRevenueReportAsync(new RevenueReportQueryDto { Months = 12 });

        Assert.Equal(12, report.Series.Count);
        Assert.Equal(0m, report.TotalCollected12Months);
        Assert.Equal(0m, report.AverageMonthlyRevenue);
        Assert.Null(report.BestMonth);
    }

    [Fact]
    public async Task GetRevenueReport_InvalidMonthsRange_ThrowsBusinessRuleException_FR40()
    {
        var dbName = Guid.NewGuid().ToString("N");
        var clock = new FakeDateTimeProvider();
        var owner = new FakeCurrentUserService { UserId = Guid.NewGuid(), Role = UserRole.Owner };

        await using var db = CreateDb(dbName, clock, owner);
        var service = new ReportService(db, owner, clock);

        var exLow = await Assert.ThrowsAsync<BusinessRuleException>(() =>
            service.GetRevenueReportAsync(new RevenueReportQueryDto { Months = 0 }));
        Assert.Equal("FR-40", exLow.RuleCode);

        var exHigh = await Assert.ThrowsAsync<BusinessRuleException>(() =>
            service.GetRevenueReportAsync(new RevenueReportQueryDto { Months = 25 }));
        Assert.Equal("FR-40", exHigh.RuleCode);
    }

    [Fact]
    public async Task GetRevenueReport_MissingBuildingId_ThrowsNotFoundException()
    {
        var dbName = Guid.NewGuid().ToString("N");
        var clock = new FakeDateTimeProvider();
        var owner = new FakeCurrentUserService { UserId = Guid.NewGuid(), Role = UserRole.Owner };

        await using var db = CreateDb(dbName, clock, owner);
        var service = new ReportService(db, owner, clock);

        await Assert.ThrowsAsync<NotFoundException>(() =>
            service.GetRevenueReportAsync(new RevenueReportQueryDto { BuildingId = Guid.NewGuid() }));
    }

    [Fact]
    public async Task GetRevenueReport_ByManager_ThrowsForbiddenAccessException()
    {
        var dbName = Guid.NewGuid().ToString("N");
        var clock = new FakeDateTimeProvider();
        var manager = new FakeCurrentUserService { UserId = Guid.NewGuid(), Role = UserRole.Manager };

        await using var db = CreateDb(dbName, clock, manager);
        var service = new ReportService(db, manager, clock);

        await Assert.ThrowsAsync<ForbiddenAccessException>(() =>
            service.GetRevenueReportAsync(new RevenueReportQueryDto()));
    }

    [Fact]
    public async Task GetRevenueReport_ByTenant_ThrowsForbiddenAccessException()
    {
        var dbName = Guid.NewGuid().ToString("N");
        var clock = new FakeDateTimeProvider();
        var tenant = new FakeCurrentUserService { UserId = Guid.NewGuid(), Role = UserRole.Tenant };

        await using var db = CreateDb(dbName, clock, tenant);
        var service = new ReportService(db, tenant, clock);

        await Assert.ThrowsAsync<ForbiddenAccessException>(() =>
            service.GetRevenueReportAsync(new RevenueReportQueryDto()));
    }

    [Fact]
    public async Task GetRevenueReport_Unauthenticated_ThrowsUnauthorizedAccessException()
    {
        var dbName = Guid.NewGuid().ToString("N");
        var clock = new FakeDateTimeProvider();
        var anonymous = new FakeCurrentUserService();

        await using var db = CreateDb(dbName, clock, anonymous);
        var service = new ReportService(db, anonymous, clock);

        await Assert.ThrowsAsync<UnauthorizedAccessException>(() =>
            service.GetRevenueReportAsync(new RevenueReportQueryDto()));
    }
}
