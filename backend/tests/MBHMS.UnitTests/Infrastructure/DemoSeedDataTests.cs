using System.Diagnostics;
using MBHMS.Application.Common.Interfaces;
using MBHMS.Application.Features.Dashboard.DTOs;
using MBHMS.Application.Features.Reports.DTOs;
using MBHMS.Domain.Common;
using MBHMS.Domain.Enums;
using MBHMS.Infrastructure.Persistence;
using MBHMS.Infrastructure.Persistence.Interceptors;
using MBHMS.Infrastructure.Persistence.Seed;
using MBHMS.Infrastructure.Security;
using MBHMS.Infrastructure.Services;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging.Abstractions;
using Xunit;

namespace MBHMS.UnitTests.Infrastructure;

/// <summary>
/// Kiểm thử bộ dữ liệu mẫu quy mô thực tế SRS Mục 7.2 &amp; Ngày 61 (DbInitializer.SeedDemoDatasetAsync):
/// 1 Owner, 2 Manager (BR-14), 10 Tenant (BR-13), 3 Dãy trọ, 64 Phòng (3 loại &amp; 4 trạng thái),
/// 10 Hợp đồng ACTIVE, 6 tháng Điện &amp; Hóa đơn (4 trạng thái), 4 Tickets (4 trạng thái) &amp; Idempotency.
/// </summary>
public class DemoSeedDataTests
{
    private sealed class FakeClock : IDateTimeProvider
    {
        public DateTimeOffset Current { get; set; } = new(2027, 1, 19, 10, 0, 0, TimeSpan.FromHours(7));
        public DateTime Now => Current.DateTime;
        public DateTimeOffset NowOffset => Current;
        public DateTime UtcNow => Current.UtcDateTime;
        public DateOnly Today => DateOnly.FromDateTime(Current.DateTime);
    }

    private sealed class SystemOrUserContext : ICurrentUserService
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

    private static AppDbContext CreateDb(string dbName, IDateTimeProvider clock, ICurrentUserService user)
    {
        var options = new DbContextOptionsBuilder<AppDbContext>()
            .UseInMemoryDatabase(dbName)
            .Options;
        return new AppDbContext(
            options,
            new AuditableEntitySaveChangesInterceptor(clock, user),
            user,
            new AuditLogSaveChangesInterceptor(clock, user));
    }

    private static IConfiguration CreateConfig() => new ConfigurationBuilder()
        .AddInMemoryCollection(new Dictionary<string, string?>
        {
            ["Seed:OwnerEmail"] = "lan.owner@mbhms.vn",
            ["Seed:OwnerPassword"] = "Owner@2026!",
            ["Seed:DemoDefaultPassword"] = "Demo@2026!"
        })
        .Build();

    [Fact]
    public async Task SeedDemoDataset_CreatesExactSrsScale_1Owner_2Managers_10Tenants_3Buildings_64Rooms()
    {
        var dbName = nameof(SeedDemoDataset_CreatesExactSrsScale_1Owner_2Managers_10Tenants_3Buildings_64Rooms);
        var clock = new FakeClock();
        var hasher = new BcryptPasswordHasher();

        await using var db = CreateDb(dbName, clock, new SystemOrUserContext());
        await DbInitializer.SeedDemoDatasetAsync(db, hasher, clock, CreateConfig(), NullLogger.Instance);

        var users = await db.Users.IgnoreQueryFilters().ToListAsync();
        Assert.Equal(1, users.Count(u => u.Role == UserRole.Owner));
        Assert.Equal(2, users.Count(u => u.Role == UserRole.Manager));
        Assert.Equal(10, users.Count(u => u.Role == UserRole.Tenant));
        Assert.Equal(13, users.Count);

        var tenants = await db.Tenants.IgnoreQueryFilters().ToListAsync();
        Assert.Equal(10, tenants.Count);
        Assert.Equal(10, tenants.Select(t => t.IdentityNumber).Distinct().Count());
        Assert.All(tenants, t => Assert.Matches(@"^\d{12}$", t.IdentityNumber));

        var buildings = await db.Buildings.IgnoreQueryFilters().ToListAsync();
        Assert.Equal(3, buildings.Count);

        var rooms = await db.Rooms.IgnoreQueryFilters().ToListAsync();
        Assert.Equal(64, rooms.Count);
    }

