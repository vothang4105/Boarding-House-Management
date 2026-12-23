using System.Diagnostics;
using MBHMS.Application.Common.Interfaces;
using MBHMS.Application.Features.Dashboard.DTOs;
using MBHMS.Domain.Common;
using MBHMS.Domain.Entities;
using MBHMS.Domain.Enums;
using MBHMS.Domain.Exceptions;
using MBHMS.Infrastructure.Persistence;
using MBHMS.Infrastructure.Persistence.Interceptors;
using MBHMS.Infrastructure.Services;
using Microsoft.EntityFrameworkCore;
using Xunit;

namespace MBHMS.UnitTests.Dashboard;

public class DashboardSummaryTests
{
    private sealed class FakeDateTimeProvider : IDateTimeProvider
    {
        public DateTimeOffset Current { get; set; } = new(2027, 1, 8, 9, 0, 0, TimeSpan.FromHours(7));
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
        Guid ManagerId,
        Guid TenantUserId,
        Guid BuildingAId,
        Guid BuildingBId,
        Guid BuildingEmptyId);

    private static async Task<SeedData> SeedStandardAsync(AppDbContext db, FakeDateTimeProvider clock)
    {
        var ownerId = Guid.NewGuid();
        var managerId = Guid.NewGuid();
        var tenantUserId = Guid.NewGuid();

        var buildingAId = Guid.NewGuid();
        var buildingBId = Guid.NewGuid();
        var buildingEmptyId = Guid.NewGuid();

        var roomA1 = Guid.NewGuid();
        var roomA2 = Guid.NewGuid();
        var roomA3 = Guid.NewGuid();
        var roomB1 = Guid.NewGuid();
        var roomB2 = Guid.NewGuid();
        var roomDeleted = Guid.NewGuid();

        var tenantId = Guid.NewGuid();
        var contractA1 = Guid.NewGuid();
        var contractA2 = Guid.NewGuid();
        var contractB1 = Guid.NewGuid();

        db.Users.AddRange(
            new User { Id = ownerId, Email = "owner@mbhms.vn", PasswordHash = "h", FullName = "Chị Lan", PhoneNumber = "0909123456", Role = UserRole.Owner, IsActive = true },
            new User { Id = managerId, Email = "manager@mbhms.vn", PasswordHash = "h", FullName = "Bảo", PhoneNumber = "0912345678", Role = UserRole.Manager, IsActive = true },
            new User { Id = tenantUserId, Email = "tenant@sv.vn", PasswordHash = "h", FullName = "Minh", PhoneNumber = "0987654321", Role = UserRole.Tenant, IsActive = true });

        db.Buildings.AddRange(
            new Building { Id = buildingBId, Name = "Dãy B - ĐHQG", Address = "Thủ Đức", TotalRooms = 2, ManagerId = ownerId },
            new Building { Id = buildingAId, Name = "Dãy A - ĐHQG", Address = "Thủ Đức", TotalRooms = 3, ManagerId = managerId },
            new Building { Id = buildingEmptyId, Name = "Dãy C - Trống", Address = "Thủ Đức", TotalRooms = 0, ManagerId = ownerId });

        var deletedRoomEntity = new Room { Id = roomDeleted, BuildingId = buildingAId, RoomNumber = "A999", RoomType = RoomType.Single, AreaSquareMeters = 18, BasePrice = 1800000m, MaxOccupants = 1, Status = RoomStatus.Occupied };
        db.Rooms.AddRange(
            new Room { Id = roomA1, BuildingId = buildingAId, RoomNumber = "A101", RoomType = RoomType.Double, AreaSquareMeters = 22, BasePrice = 2500000m, MaxOccupants = 2, Status = RoomStatus.Occupied },
            new Room { Id = roomA2, BuildingId = buildingAId, RoomNumber = "A102", RoomType = RoomType.Single, AreaSquareMeters = 18, BasePrice = 1800000m, MaxOccupants = 1, Status = RoomStatus.Empty },
            new Room { Id = roomA3, BuildingId = buildingAId, RoomNumber = "A103", RoomType = RoomType.Single, AreaSquareMeters = 18, BasePrice = 1800000m, MaxOccupants = 1, Status = RoomStatus.Deposited },
            new Room { Id = roomB1, BuildingId = buildingBId, RoomNumber = "B201", RoomType = RoomType.Double, AreaSquareMeters = 22, BasePrice = 2600000m, MaxOccupants = 2, Status = RoomStatus.Occupied },
            new Room { Id = roomB2, BuildingId = buildingBId, RoomNumber = "B202", RoomType = RoomType.Single, AreaSquareMeters = 18, BasePrice = 1900000m, MaxOccupants = 1, Status = RoomStatus.Maintenance },
            deletedRoomEntity);

        db.Tenants.Add(new Tenant
        {
            Id = tenantId,
            UserId = tenantUserId,
            FullName = "Nguyễn Văn Minh",
            IdentityNumber = "079204001111",
            PhoneNumber = "0987654321",
            Email = "tenant@sv.vn"
        });

        db.Contracts.AddRange(
            new Contract
            {
                Id = contractA1,
                ContractCode = "HD-A101",
                RoomId = roomA1,
                RepresentativeTenantId = tenantId,
                StartDate = new DateOnly(2026, 2, 1),
                EndDate = clock.Today.AddDays(15), // Trong ngưỡng 30 ngày
                MonthlyRent = 2500000m,
                DepositAmount = 2500000m,
                Status = ContractStatus.Active
            },
            new Contract
            {
                Id = contractA2,
                ContractCode = "HD-A102-OLD",
                RoomId = roomA2,
                RepresentativeTenantId = tenantId,
                StartDate = new DateOnly(2025, 1, 1),
                EndDate = clock.Today.AddDays(10), // Không Active -> không đếm
                MonthlyRent = 1800000m,
                DepositAmount = 1800000m,
                Status = ContractStatus.Terminated
            },
            new Contract
            {
                Id = contractB1,
                ContractCode = "HD-B201",
                RoomId = roomB1,
                RepresentativeTenantId = tenantId,
                StartDate = new DateOnly(2026, 9, 1),
                EndDate = clock.Today.AddDays(90), // Ngoài ngưỡng 30 ngày
                MonthlyRent = 2600000m,
                DepositAmount = 2600000m,
                Status = ContractStatus.Active
            });

        var deletedInvoiceEntity = new Invoice
        {
            Id = Guid.NewGuid(),
            InvoiceCode = "HD202701DEL",
            ContractId = contractA1,
            RoomId = roomA1,
            BillingMonth = "2027-01",
            TotalAmount = 9999999m,
            Status = InvoiceStatus.Overdue,
            DueDate = new DateOnly(2027, 1, 5)
        };

        db.Invoices.AddRange(
            // Tháng 2027-01: A1 PAID 3.000.000, B1 SENT 3.500.000, A2 DRAFT 1.000.000 (không tính dự thu)
            new Invoice
            {
                Id = Guid.NewGuid(),
                InvoiceCode = "HD202701A101",
                ContractId = contractA1,
                RoomId = roomA1,
                BillingMonth = "2027-01",
                TotalAmount = 3000000m,
                Status = InvoiceStatus.Paid,
                DueDate = new DateOnly(2027, 2, 5)
            },
            new Invoice
            {
                Id = Guid.NewGuid(),
                InvoiceCode = "HD202701B201",
                ContractId = contractB1,
                RoomId = roomB1,
                BillingMonth = "2027-01",
                TotalAmount = 3500000m,
                Status = InvoiceStatus.Sent,
                DueDate = new DateOnly(2027, 2, 5)
            },
            new Invoice
            {
                Id = Guid.NewGuid(),
                InvoiceCode = "HD202701A102",
                ContractId = contractA2,
                RoomId = roomA2,
                BillingMonth = "2027-01",
                TotalAmount = 1000000m,
                Status = InvoiceStatus.Draft,
                DueDate = new DateOnly(2027, 2, 5)
            },
            // Tháng cũ 2026-12: B1 OVERDUE 2.800.000 (vẫn tính vào tổng OVERDUE hiện hữu), A1 PAID 2.900.000
            new Invoice
            {
                Id = Guid.NewGuid(),
                InvoiceCode = "HD202612B201",
                ContractId = contractB1,
                RoomId = roomB1,
                BillingMonth = "2026-12",
                TotalAmount = 2800000m,
                Status = InvoiceStatus.Overdue,
                DueDate = new DateOnly(2027, 1, 5)
            },
            new Invoice
            {
                Id = Guid.NewGuid(),
                InvoiceCode = "HD202612A101",
                ContractId = contractA1,
                RoomId = roomA1,
                BillingMonth = "2026-12",
                TotalAmount = 2900000m,
                Status = InvoiceStatus.Paid,
                DueDate = new DateOnly(2027, 1, 5)
            },
            // Hóa đơn đã xóa mềm -> không được tính
            deletedInvoiceEntity);

        db.Tickets.AddRange(
            new Ticket
            {
                Id = Guid.NewGuid(),
                TicketCode = "TK-202701-001",
                RoomId = roomA1,
                TenantId = tenantId,
                Title = "Chập điện",
                Description = "Mất điện",
                Severity = TicketSeverity.Urgent,
                Status = TicketStatus.New,
                CreatedAt = clock.NowOffset,
                UpdatedAt = clock.NowOffset
            },
            new Ticket
            {
                Id = Guid.NewGuid(),
                TicketCode = "TK-202701-002",
                RoomId = roomB1,
                TenantId = tenantId,
                Title = "Hỏng vòi",
                Description = "Rỉ nước",
                Severity = TicketSeverity.Medium,
                Status = TicketStatus.InProgress,
                CreatedAt = clock.NowOffset,
                UpdatedAt = clock.NowOffset
            },
            new Ticket
            {
                Id = Guid.NewGuid(),
                TicketCode = "TK-202701-003",
                RoomId = roomA1,
                TenantId = tenantId,
                Title = "Đã sửa xong",
                Description = "OK",
                Severity = TicketSeverity.High,
                Status = TicketStatus.Resolved,
                CreatedAt = clock.NowOffset,
                UpdatedAt = clock.NowOffset
            },
            new Ticket
            {
                Id = Guid.NewGuid(),
                TicketCode = "TK-202701-DEL",
                RoomId = roomDeleted,
                TenantId = tenantId,
                Title = "Phòng đã xóa",
                Description = "Skip",
                Severity = TicketSeverity.Urgent,
                Status = TicketStatus.New,
                CreatedAt = clock.NowOffset,
                UpdatedAt = clock.NowOffset
            });

        db.ViewingRequests.AddRange(
            new ViewingRequest
            {
                Id = Guid.NewGuid(),
                RoomId = roomA2,
                GuestName = "Khách 1",
                GuestPhoneNumber = "0901111111",
                PreferredTime = clock.NowOffset.AddDays(1),
                Status = ViewingRequestStatus.Pending,
                CreatedAt = clock.NowOffset,
                UpdatedAt = clock.NowOffset
            },
            new ViewingRequest
            {
                Id = Guid.NewGuid(),
                RoomId = roomA2,
                GuestName = "Khách 2",
                GuestPhoneNumber = "0902222222",
                PreferredTime = clock.NowOffset.AddDays(2),
                Status = ViewingRequestStatus.Confirmed,
                CreatedAt = clock.NowOffset,
                UpdatedAt = clock.NowOffset
            });

        await db.SaveChangesAsync();

        // Xóa mềm phòng và hóa đơn mẫu (Modified -> giữ nguyên IsDeleted = true)
        deletedRoomEntity.IsDeleted = true;
        deletedInvoiceEntity.IsDeleted = true;
        await db.SaveChangesAsync();

        return new SeedData(ownerId, managerId, tenantUserId, buildingAId, buildingBId, buildingEmptyId);
    }

