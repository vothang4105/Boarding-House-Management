using MBHMS.Application.Common.Interfaces;
using MBHMS.Application.Features.ElectricityReadings.DTOs;
using MBHMS.Application.Features.ElectricityReadings.Validators;
using MBHMS.Application.Features.Invoices.DTOs;
using MBHMS.Application.Features.Invoices.Validators;
using MBHMS.Domain.Common;
using MBHMS.Domain.Constants;
using MBHMS.Domain.Entities;
using MBHMS.Domain.Enums;
using MBHMS.Domain.Exceptions;
using MBHMS.Infrastructure.Persistence;
using MBHMS.Infrastructure.Persistence.Interceptors;
using MBHMS.Infrastructure.Services;
using MBHMS.WebApi.BackgroundServices;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging.Abstractions;
using Xunit;

namespace MBHMS.UnitTests.Invoices;

public class InvoiceGenerationTests
{
    private sealed class FakeClock : IDateTimeProvider
    {
        public DateTimeOffset Current { get; set; } = new(2026, 11, 28, 0, 5, 0, TimeSpan.FromHours(7));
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

    private sealed class NoOpEmailService : IEmailService
    {
        public Task SendEmailAsync(string to, string subject, string body, bool isHtml = true, CancellationToken cancellationToken = default)
            => Task.CompletedTask;
        public Task SendEmailWithAttachmentAsync(string to, string subject, string body, byte[] attachmentBytes, string attachmentFileName, CancellationToken cancellationToken = default)
            => Task.CompletedTask;
    }

    private static (UtilityPriceService PriceService, InvoiceService InvoiceService) CreateServices(
        AppDbContext db,
        ICurrentUserService currentUser,
        IDateTimeProvider clock)
    {
        var config = new ConfigurationBuilder().Build();
        var priceService = new UtilityPriceService(db, currentUser, new UpdateUtilityPricesRequestValidator());
        var invoiceService = new InvoiceService(
            db,
            currentUser,
            clock,
            priceService,
            new NoOpEmailService(),
            config,
            NullLogger<InvoiceService>.Instance,
            new GenerateMonthlyInvoicesRequestValidator(),
            new UpsertInvoiceExtraFeeRequestValidator(),
            new SendInvoicesBatchRequestValidator(),
            new MarkCashPaidRequestValidator());

        return (priceService, invoiceService);
    }

    private sealed record SeedResult(
        Guid OwnerId,
        Guid ManagerAId,
        Guid TenantA1UserId,
        Guid TenantB1UserId,
        Guid BuildingAId,
        Guid BuildingBId,
        Guid RoomA101Id,
        Guid RoomB201Id,
        Guid ContractA101Id,
        Guid ContractB201Id);