    [Fact]
    public async Task SeedDemoDataset_DistributesAll3RoomTypesAnd4RoomStatuses_WithConsistentOccupiedContracts()
    {
        var dbName = nameof(SeedDemoDataset_DistributesAll3RoomTypesAnd4RoomStatuses_WithConsistentOccupiedContracts);
        var clock = new FakeClock();
        var hasher = new BcryptPasswordHasher();

        await using var db = CreateDb(dbName, clock, new SystemOrUserContext());
        await DbInitializer.SeedDemoDatasetAsync(db, hasher, clock, CreateConfig(), NullLogger.Instance);

        var rooms = await db.Rooms.IgnoreQueryFilters().ToListAsync();
        Assert.Contains(rooms, r => r.RoomType == RoomType.Single && r.MaxOccupants == 1);
        Assert.Contains(rooms, r => r.RoomType == RoomType.Double && r.MaxOccupants == 2);
        Assert.Contains(rooms, r => r.RoomType == RoomType.Family && r.MaxOccupants == 4);

        Assert.Equal(10, rooms.Count(r => r.Status == RoomStatus.Occupied));
        Assert.Equal(46, rooms.Count(r => r.Status == RoomStatus.Empty));
        Assert.Equal(5, rooms.Count(r => r.Status == RoomStatus.Deposited));
        Assert.Equal(3, rooms.Count(r => r.Status == RoomStatus.Maintenance));

        var contracts = await db.Contracts.IgnoreQueryFilters().ToListAsync();
        Assert.Equal(10, contracts.Count);
        Assert.All(contracts, c => Assert.Equal(ContractStatus.Active, c.Status));

        // 2 hợp đồng sắp hết hạn trong <= 30 ngày phục vụ demo ExpiringContractsBanner (FR-13, NOTE-05)
        var expiringSoonCount = contracts.Count(c => c.EndDate <= clock.Today.AddDays(30));
        Assert.Equal(2, expiringSoonCount);

        var occupiedRoomIds = rooms.Where(r => r.Status == RoomStatus.Occupied).Select(r => r.Id).ToHashSet();
        Assert.All(contracts, c => Assert.Contains(c.RoomId, occupiedRoomIds));
    }

    [Fact]
    public async Task SeedDemoDataset_PopulatesUtilityPrices_6MonthElectricity_4StatusInvoices_And4StatusTickets()
    {
        var dbName = nameof(SeedDemoDataset_PopulatesUtilityPrices_6MonthElectricity_4StatusInvoices_And4StatusTickets);
        var clock = new FakeClock();
        var hasher = new BcryptPasswordHasher();

        await using var db = CreateDb(dbName, clock, new SystemOrUserContext());
        await DbInitializer.SeedDemoDatasetAsync(db, hasher, clock, CreateConfig(), NullLogger.Instance);

        Assert.Equal(1, await db.UtilityPriceSettings.IgnoreQueryFilters().CountAsync());

        var readings = await db.ElectricityReadings.IgnoreQueryFilters().ToListAsync();
        Assert.Equal(60, readings.Count);
        Assert.Contains(readings, r => r.IsAbnormal); // FR-17 cảnh báo > 200%

        var invoices = await db.Invoices.IgnoreQueryFilters().ToListAsync();
        Assert.Equal(60, invoices.Count);
        Assert.Contains(invoices, i => i.Status == InvoiceStatus.Draft);
        Assert.Contains(invoices, i => i.Status == InvoiceStatus.Sent);
        Assert.Contains(invoices, i => i.Status == InvoiceStatus.Paid);
        Assert.Contains(invoices, i => i.Status == InvoiceStatus.Overdue);

        var txCount = await db.PaymentTransactions.IgnoreQueryFilters().CountAsync();
        Assert.Equal(invoices.Count(i => i.Status == InvoiceStatus.Paid), txCount);

        var tickets = await db.Tickets.IgnoreQueryFilters().ToListAsync();
        Assert.Equal(4, tickets.Count);
        Assert.Contains(tickets, t => t.Status == TicketStatus.New);
        Assert.Contains(tickets, t => t.Status == TicketStatus.InProgress);
        Assert.Contains(tickets, t => t.Status == TicketStatus.Resolved);
        Assert.Contains(tickets, t => t.Status == TicketStatus.Closed && t.Rating == 5);

        Assert.True(await db.TicketComments.IgnoreQueryFilters().CountAsync() >= 4);
        Assert.True(await db.Notifications.IgnoreQueryFilters().CountAsync() >= 6);
    }