    [Fact]
    public async Task GetSummary_ByOwner_ComputesAllFourKpisAndActionCountsAccurately()
    {
        var dbName = Guid.NewGuid().ToString("N");
        var clock = new FakeDateTimeProvider();
        var owner = new FakeCurrentUserService { UserId = Guid.NewGuid(), Role = UserRole.Owner };

        await using var db = CreateDb(dbName, clock, owner);
        await SeedStandardAsync(db, clock);

        var service = new DashboardService(db, owner, clock);
        var summary = await service.GetSummaryAsync(new DashboardSummaryQueryDto());

        Assert.Equal("2027-01", summary.BillingMonth);
        Assert.Equal(5, summary.Kpis.TotalRooms);
        Assert.Equal(2, summary.Kpis.OccupiedRooms);
        Assert.Equal(1, summary.Kpis.EmptyRooms);
        Assert.Equal(1, summary.Kpis.DepositedRooms);
        Assert.Equal(1, summary.Kpis.MaintenanceRooms);
        Assert.Equal(40.0m, summary.Kpis.OccupancyRatePercent);

        Assert.Equal(3000000m, summary.Kpis.MonthlyCollectedRevenue);
        Assert.Equal(6500000m, summary.Kpis.MonthlyExpectedRevenue);
        Assert.Equal(46.2m, summary.Kpis.CollectionRatePercent);

        Assert.Equal(1, summary.Kpis.OverdueInvoicesCount);
        Assert.Equal(2800000m, summary.Kpis.OverdueTotalAmount);

        Assert.Equal(2, summary.Kpis.OpenTicketsCount);
        Assert.Equal(1, summary.Kpis.UrgentTicketsCount);

        Assert.Equal(1, summary.ExpiringContractsIn30DaysCount);
        Assert.Equal(1, summary.PendingViewingRequestsCount);
    }