    private static async Task<SeedResult> SeedTwoBuildingsAsync(AppDbContext db, string billingMonth = "2026-11")
    {
        var ownerId = Guid.NewGuid();
        var managerAId = Guid.NewGuid();
        var tenantA1UserId = Guid.NewGuid();
        var tenantB1UserId = Guid.NewGuid();

        db.Users.AddRange(
            new User { Id = ownerId, Email = "owner@mbhms.vn", FullName = "Chủ Nhà", PhoneNumber = "0901000001", PasswordHash = "h", Role = UserRole.Owner, IsActive = true },
            new User { Id = managerAId, Email = "mgr-a@mbhms.vn", FullName = "Quản Lý A", PhoneNumber = "0901000002", PasswordHash = "h", Role = UserRole.Manager, IsActive = true },
            new User { Id = tenantA1UserId, Email = "t-a1@mbhms.vn", FullName = "Nguyễn Văn A", PhoneNumber = "0901000003", PasswordHash = "h", Role = UserRole.Tenant, IsActive = true },
            new User { Id = tenantB1UserId, Email = "t-b1@mbhms.vn", FullName = "Trần Thị B", PhoneNumber = "0901000004", PasswordHash = "h", Role = UserRole.Tenant, IsActive = true });

        var buildingAId = Guid.NewGuid();
        var buildingBId = Guid.NewGuid();
        db.Buildings.AddRange(
            new Building { Id = buildingAId, Name = "Dãy A", Address = "Hà Nội", TotalRooms = 10, ManagerId = managerAId },
            new Building { Id = buildingBId, Name = "Dãy B", Address = "Hà Nội", TotalRooms = 10, ManagerId = ownerId });

        var roomA101Id = Guid.NewGuid();
        var roomB201Id = Guid.NewGuid();
        db.Rooms.AddRange(
            new Room { Id = roomA101Id, BuildingId = buildingAId, RoomNumber = "A101", RoomType = RoomType.Double, MaxOccupants = 2, BasePrice = 3_000_000m, Status = RoomStatus.Occupied },
            new Room { Id = roomB201Id, BuildingId = buildingBId, RoomNumber = "B201", RoomType = RoomType.Single, MaxOccupants = 1, BasePrice = 2_500_000m, Status = RoomStatus.Occupied });

        var tenantA1Id = Guid.NewGuid();
        var tenantB1Id = Guid.NewGuid();
        db.Tenants.AddRange(
            new Tenant { Id = tenantA1Id, UserId = tenantA1UserId, FullName = "Nguyễn Văn A", PhoneNumber = "0901000003", IdentityNumber = "001200000001" },
            new Tenant { Id = tenantB1Id, UserId = tenantB1UserId, FullName = "Trần Thị B", PhoneNumber = "0901000004", IdentityNumber = "001200000002" });

        var contractA101Id = Guid.NewGuid();
        var contractB201Id = Guid.NewGuid();
        db.Contracts.AddRange(
            new Contract
            {
                Id = contractA101Id,
                ContractCode = "HD-A101-202609",
                RoomId = roomA101Id,
                RepresentativeTenantId = tenantA1Id,
                StartDate = new DateOnly(2026, 9, 1),
                EndDate = new DateOnly(2027, 8, 31),
                MonthlyRent = 3_000_000m,
                DepositAmount = 3_000_000m,
                VehicleCount = 2,
                Status = ContractStatus.Active
            },
            new Contract
            {
                Id = contractB201Id,
                ContractCode = "HD-B201-202609",
                RoomId = roomB201Id,
                RepresentativeTenantId = tenantB1Id,
                StartDate = new DateOnly(2026, 9, 1),
                EndDate = new DateOnly(2027, 8, 31),
                MonthlyRent = 2_500_000m,
                DepositAmount = 2_500_000m,
                VehicleCount = 1,
                Status = ContractStatus.Active
            });

        // Phòng A101 có 1 thành viên ở ghép -> tổng 2 người
        db.ContractMembers.Add(new ContractMember
        {
            Id = Guid.NewGuid(),
            ContractId = contractA101Id,
            FullName = "Phạm Quốc Huy",
            IdentityNumber = "001200000099",
            PhoneNumber = "0977112233",
            JoinedAt = new DateOnly(2026, 9, 1)
        });

        db.ElectricityReadings.AddRange(
            new ElectricityReading
            {
                Id = Guid.NewGuid(),
                RoomId = roomA101Id,
                BillingMonth = billingMonth,
                OldIndex = 1420,
                NewIndex = 1520,
                UsageKwh = 100,
                ClientSyncId = Guid.NewGuid(),
                RecordedByUserId = ownerId,
                RecordedAt = new DateTimeOffset(2026, 11, 27, 15, 0, 0, TimeSpan.FromHours(7))
            },
            new ElectricityReading
            {
                Id = Guid.NewGuid(),
                RoomId = roomB201Id,
                BillingMonth = billingMonth,
                OldIndex = 500,
                NewIndex = 560,
                UsageKwh = 60,
                ClientSyncId = Guid.NewGuid(),
                RecordedByUserId = ownerId,
                RecordedAt = new DateTimeOffset(2026, 11, 27, 15, 30, 0, TimeSpan.FromHours(7))
            });

        await db.SaveChangesAsync();

        return new SeedResult(
            ownerId,
            managerAId,
            tenantA1UserId,
            tenantB1UserId,
            buildingAId,
            buildingBId,
            roomA101Id,
            roomB201Id,
            contractA101Id,
            contractB201Id);
    }