    [Fact]
    public async Task SeedDemoDataset_HashesAllPasswordsWithBcrypt11_AndEnforcesManagerBuildingScope()
    {
        var dbName = nameof(SeedDemoDataset_HashesAllPasswordsWithBcrypt11_AndEnforcesManagerBuildingScope);
        var clock = new FakeClock();
        var hasher = new BcryptPasswordHasher();

        await using (var seedDb = CreateDb(dbName, clock, new SystemOrUserContext()))
        {
            await DbInitializer.SeedDemoDatasetAsync(seedDb, hasher, clock, CreateConfig(), NullLogger.Instance);
            var users = await seedDb.Users.IgnoreQueryFilters().ToListAsync();
            Assert.All(users, u => Assert.StartsWith("$2a$11$", u.PasswordHash));

            var owner = users.Single(u => u.Role == UserRole.Owner);
            Assert.True(hasher.Verify("Owner@2026!", owner.PasswordHash));

            var mgrA = users.Single(u => u.Email == "bao.manager@mbhms.vn");
            Assert.True(hasher.Verify("Demo@2026!", mgrA.PasswordHash));

            var buildingA = await seedDb.Buildings.IgnoreQueryFilters().SingleAsync(b => b.ManagerId == mgrA.Id);
            var mgrACtx = new SystemOrUserContext
            {
                UserId = mgrA.Id,
                Email = mgrA.Email,
                Role = UserRole.Manager,
                AssignedBuildingIds = new[] { buildingA.Id }
            };

            // Kiểm chứng Manager A chỉ thấy đúng 22 phòng thuộc Dãy A (BR-14)
            await using var mgrDb = CreateDb(dbName, clock, mgrACtx);
            var visibleRooms = await mgrDb.Rooms.ToListAsync();
            Assert.Equal(22, visibleRooms.Count);
            Assert.All(visibleRooms, r => Assert.Equal(buildingA.Id, r.BuildingId));
        }
    }

    [Fact]
    public async Task SeedDemoDataset_IsStrictlyIdempotent_WhenInvokedMultipleTimes()
    {
        var dbName = nameof(SeedDemoDataset_IsStrictlyIdempotent_WhenInvokedMultipleTimes);
        var clock = new FakeClock();
        var hasher = new BcryptPasswordHasher();
        var config = CreateConfig();

        await using var db = CreateDb(dbName, clock, new SystemOrUserContext());
        await DbInitializer.SeedDemoDatasetAsync(db, hasher, clock, config, NullLogger.Instance);
        await DbInitializer.SeedDemoDatasetAsync(db, hasher, clock, config, NullLogger.Instance);

        Assert.Equal(13, await db.Users.IgnoreQueryFilters().CountAsync());
        Assert.Equal(3, await db.Buildings.IgnoreQueryFilters().CountAsync());
        Assert.Equal(64, await db.Rooms.IgnoreQueryFilters().CountAsync());
        Assert.Equal(10, await db.Tenants.IgnoreQueryFilters().CountAsync());
        Assert.Equal(10, await db.Contracts.IgnoreQueryFilters().CountAsync());
        Assert.Equal(60, await db.Invoices.IgnoreQueryFilters().CountAsync());
        Assert.Equal(4, await db.Tickets.IgnoreQueryFilters().CountAsync());
    }

    [Fact]
    public async Task SeedDemoDataset_FeedsValidLiveDashboardAndRevenueReportsUnder3Seconds()
    {
        var dbName = nameof(SeedDemoDataset_FeedsValidLiveDashboardAndRevenueReportsUnder3Seconds);
        var clock = new FakeClock();
        var hasher = new BcryptPasswordHasher();

        Guid ownerId;
        await using (var seedDb = CreateDb(dbName, clock, new SystemOrUserContext()))
        {
            await DbInitializer.SeedDemoDatasetAsync(seedDb, hasher, clock, CreateConfig(), NullLogger.Instance);
            ownerId = (await seedDb.Users.IgnoreQueryFilters().SingleAsync(u => u.Role == UserRole.Owner)).Id;
        }

        var ownerCtx = new SystemOrUserContext { UserId = ownerId, Email = "lan.owner@mbhms.vn", Role = UserRole.Owner };
        await using var db = CreateDb(dbName, clock, ownerCtx);
        var dashboard = new DashboardService(db, ownerCtx, clock);
        var reports = new ReportService(db, ownerCtx, clock);

        var sw = Stopwatch.StartNew();
        var summary = await dashboard.GetSummaryAsync(new DashboardSummaryQueryDto { BillingMonth = "2027-01" });
        var revenue = await reports.GetRevenueReportAsync(new RevenueReportQueryDto { Months = 12 });
        var overdue = await reports.GetOverdueDebtsReportAsync(null);
        sw.Stop();

        Assert.True(sw.ElapsedMilliseconds < 3000, $"Dashboard + Reports trên bộ Seed 64 phòng mất {sw.ElapsedMilliseconds}ms.");
        Assert.Equal(64, summary.Kpis.TotalRooms);
        Assert.Equal(10, summary.Kpis.OccupiedRooms);
        Assert.Equal(2, summary.Kpis.OverdueInvoicesCount);
        Assert.Equal(2, summary.Kpis.OpenTicketsCount); // NEW + IN_PROGRESS
        Assert.Equal(12, revenue.Series.Count);
        Assert.True(revenue.TotalCollected12Months > 0m);
        Assert.Equal(2, overdue.TotalOverdueCount);
    }
}