    [Fact]
    public async Task GetSummary_FilterByBuildingId_ScopesAllMetricsToSingleBuilding()
    {
        var dbName = Guid.NewGuid().ToString("N");
        var clock = new FakeDateTimeProvider();
        var owner = new FakeCurrentUserService { UserId = Guid.NewGuid(), Role = UserRole.Owner };

        await using var db = CreateDb(dbName, clock, owner);
        var seed = await SeedStandardAsync(db, clock);

        var service = new DashboardService(db, owner, clock);
        var summaryA = await service.GetSummaryAsync(new DashboardSummaryQueryDto { BuildingId = seed.BuildingAId });

        Assert.Equal(seed.BuildingAId, summaryA.BuildingId);
        Assert.Equal(3, summaryA.Kpis.TotalRooms);
        Assert.Equal(1, summaryA.Kpis.OccupiedRooms);
        Assert.Equal(33.3m, summaryA.Kpis.OccupancyRatePercent);
        Assert.Equal(3000000m, summaryA.Kpis.MonthlyCollectedRevenue);
        Assert.Equal(0, summaryA.Kpis.OverdueInvoicesCount);
        Assert.Equal(1, summaryA.Kpis.OpenTicketsCount);
        Assert.Equal(1, summaryA.Kpis.UrgentTicketsCount);
        Assert.Single(summaryA.Buildings);
    }