    [Fact]
    public async Task GenerateMonthlyInvoices_ComputesExact17SnapshotColumns_CodeAndDueDate()
    {
        var dbName = Guid.NewGuid().ToString();
        var clock = new FakeClock();
        var ownerUser = new FakeCurrentUserService { UserId = Guid.NewGuid(), Role = UserRole.Owner };
        await using var db = CreateDb(dbName, clock, ownerUser);
        var seed = await SeedTwoBuildingsAsync(db, "2026-11");

        var (_, invoiceService) = CreateServices(db, ownerUser, clock);
        var result = await invoiceService.GenerateMonthlyInvoicesAsync(new GenerateMonthlyInvoicesRequestDto
        {
            BillingMonth = "2026-11"
        });

        Assert.Equal("2026-11", result.BillingMonth);
        Assert.Equal(2, result.GeneratedCount);
        Assert.Equal(0, result.SkippedExistingCount);
        Assert.Empty(result.MissingElectricityReadingRooms);

        var invA101 = await db.Invoices.IgnoreQueryFilters().SingleAsync(i => i.RoomId == seed.RoomA101Id);
        Assert.Equal("HD202611A101", invA101.InvoiceCode);
        Assert.Equal(InvoiceStatus.Draft, invA101.Status);
        Assert.Equal(new DateOnly(2026, 12, 5), invA101.DueDate);

        // Kiểm tra đủ 17 cột Snapshot (BR-01..BR-05)
        Assert.Equal(3_000_000m, invA101.RoomPriceSnapshot);
        Assert.Equal(100, invA101.ElectricityUsageKwh);
        Assert.Equal(3_500m, invA101.ElectricityPriceSnapshot);
        Assert.Equal(350_000m, invA101.ElectricityAmount);
        Assert.Equal(2, invA101.WaterOccupantsCount);
        Assert.Equal(100_000m, invA101.WaterPriceSnapshot);
        Assert.Equal(200_000m, invA101.WaterAmount);
        Assert.Equal(2, invA101.InternetOccupantsCount);
        Assert.Equal(50_000m, invA101.InternetPriceSnapshot);
        Assert.Equal(100_000m, invA101.InternetAmount);
        Assert.Equal(20_000m, invA101.WastePriceSnapshot);
        Assert.Equal(20_000m, invA101.WasteAmount);
        Assert.Equal(2, invA101.VehicleCountSnapshot);
        Assert.Equal(100_000m, invA101.ParkingPriceSnapshot);
        Assert.Equal(200_000m, invA101.ParkingAmount);
        Assert.Equal(0m, invA101.ExtraFeesAmount);
        Assert.Equal(3_870_000m, invA101.TotalAmount);
    }

    [Fact]
    public async Task GenerateMonthlyInvoices_DecemberBillingMonth_RollsOverDueDateToNextYearJan05()
    {
        var dbName = Guid.NewGuid().ToString();
        var clock = new FakeClock { Current = new DateTimeOffset(2026, 12, 28, 0, 5, 0, TimeSpan.FromHours(7)) };
        var ownerUser = new FakeCurrentUserService { UserId = Guid.NewGuid(), Role = UserRole.Owner };
        await using var db = CreateDb(dbName, clock, ownerUser);
        var seed = await SeedTwoBuildingsAsync(db, "2026-12");

        var (_, invoiceService) = CreateServices(db, ownerUser, clock);
        var result = await invoiceService.GenerateMonthlyInvoicesAsync(new GenerateMonthlyInvoicesRequestDto
        {
            BillingMonth = "2026-12"
        });

        Assert.Equal(2, result.GeneratedCount);
        var inv = await db.Invoices.IgnoreQueryFilters().SingleAsync(i => i.RoomId == seed.RoomA101Id);
        Assert.Equal("HD202612A101", inv.InvoiceCode);
        Assert.Equal(new DateOnly(2027, 1, 5), inv.DueDate);
    }

    [Fact]
    public async Task GenerateMonthlyInvoices_UsesOwnerCustomPrices_AndKeepsExistingSnapshotImmutableAfterPriceChange()
    {
        var dbName = Guid.NewGuid().ToString();
        var clock = new FakeClock();
        var ownerUser = new FakeCurrentUserService { UserId = Guid.NewGuid(), Role = UserRole.Owner };
        await using var db = CreateDb(dbName, clock, ownerUser);
        var seed = await SeedTwoBuildingsAsync(db, "2026-11");

        var (priceService, invoiceService) = CreateServices(db, ownerUser, clock);

        // Chủ nhà tùy chỉnh đơn giá mới trước khi sinh hóa đơn
        await priceService.UpdatePricesAsync(new UpdateUtilityPricesRequestDto
        {
            ElectricityUnitPrice = 4_000m,
            WaterUnitPricePerPerson = 120_000m,
            InternetUnitPricePerPerson = 60_000m,
            WasteUnitPricePerRoom = 30_000m,
            ParkingUnitPricePerVehicle = 120_000m
        });

        await invoiceService.GenerateMonthlyInvoicesAsync(new GenerateMonthlyInvoicesRequestDto
        {
            BillingMonth = "2026-11",
            BuildingId = seed.BuildingAId
        });

        // Sau khi sinh hóa đơn, Chủ nhà đổi đơn giá lần nữa
        await priceService.UpdatePricesAsync(new UpdateUtilityPricesRequestDto
        {
            ElectricityUnitPrice = 5_000m,
            WaterUnitPricePerPerson = 150_000m,
            InternetUnitPricePerPerson = 80_000m,
            WasteUnitPricePerRoom = 50_000m,
            ParkingUnitPricePerVehicle = 150_000m
        });

        var invA101 = await db.Invoices.IgnoreQueryFilters().SingleAsync(i => i.RoomId == seed.RoomA101Id);
        Assert.Equal(4_000m, invA101.ElectricityPriceSnapshot);
        Assert.Equal(400_000m, invA101.ElectricityAmount);
        Assert.Equal(120_000m, invA101.WaterPriceSnapshot);
        Assert.Equal(240_000m, invA101.WaterAmount);
        Assert.Equal(60_000m, invA101.InternetPriceSnapshot);
        Assert.Equal(120_000m, invA101.InternetAmount);
        Assert.Equal(30_000m, invA101.WasteAmount);
        Assert.Equal(240_000m, invA101.ParkingAmount);
        // 3.000.000 + 400.000 + 240.000 + 120.000 + 30.000 + 240.000 = 4.030.000
        Assert.Equal(4_030_000m, invA101.TotalAmount);
    }

    [Fact]
    public async Task GenerateMonthlyInvoices_RunTwiceForSameMonth_IsIdempotentAndSkipsExisting()
    {
        var dbName = Guid.NewGuid().ToString();
        var clock = new FakeClock();
        var ownerUser = new FakeCurrentUserService { UserId = Guid.NewGuid(), Role = UserRole.Owner };
        await using var db = CreateDb(dbName, clock, ownerUser);
        await SeedTwoBuildingsAsync(db, "2026-11");

        var (_, invoiceService) = CreateServices(db, ownerUser, clock);

        var first = await invoiceService.GenerateMonthlyInvoicesAsync(new GenerateMonthlyInvoicesRequestDto
        {
            BillingMonth = "2026-11"
        });
        var second = await invoiceService.GenerateMonthlyInvoicesAsync(new GenerateMonthlyInvoicesRequestDto
        {
            BillingMonth = "2026-11"
        });

        Assert.Equal(2, first.GeneratedCount);
        Assert.Equal(0, second.GeneratedCount);
        Assert.Equal(2, second.SkippedExistingCount);
        Assert.Equal(2, await db.Invoices.IgnoreQueryFilters().CountAsync());
    }

    [Fact]
    public async Task GenerateMonthlyInvoices_ManualStrictMode_Throws400ListingMissingElectricityRooms()
    {
        var dbName = Guid.NewGuid().ToString();
        var clock = new FakeClock();
        var ownerUser = new FakeCurrentUserService { UserId = Guid.NewGuid(), Role = UserRole.Owner };
        await using var db = CreateDb(dbName, clock, ownerUser);
        var seed = await SeedTwoBuildingsAsync(db, "2026-11");

        // Xóa chỉ số điện phòng B201
        var readingB201 = await db.ElectricityReadings.SingleAsync(r => r.RoomId == seed.RoomB201Id);
        db.ElectricityReadings.Remove(readingB201);
        await db.SaveChangesAsync();

        var (_, invoiceService) = CreateServices(db, ownerUser, clock);

        var ex = await Assert.ThrowsAsync<BusinessRuleException>(() =>
            invoiceService.GenerateMonthlyInvoicesAsync(new GenerateMonthlyInvoicesRequestDto
            {
                BillingMonth = "2026-11",
                AllowPartial = false
            }));

        Assert.Equal("FR-21", ex.RuleCode);
        Assert.Contains("B201", ex.Message);
        Assert.Equal(0, await db.Invoices.IgnoreQueryFilters().CountAsync());
    }