    [Fact]
    public async Task GetSummary_FilterByBillingMonth_CalculatesRevenueForSelectedMonth_WhileKeepingCurrentOverdueTotal()
    {
        var dbName = Guid.NewGuid().ToString("N");
        var clock = new FakeDateTimeProvider();
        var owner = new FakeCurrentUserService { UserId = Guid.NewGuid(), Role = UserRole.Owner };

        await using var db = CreateDb(dbName, clock, owner);
        await SeedStandardAsync(db, clock);

        var service = new DashboardService(db, owner, clock);
        var summaryDec = await service.GetSummaryAsync(new DashboardSummaryQueryDto { BillingMonth = "2026-12" });

        Assert.Equal("2026-12", summaryDec.BillingMonth);
        Assert.Equal(2900000m, summaryDec.Kpis.MonthlyCollectedRevenue);
        Assert.Equal(5700000m, summaryDec.Kpis.MonthlyExpectedRevenue);
        Assert.Equal(1, summaryDec.Kpis.OverdueInvoicesCount);
        Assert.Equal(2800000m, summaryDec.Kpis.OverdueTotalAmount);
    }

    [Fact]
    public async Task GetSummary_WithZeroRooms_ReturnsZeroOccupancyWithoutDivideByZero()
    {
        var dbName = Guid.NewGuid().ToString("N");
        var clock = new FakeDateTimeProvider();
        var owner = new FakeCurrentUserService { UserId = Guid.NewGuid(), Role = UserRole.Owner };

        await using var db = CreateDb(dbName, clock, owner);
        var seed = await SeedStandardAsync(db, clock);

        var service = new DashboardService(db, owner, clock);
        var emptySummary = await service.GetSummaryAsync(new DashboardSummaryQueryDto { BuildingId = seed.BuildingEmptyId });

        Assert.Equal(0, emptySummary.Kpis.TotalRooms);
        Assert.Equal(0m, emptySummary.Kpis.OccupancyRatePercent);
        Assert.Equal(0m, emptySummary.Kpis.CollectionRatePercent);
    }