    [Fact]
    public async Task GenerateMonthlyInvoices_SystemCronjobMode_SkipsMissingRoomsAndReportsThem()
    {
        var dbName = Guid.NewGuid().ToString();
        var clock = new FakeClock();
        var systemUser = new FakeCurrentUserService { UserId = null, Role = null };
        await using var db = CreateDb(dbName, clock, systemUser);
        var seed = await SeedTwoBuildingsAsync(db, "2026-11");

        var readingB201 = await db.ElectricityReadings.IgnoreQueryFilters().SingleAsync(r => r.RoomId == seed.RoomB201Id);
        db.ElectricityReadings.Remove(readingB201);
        await db.SaveChangesAsync();

        var (_, invoiceService) = CreateServices(db, systemUser, clock);

        var result = await invoiceService.GenerateMonthlyInvoicesAsync(
            new GenerateMonthlyInvoicesRequestDto { BillingMonth = "2026-11", AllowPartial = true },
            isSystemCronjob: true);

        Assert.Equal(1, result.GeneratedCount);
        Assert.Single(result.MissingElectricityReadingRooms);
        Assert.Equal("B201", result.MissingElectricityReadingRooms[0].RoomNumber);
    }

    [Fact]
    public async Task GenerateMonthlyInvoices_Benchmark64RoomsAcross3Buildings_CompletesUnder30SecondsWithAuditLogs()
    {
        var dbName = Guid.NewGuid().ToString();
        var clock = new FakeClock();
        var ownerId = Guid.NewGuid();
        var ownerUser = new FakeCurrentUserService { UserId = ownerId, Role = UserRole.Owner };
        await using var db = CreateDb(dbName, clock, ownerUser);

        db.Users.Add(new User
        {
            Id = ownerId,
            Email = "owner64@mbhms.vn",
            FullName = "Chủ Nhà 64 Phòng",
            PhoneNumber = "0909000001",
            PasswordHash = "h",
            Role = UserRole.Owner,
            IsActive = true
        });

        var buildings = new[]
        {
            new Building { Id = Guid.NewGuid(), Name = "Dãy A", Address = "HN", TotalRooms = 22, ManagerId = ownerId },
            new Building { Id = Guid.NewGuid(), Name = "Dãy B", Address = "HN", TotalRooms = 21, ManagerId = ownerId },
            new Building { Id = Guid.NewGuid(), Name = "Dãy C", Address = "HN", TotalRooms = 21, ManagerId = ownerId }
        };
        db.Buildings.AddRange(buildings);

        var prefixes = new[] { "A", "B", "C" };
        var counts = new[] { 22, 21, 21 };
        var globalIdx = 0;

        for (var b = 0; b < 3; b++)
        {
            for (var r = 1; r <= counts[b]; r++)
            {
                globalIdx++;
                var roomId = Guid.NewGuid();
                var tenantId = Guid.NewGuid();
                var contractId = Guid.NewGuid();
                var roomNum = $"{prefixes[b]}{100 + r}";

                db.Rooms.Add(new Room
                {
                    Id = roomId,
                    BuildingId = buildings[b].Id,
                    RoomNumber = roomNum,
                    RoomType = RoomType.Double,
                    MaxOccupants = 2,
                    BasePrice = 2_800_000m,
                    Status = RoomStatus.Occupied
                });

                db.Tenants.Add(new Tenant
                {
                    Id = tenantId,
                    FullName = $"Khách Thuê {globalIdx}",
                    PhoneNumber = $"0910000{globalIdx:000}",
                    IdentityNumber = $"0012026{globalIdx:00000}"
                });

                db.Contracts.Add(new Contract
                {
                    Id = contractId,
                    ContractCode = $"HD-{roomNum}-202609",
                    RoomId = roomId,
                    RepresentativeTenantId = tenantId,
                    StartDate = new DateOnly(2026, 9, 1),
                    EndDate = new DateOnly(2027, 8, 31),
                    MonthlyRent = 2_800_000m,
                    DepositAmount = 2_800_000m,
                    VehicleCount = 1,
                    Status = ContractStatus.Active
                });

                db.ElectricityReadings.Add(new ElectricityReading
                {
                    Id = Guid.NewGuid(),
                    RoomId = roomId,
                    BillingMonth = "2026-11",
                    OldIndex = 1000,
                    NewIndex = 1080 + (globalIdx % 30),
                    UsageKwh = 80 + (globalIdx % 30),
                    ClientSyncId = Guid.NewGuid(),
                    RecordedByUserId = ownerId,
                    RecordedAt = clock.NowOffset
                });
            }
        }

        await db.SaveChangesAsync();

        var (_, invoiceService) = CreateServices(db, ownerUser, clock);
        var result = await invoiceService.GenerateMonthlyInvoicesAsync(new GenerateMonthlyInvoicesRequestDto
        {
            BillingMonth = "2026-11"
        });

        Assert.Equal(64, result.GeneratedCount);
        Assert.Equal(0, result.SkippedExistingCount);
        Assert.Empty(result.MissingElectricityReadingRooms);
        Assert.True(result.ExecutionTimeMs < 30_000, $"Benchmark NFR-02 vượt 30s: {result.ExecutionTimeMs}ms");

        var invoiceAudits = await db.AuditLogs
            .IgnoreQueryFilters()
            .Where(a => a.EntityName == nameof(Invoice) && a.Action == AuditAction.Insert)
            .ToListAsync();
        Assert.Equal(64, invoiceAudits.Count);
        Assert.All(invoiceAudits, a => Assert.Equal(ownerId, a.PerformedByUserId));
    }

    [Fact]
    public async Task GenerateMonthlyInvoices_WhenCancelledInvoiceExists_GeneratesUniqueAlphanumericCode()
    {
        var dbName = Guid.NewGuid().ToString();
        var clock = new FakeClock();
        var ownerUser = new FakeCurrentUserService { UserId = Guid.NewGuid(), Role = UserRole.Owner };
        await using var db = CreateDb(dbName, clock, ownerUser);
        var seed = await SeedTwoBuildingsAsync(db, "2026-11");

        db.Invoices.Add(new Invoice
        {
            Id = Guid.NewGuid(),
            InvoiceCode = "HD202611A101",
            ContractId = seed.ContractA101Id,
            RoomId = seed.RoomA101Id,
            BillingMonth = "2026-11",
            Status = InvoiceStatus.Cancelled,
            DueDate = new DateOnly(2026, 12, 5),
            TotalAmount = 3_000_000m
        });
        await db.SaveChangesAsync();

        var (_, invoiceService) = CreateServices(db, ownerUser, clock);
        var result = await invoiceService.GenerateMonthlyInvoicesAsync(new GenerateMonthlyInvoicesRequestDto
        {
            BillingMonth = "2026-11",
            BuildingId = seed.BuildingAId
        });

        Assert.Equal(1, result.GeneratedCount);
        var newDraft = await db.Invoices.IgnoreQueryFilters()
            .SingleAsync(i => i.RoomId == seed.RoomA101Id && i.Status == InvoiceStatus.Draft);
        Assert.Equal("HD202611A101R2", newDraft.InvoiceCode);
    }

    [Fact]
    public async Task GenerateMonthlyInvoices_BlocksManagerAndTenant_With403Forbidden()
    {
        var dbName = Guid.NewGuid().ToString();
        var clock = new FakeClock();
        var ownerUser = new FakeCurrentUserService { UserId = Guid.NewGuid(), Role = UserRole.Owner };
        await using var seedDb = CreateDb(dbName, clock, ownerUser);
        var seed = await SeedTwoBuildingsAsync(seedDb, "2026-11");

        var managerUser = new FakeCurrentUserService
        {
            UserId = seed.ManagerAId,
            Role = UserRole.Manager,
            AssignedBuildingIds = new[] { seed.BuildingAId }
        };
        await using (var mgrDb = CreateDb(dbName, clock, managerUser))
        {
            var (_, mgrService) = CreateServices(mgrDb, managerUser, clock);
            await Assert.ThrowsAsync<ForbiddenAccessException>(() =>
                mgrService.GenerateMonthlyInvoicesAsync(new GenerateMonthlyInvoicesRequestDto { BillingMonth = "2026-11" }));
        }

        var tenantUser = new FakeCurrentUserService { UserId = seed.TenantA1UserId, Role = UserRole.Tenant };
        await using (var tenantDb = CreateDb(dbName, clock, tenantUser))
        {
            var (_, tenantService) = CreateServices(tenantDb, tenantUser, clock);
            await Assert.ThrowsAsync<ForbiddenAccessException>(() =>
                tenantService.GenerateMonthlyInvoicesAsync(new GenerateMonthlyInvoicesRequestDto { BillingMonth = "2026-11" }));
        }
    }