    [Fact]
    public async Task GetSummary_IncludesPerBuildingBreakdownSortedByName()
    {
        var dbName = Guid.NewGuid().ToString("N");
        var clock = new FakeDateTimeProvider();
        var owner = new FakeCurrentUserService { UserId = Guid.NewGuid(), Role = UserRole.Owner };

        await using var db = CreateDb(dbName, clock, owner);
        await SeedStandardAsync(db, clock);

        var service = new DashboardService(db, owner, clock);
        var summary = await service.GetSummaryAsync(new DashboardSummaryQueryDto());

        Assert.Equal(3, summary.Buildings.Count);
        Assert.Equal("Dãy A - ĐHQG", summary.Buildings[0].BuildingName);
        Assert.Equal("Dãy B - ĐHQG", summary.Buildings[1].BuildingName);
        Assert.Equal("Dãy C - Trống", summary.Buildings[2].BuildingName);
        Assert.Equal(3000000m, summary.Buildings[0].MonthlyCollectedRevenue);
        Assert.Equal(1, summary.Buildings[1].OverdueInvoicesCount);
    }

    [Fact]
    public async Task GetSummary_CountsOnlyActiveContractsExpiringWithin30Days_AndPendingViewingRequests()
    {
        var dbName = Guid.NewGuid().ToString("N");
        var clock = new FakeDateTimeProvider();
        var owner = new FakeCurrentUserService { UserId = Guid.NewGuid(), Role = UserRole.Owner };

        await using var db = CreateDb(dbName, clock, owner);
        var seed = await SeedStandardAsync(db, clock);

        var service = new DashboardService(db, owner, clock);
        var summaryB = await service.GetSummaryAsync(new DashboardSummaryQueryDto { BuildingId = seed.BuildingBId });

        Assert.Equal(0, summaryB.ExpiringContractsIn30DaysCount);
        Assert.Equal(0, summaryB.PendingViewingRequestsCount);
    }

    [Fact]
    public async Task GetSummary_ExcludesDeletedRoomsInvoicesAndTickets()
    {
        var dbName = Guid.NewGuid().ToString("N");
        var clock = new FakeDateTimeProvider();
        var owner = new FakeCurrentUserService { UserId = Guid.NewGuid(), Role = UserRole.Owner };

        await using var db = CreateDb(dbName, clock, owner);
        await SeedStandardAsync(db, clock);

        var service = new DashboardService(db, owner, clock);
        var summary = await service.GetSummaryAsync(new DashboardSummaryQueryDto());

        Assert.Equal(5, summary.Kpis.TotalRooms); // Không tính roomDeleted
        Assert.Equal(2800000m, summary.Kpis.OverdueTotalAmount); // Không tính hóa đơn 9.999.999 đã xóa
        Assert.Equal(2, summary.Kpis.OpenTicketsCount); // Không tính ticket thuộc phòng đã xóa
    }

    [Fact]
    public async Task GetSummary_ByManager_ThrowsForbiddenAccessException()
    {
        var dbName = Guid.NewGuid().ToString("N");
        var clock = new FakeDateTimeProvider();
        var manager = new FakeCurrentUserService { UserId = Guid.NewGuid(), Role = UserRole.Manager };

        await using var db = CreateDb(dbName, clock, manager);
        var service = new DashboardService(db, manager, clock);

        await Assert.ThrowsAsync<ForbiddenAccessException>(() =>
            service.GetSummaryAsync(new DashboardSummaryQueryDto()));
    }

    [Fact]
    public async Task GetSummary_ByTenant_ThrowsForbiddenAccessException()
    {
        var dbName = Guid.NewGuid().ToString("N");
        var clock = new FakeDateTimeProvider();
        var tenant = new FakeCurrentUserService { UserId = Guid.NewGuid(), Role = UserRole.Tenant };

        await using var db = CreateDb(dbName, clock, tenant);
        var service = new DashboardService(db, tenant, clock);

        await Assert.ThrowsAsync<ForbiddenAccessException>(() =>
            service.GetSummaryAsync(new DashboardSummaryQueryDto()));
    }

    [Fact]
    public async Task GetSummary_Unauthenticated_ThrowsUnauthorizedAccessException()
    {
        var dbName = Guid.NewGuid().ToString("N");
        var clock = new FakeDateTimeProvider();
        var anonymous = new FakeCurrentUserService();

        await using var db = CreateDb(dbName, clock, anonymous);
        var service = new DashboardService(db, anonymous, clock);

        await Assert.ThrowsAsync<UnauthorizedAccessException>(() =>
            service.GetSummaryAsync(new DashboardSummaryQueryDto()));
    }

    [Fact]
    public async Task GetSummary_InvalidBillingMonthOrMissingBuilding_ThrowsExpectedExceptions()
    {
        var dbName = Guid.NewGuid().ToString("N");
        var clock = new FakeDateTimeProvider();
        var owner = new FakeCurrentUserService { UserId = Guid.NewGuid(), Role = UserRole.Owner };

        await using var db = CreateDb(dbName, clock, owner);
        await SeedStandardAsync(db, clock);

        var service = new DashboardService(db, owner, clock);

        var ex = await Assert.ThrowsAsync<BusinessRuleException>(() =>
            service.GetSummaryAsync(new DashboardSummaryQueryDto { BillingMonth = "2027-13" }));
        Assert.Equal("FR-39", ex.RuleCode);

        await Assert.ThrowsAsync<NotFoundException>(() =>
            service.GetSummaryAsync(new DashboardSummaryQueryDto { BuildingId = Guid.NewGuid() }));
    }