    [Fact]
    public async Task GetInvoicesAndDetail_ManagerScopeBR14_OnlySeesOwnBuildingAndBlocksOtherBuilding()
    {
        var dbName = Guid.NewGuid().ToString();
        var clock = new FakeClock();
        var ownerUser = new FakeCurrentUserService { UserId = Guid.NewGuid(), Role = UserRole.Owner };

        Guid invB201Id;
        SeedResult seed;
        await using (var ownerDb = CreateDb(dbName, clock, ownerUser))
        {
            seed = await SeedTwoBuildingsAsync(ownerDb, "2026-11");
            var (_, ownerService) = CreateServices(ownerDb, ownerUser, clock);
            await ownerService.GenerateMonthlyInvoicesAsync(new GenerateMonthlyInvoicesRequestDto { BillingMonth = "2026-11" });
            invB201Id = (await ownerDb.Invoices.IgnoreQueryFilters().SingleAsync(i => i.RoomId == seed.RoomB201Id)).Id;
        }

        var managerUser = new FakeCurrentUserService
        {
            UserId = seed.ManagerAId,
            Role = UserRole.Manager,
            AssignedBuildingIds = new[] { seed.BuildingAId }
        };
        await using var mgrDb = CreateDb(dbName, clock, managerUser);
        var (_, mgrService) = CreateServices(mgrDb, managerUser, clock);

        var list = await mgrService.GetInvoicesAsync(new InvoiceListFilterDto { BillingMonth = "2026-11" });
        Assert.Single(list.Invoices.Items);
        Assert.Equal("A101", list.Invoices.Items.First().RoomNumber);
        Assert.Equal(1, list.Summary.TotalInvoices);

        await Assert.ThrowsAsync<ForbiddenAccessException>(() => mgrService.GetInvoiceByIdAsync(invB201Id));
    }

    [Fact]
    public async Task GetInvoicesAndDetail_TenantScope_HidesDraftInvoicesAndAllowsReadingSentOwnOnly()
    {
        var dbName = Guid.NewGuid().ToString();
        var clock = new FakeClock();
        var ownerUser = new FakeCurrentUserService { UserId = Guid.NewGuid(), Role = UserRole.Owner };

        Guid invA101Id;
        Guid invB201Id;
        SeedResult seed;
        await using (var ownerDb = CreateDb(dbName, clock, ownerUser))
        {
            seed = await SeedTwoBuildingsAsync(ownerDb, "2026-11");
            var (_, ownerService) = CreateServices(ownerDb, ownerUser, clock);
            await ownerService.GenerateMonthlyInvoicesAsync(new GenerateMonthlyInvoicesRequestDto { BillingMonth = "2026-11" });

            var invA = await ownerDb.Invoices.IgnoreQueryFilters().SingleAsync(i => i.RoomId == seed.RoomA101Id);
            var invB = await ownerDb.Invoices.IgnoreQueryFilters().SingleAsync(i => i.RoomId == seed.RoomB201Id);
            invA101Id = invA.Id;
            invB201Id = invB.Id;

            // B201 chuyển sang SENT, A101 vẫn giữ DRAFT
            invB.Status = InvoiceStatus.Sent;
            await ownerDb.SaveChangesAsync();
        }

        // Tenant A1 không thấy hóa đơn DRAFT của chính mình và bị chặn xem B201
        var tenantA1 = new FakeCurrentUserService { UserId = seed.TenantA1UserId, Role = UserRole.Tenant };
        await using (var tDb = CreateDb(dbName, clock, tenantA1))
        {
            var (_, tService) = CreateServices(tDb, tenantA1, clock);
            var list = await tService.GetInvoicesAsync(new InvoiceListFilterDto { BillingMonth = "2026-11" });
            Assert.Empty(list.Invoices.Items);

            await Assert.ThrowsAsync<NotFoundException>(() => tService.GetInvoiceByIdAsync(invA101Id));
            await Assert.ThrowsAsync<ForbiddenAccessException>(() => tService.GetInvoiceByIdAsync(invB201Id));
        }

        // Tenant B1 đọc được hóa đơn SENT của chính mình
        var tenantB1 = new FakeCurrentUserService { UserId = seed.TenantB1UserId, Role = UserRole.Tenant };
        await using (var tBDb = CreateDb(dbName, clock, tenantB1))
        {
            var (_, tBService) = CreateServices(tBDb, tenantB1, clock);
            var list = await tBService.GetInvoicesAsync(new InvoiceListFilterDto { BillingMonth = "2026-11" });
            Assert.Single(list.Invoices.Items);

            var detail = await tBService.GetInvoiceByIdAsync(invB201Id);
            Assert.Equal("SENT", detail.Status);
            Assert.Equal("B201", detail.Room.RoomNumber);
        }
    }

    [Fact]
    public async Task GetInvoiceById_IncludesElectricityOldNewIndexes_ExtraFees_AndOverdueDays()
    {
        var dbName = Guid.NewGuid().ToString();
        var clock = new FakeClock { Current = new DateTimeOffset(2026, 12, 10, 9, 0, 0, TimeSpan.FromHours(7)) };
        var ownerUser = new FakeCurrentUserService { UserId = Guid.NewGuid(), Role = UserRole.Owner };
        await using var db = CreateDb(dbName, clock, ownerUser);
        var seed = await SeedTwoBuildingsAsync(db, "2026-11");

        var (_, invoiceService) = CreateServices(db, ownerUser, clock);
        await invoiceService.GenerateMonthlyInvoicesAsync(new GenerateMonthlyInvoicesRequestDto
        {
            BillingMonth = "2026-11",
            BuildingId = seed.BuildingAId
        });

        var inv = await db.Invoices.IgnoreQueryFilters().SingleAsync(i => i.RoomId == seed.RoomA101Id);
        inv.Status = InvoiceStatus.Overdue;
        inv.ExtraFeesAmount = 50_000m;
        inv.TotalAmount += 50_000m;
        db.InvoiceExtraFees.Add(new InvoiceExtraFee
        {
            Id = Guid.NewGuid(),
            InvoiceId = inv.Id,
            FeeName = "Làm thêm thẻ từ",
            Amount = 50_000m,
            Description = "Cấp mới ngày 15/11"
        });
        await db.SaveChangesAsync();

        var detail = await invoiceService.GetInvoiceByIdAsync(inv.Id);
        Assert.Equal(1420, detail.LineItems.ElectricityOldIndex);
        Assert.Equal(1520, detail.LineItems.ElectricityNewIndex);
        Assert.Equal(100, detail.LineItems.ElectricityUsageKwh);
        Assert.Single(detail.ExtraFees);
        Assert.Equal("Làm thêm thẻ từ", detail.ExtraFees[0].FeeName);
        Assert.Equal(5, detail.OverdueDays); // 10/12 - 05/12 = 5 ngày
    }

    [Fact]
    public void MonthlyInvoiceGenerationBackgroundService_CalculateDelayUntilNextRun_SchedulesDay28At0000UtcPlus7()
    {
        var offset = TimeSpan.FromHours(7);

        // Trước 00:00 ngày 28 -> chạy ngay trong tháng hiện tại (còn 3 giờ)
        var beforeDay28 = new DateTimeOffset(2026, 11, 27, 21, 0, 0, offset);
        var delayBefore = MonthlyInvoiceGenerationBackgroundService.CalculateDelayUntilNextRun(beforeDay28, 28, 0);
        Assert.Equal(TimeSpan.FromHours(3), delayBefore);

        // Sau 00:00 ngày 28 tháng 12 -> chuyển sang 00:00 ngày 28 tháng 1 năm sau (31 ngày - 15 phút)
        var afterDec28 = new DateTimeOffset(2026, 12, 28, 0, 15, 0, offset);
        var delayNextYear = MonthlyInvoiceGenerationBackgroundService.CalculateDelayUntilNextRun(afterDec28, 28, 0);
        var expectedNextRun = new DateTimeOffset(2027, 1, 28, 0, 0, 0, offset);
        Assert.Equal(expectedNextRun - afterDec28, delayNextYear);
    }

    [Fact]
    public async Task GenerateMonthlyInvoices_WritesAuditLogs_WithNullUserForSystemCronjob()
    {
        var dbName = Guid.NewGuid().ToString();
        var clock = new FakeClock();
        var systemUser = new FakeCurrentUserService { UserId = null, Role = null };
        await using var db = CreateDb(dbName, clock, systemUser);
        await SeedTwoBuildingsAsync(db, "2026-11");

        var (_, invoiceService) = CreateServices(db, systemUser, clock);
        var result = await invoiceService.GenerateMonthlyInvoicesAsync(
            new GenerateMonthlyInvoicesRequestDto { BillingMonth = "2026-11", AllowPartial = true },
            isSystemCronjob: true);

        Assert.Equal(2, result.GeneratedCount);

        var audits = await db.AuditLogs
            .IgnoreQueryFilters()
            .Where(a => a.EntityName == nameof(Invoice) && a.Action == AuditAction.Insert)
            .ToListAsync();
        Assert.Equal(2, audits.Count);
        Assert.All(audits, a => Assert.Null(a.PerformedByUserId));
    }
}