    [Fact]
    public async Task GetSummary_PerformanceWith64RoomsAcross3Buildings_CompletesUnder3Seconds_NFR01()
    {
        var dbName = Guid.NewGuid().ToString("N");
        var clock = new FakeDateTimeProvider();
        var ownerId = Guid.NewGuid();
        var owner = new FakeCurrentUserService { UserId = ownerId, Role = UserRole.Owner };

        await using var db = CreateDb(dbName, clock, owner);

        db.Users.Add(new User
        {
            Id = ownerId,
            Email = "owner64@mbhms.vn",
            PasswordHash = "h",
            FullName = "Chị Lan",
            PhoneNumber = "0909123456",
            Role = UserRole.Owner,
            IsActive = true
        });

        var tenantId = Guid.NewGuid();
        db.Tenants.Add(new Tenant
        {
            Id = tenantId,
            FullName = "Cư dân mẫu",
            IdentityNumber = "079204009999",
            PhoneNumber = "0988888888",
            Email = "sample@sv.vn"
        });

        var buildingRoomCounts = new[] { ("Dãy A", 24), ("Dãy B", 20), ("Dãy C", 20) }; // Tổng đúng 64 phòng
        var roomIndex = 0;

        foreach (var (name, count) in buildingRoomCounts)
        {
            var bId = Guid.NewGuid();
            db.Buildings.Add(new Building
            {
                Id = bId,
                Name = name,
                Address = "Thủ Đức",
                TotalRooms = count,
                ManagerId = ownerId
            });

            for (var i = 1; i <= count; i++)
            {
                roomIndex++;
                var rId = Guid.NewGuid();
                var isOccupied = roomIndex <= 58; // 58/64 đang thuê (90.6%)
                db.Rooms.Add(new Room
                {
                    Id = rId,
                    BuildingId = bId,
                    RoomNumber = $"{name[^1]}{i:00}",
                    RoomType = RoomType.Double,
                    AreaSquareMeters = 22,
                    BasePrice = 2500000m,
                    MaxOccupants = 2,
                    Status = isOccupied ? RoomStatus.Occupied : RoomStatus.Empty
                });

                if (isOccupied)
                {
                    var cId = Guid.NewGuid();
                    db.Contracts.Add(new Contract
                    {
                        Id = cId,
                        ContractCode = $"HD-{roomIndex:000}",
                        RoomId = rId,
                        RepresentativeTenantId = tenantId,
                        StartDate = new DateOnly(2026, 6, 1),
                        EndDate = roomIndex <= 4 ? clock.Today.AddDays(20) : clock.Today.AddDays(120),
                        MonthlyRent = 2500000m,
                        DepositAmount = 2500000m,
                        Status = ContractStatus.Active
                    });

                    var status = roomIndex <= 50
                        ? InvoiceStatus.Paid
                        : roomIndex <= 55
                            ? InvoiceStatus.Sent
                            : InvoiceStatus.Overdue;

                    db.Invoices.Add(new Invoice
                    {
                        Id = Guid.NewGuid(),
                        InvoiceCode = $"HD202701R{roomIndex:00}",
                        ContractId = cId,
                        RoomId = rId,
                        BillingMonth = "2027-01",
                        TotalAmount = 3000000m,
                        Status = status,
                        DueDate = new DateOnly(2027, 2, 5)
                    });

                    if (roomIndex <= 10)
                    {
                        db.Tickets.Add(new Ticket
                        {
                            Id = Guid.NewGuid(),
                            TicketCode = $"TK-202701-{roomIndex:000}",
                            RoomId = rId,
                            TenantId = tenantId,
                            Title = $"Sự cố {roomIndex}",
                            Description = "Chi tiết",
                            Severity = roomIndex <= 2 ? TicketSeverity.Urgent : TicketSeverity.Medium,
                            Status = TicketStatus.New,
                            CreatedAt = clock.NowOffset,
                            UpdatedAt = clock.NowOffset
                        });
                    }
                }
            }
        }

        await db.SaveChangesAsync();

        var service = new DashboardService(db, owner, clock);
        var sw = Stopwatch.StartNew();
        var summary = await service.GetSummaryAsync(new DashboardSummaryQueryDto { BillingMonth = "2027-01" });
        sw.Stop();

        Assert.Equal(64, summary.Kpis.TotalRooms);
        Assert.Equal(58, summary.Kpis.OccupiedRooms);
        Assert.Equal(6, summary.Kpis.EmptyRooms);
        Assert.Equal(90.6m, summary.Kpis.OccupancyRatePercent);
        Assert.Equal(150000000m, summary.Kpis.MonthlyCollectedRevenue); // 50 * 3.000.000
        Assert.Equal(3, summary.Kpis.OverdueInvoicesCount); // 56, 57, 58
        Assert.Equal(9000000m, summary.Kpis.OverdueTotalAmount);
        Assert.Equal(10, summary.Kpis.OpenTicketsCount);
        Assert.Equal(2, summary.Kpis.UrgentTicketsCount);
        Assert.Equal(4, summary.ExpiringContractsIn30DaysCount);
        Assert.Equal(3, summary.Buildings.Count);
        Assert.True(sw.ElapsedMilliseconds < 3000, $"Expected < 3000ms (NFR-01) but took {sw.ElapsedMilliseconds}ms");
        Assert.True(summary.QueryExecutionMs < 3000);
    }
}
