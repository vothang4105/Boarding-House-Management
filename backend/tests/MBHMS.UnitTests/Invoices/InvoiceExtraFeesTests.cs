using MBHMS.Application.Common.Interfaces;
using MBHMS.Application.Features.ElectricityReadings.Validators;
using MBHMS.Application.Features.Invoices.DTOs;
using MBHMS.Application.Features.Invoices.Validators;
using MBHMS.Domain.Common;
using MBHMS.Domain.Entities;
using MBHMS.Domain.Enums;
using MBHMS.Domain.Exceptions;
using MBHMS.Infrastructure.Persistence;
using MBHMS.Infrastructure.Persistence.Interceptors;
using MBHMS.Infrastructure.Services;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging.Abstractions;
using Xunit;
using ValidationException = MBHMS.Domain.Exceptions.ValidationException;

namespace MBHMS.UnitTests.Invoices;

public class InvoiceExtraFeesTests
{
    private sealed class FakeClock : IDateTimeProvider
    {
        public DateTimeOffset Current { get; set; } = new(2026, 11, 29, 10, 0, 0, TimeSpan.FromHours(7));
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

    private static InvoiceService CreateService(AppDbContext db, ICurrentUserService currentUser, IDateTimeProvider clock)
    {
        var config = new ConfigurationBuilder().Build();
        var priceService = new UtilityPriceService(db, currentUser, new UpdateUtilityPricesRequestValidator());
        return new InvoiceService(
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
    }

    private sealed record SeedInfo(
        Guid OwnerId,
        Guid ManagerAId,
        Guid TenantAId,
        Guid BuildingAId,
        Guid BuildingBId,
        Guid DraftInvoiceAId,
        Guid DraftInvoiceBId,
        decimal BaseTotalA);

    private static async Task<SeedInfo> SeedDraftInvoicesAsync(AppDbContext db)
    {
        var ownerId = Guid.NewGuid();
        var managerAId = Guid.NewGuid();
        var tenantAUserId = Guid.NewGuid();

        db.Users.AddRange(
            new User { Id = ownerId, Email = "owner@mbhms.vn", FullName = "Chủ Nhà", PhoneNumber = "0901000001", PasswordHash = "h", Role = UserRole.Owner, IsActive = true },
            new User { Id = managerAId, Email = "mgr-a@mbhms.vn", FullName = "Quản Lý A", PhoneNumber = "0901000002", PasswordHash = "h", Role = UserRole.Manager, IsActive = true },
            new User { Id = tenantAUserId, Email = "tenant-a@mbhms.vn", FullName = "Khách A", PhoneNumber = "0901000003", PasswordHash = "h", Role = UserRole.Tenant, IsActive = true });

        var buildingAId = Guid.NewGuid();
        var buildingBId = Guid.NewGuid();
        db.Buildings.AddRange(
            new Building { Id = buildingAId, Name = "Dãy A", Address = "HN", TotalRooms = 10, ManagerId = managerAId },
            new Building { Id = buildingBId, Name = "Dãy B", Address = "HN", TotalRooms = 10, ManagerId = ownerId });

        var roomAId = Guid.NewGuid();
        var roomBId = Guid.NewGuid();
        db.Rooms.AddRange(
            new Room { Id = roomAId, BuildingId = buildingAId, RoomNumber = "A101", RoomType = RoomType.Double, MaxOccupants = 2, BasePrice = 3_000_000m, Status = RoomStatus.Occupied },
            new Room { Id = roomBId, BuildingId = buildingBId, RoomNumber = "B201", RoomType = RoomType.Single, MaxOccupants = 1, BasePrice = 2_500_000m, Status = RoomStatus.Occupied });

        var tenantAId = Guid.NewGuid();
        var tenantBId = Guid.NewGuid();
        db.Tenants.AddRange(
            new Tenant { Id = tenantAId, UserId = tenantAUserId, FullName = "Khách A", PhoneNumber = "0901000003", IdentityNumber = "001200000011" },
            new Tenant { Id = tenantBId, FullName = "Khách B", PhoneNumber = "0901000004", IdentityNumber = "001200000012" });

        var contractAId = Guid.NewGuid();
        var contractBId = Guid.NewGuid();
        db.Contracts.AddRange(
            new Contract { Id = contractAId, ContractCode = "HD-A101-202609", RoomId = roomAId, RepresentativeTenantId = tenantAId, StartDate = new DateOnly(2026, 9, 1), EndDate = new DateOnly(2027, 8, 31), MonthlyRent = 3_000_000m, DepositAmount = 3_000_000m, VehicleCount = 1, Status = ContractStatus.Active },
            new Contract { Id = contractBId, ContractCode = "HD-B201-202609", RoomId = roomBId, RepresentativeTenantId = tenantBId, StartDate = new DateOnly(2026, 9, 1), EndDate = new DateOnly(2027, 8, 31), MonthlyRent = 2_500_000m, DepositAmount = 2_500_000m, VehicleCount = 1, Status = ContractStatus.Active });

        // BaseTotalA = 3.000.000 + 350.000 + 100.000 + 50.000 + 20.000 + 100.000 = 3.620.000
        const decimal baseTotalA = 3_620_000m;
        var invAId = Guid.NewGuid();
        var invBId = Guid.NewGuid();

        db.Invoices.AddRange(
            new Invoice
            {
                Id = invAId,
                InvoiceCode = "HD202611A101",
                ContractId = contractAId,
                RoomId = roomAId,
                BillingMonth = "2026-11",
                RoomPriceSnapshot = 3_000_000m,
                ElectricityUsageKwh = 100,
                ElectricityPriceSnapshot = 3_500m,
                ElectricityAmount = 350_000m,
                WaterOccupantsCount = 1,
                WaterPriceSnapshot = 100_000m,
                WaterAmount = 100_000m,
                InternetOccupantsCount = 1,
                InternetPriceSnapshot = 50_000m,
                InternetAmount = 50_000m,
                WastePriceSnapshot = 20_000m,
                WasteAmount = 20_000m,
                VehicleCountSnapshot = 1,
                ParkingPriceSnapshot = 100_000m,
                ParkingAmount = 100_000m,
                ExtraFeesAmount = 0m,
                TotalAmount = baseTotalA,
                Status = InvoiceStatus.Draft,
                DueDate = new DateOnly(2026, 12, 5)
            },
            new Invoice
            {
                Id = invBId,
                InvoiceCode = "HD202611B201",
                ContractId = contractBId,
                RoomId = roomBId,
                BillingMonth = "2026-11",
                RoomPriceSnapshot = 2_500_000m,
                ElectricityUsageKwh = 50,
                ElectricityPriceSnapshot = 3_500m,
                ElectricityAmount = 175_000m,
                WaterOccupantsCount = 1,
                WaterPriceSnapshot = 100_000m,
                WaterAmount = 100_000m,
                InternetOccupantsCount = 1,
                InternetPriceSnapshot = 50_000m,
                InternetAmount = 50_000m,
                WastePriceSnapshot = 20_000m,
                WasteAmount = 20_000m,
                VehicleCountSnapshot = 1,
                ParkingPriceSnapshot = 100_000m,
                ParkingAmount = 100_000m,
                ExtraFeesAmount = 0m,
                TotalAmount = 2_945_000m,
                Status = InvoiceStatus.Draft,
                DueDate = new DateOnly(2026, 12, 5)
            });

        await db.SaveChangesAsync();

        return new SeedInfo(ownerId, managerAId, tenantAUserId, buildingAId, buildingBId, invAId, invBId, baseTotalA);
    }

    [Fact]
    public async Task AddExtraFee_PositiveChargeOnDraft_UpdatesTotalsAndWritesAuditLog()
    {
        var dbName = Guid.NewGuid().ToString();
        var clock = new FakeClock();
        var ownerId = Guid.NewGuid();
        var ownerUser = new FakeCurrentUserService { UserId = ownerId, Role = UserRole.Owner };
        await using var db = CreateDb(dbName, clock, ownerUser);
        var seed = await SeedDraftInvoicesAsync(db);

        var service = CreateService(db, ownerUser, clock);
        var res = await service.AddExtraFeeAsync(seed.DraftInvoiceAId, new UpsertInvoiceExtraFeeRequestDto
        {
            FeeName = "Làm thêm 01 thẻ từ ra vào cổng",
            Amount = 50_000m,
            Description = "Cấp ngày 15/11/2026"
        });

        Assert.Equal(50_000m, res.ExtraFeesAmount);
        Assert.Equal(seed.BaseTotalA + 50_000m, res.TotalAmount);
        Assert.Single(res.ExtraFees);
        Assert.Equal("Làm thêm 01 thẻ từ ra vào cổng", res.ExtraFees[0].FeeName);

        var updateAudits = await db.AuditLogs
            .IgnoreQueryFilters()
            .Where(a => a.EntityName == nameof(Invoice)
                && a.EntityId == seed.DraftInvoiceAId
                && a.Action == AuditAction.Update)
            .ToListAsync();
        Assert.Single(updateAudits);
        Assert.Equal(ownerId, updateAudits[0].PerformedByUserId);
    }

    [Fact]
    public async Task AddExtraFee_NegativeDiscountOnDraft_ReducesTotalAccurately()
    {
        var dbName = Guid.NewGuid().ToString();
        var clock = new FakeClock();
        var ownerUser = new FakeCurrentUserService { UserId = Guid.NewGuid(), Role = UserRole.Owner };
        await using var db = CreateDb(dbName, clock, ownerUser);
        var seed = await SeedDraftInvoicesAsync(db);

        var service = CreateService(db, ownerUser, clock);
        var res = await service.AddExtraFeeAsync(seed.DraftInvoiceAId, new UpsertInvoiceExtraFeeRequestDto
        {
            FeeName = "Hỗ trợ giảm trừ sự cố nước",
            Amount = -120_000m,
            Description = "Miễn giảm tháng 11"
        });

        Assert.Equal(-120_000m, res.ExtraFeesAmount);
        Assert.Equal(seed.BaseTotalA - 120_000m, res.TotalAmount);
    }

    [Fact]
    public async Task UpdateExtraFee_OnDraft_RecalculatesTotalsAndWritesAuditLog()
    {
        var dbName = Guid.NewGuid().ToString();
        var clock = new FakeClock();
        var ownerUser = new FakeCurrentUserService { UserId = Guid.NewGuid(), Role = UserRole.Owner };
        await using var db = CreateDb(dbName, clock, ownerUser);
        var seed = await SeedDraftInvoicesAsync(db);

        var service = CreateService(db, ownerUser, clock);
        var added = await service.AddExtraFeeAsync(seed.DraftInvoiceAId, new UpsertInvoiceExtraFeeRequestDto
        {
            FeeName = "Sửa khóa cửa",
            Amount = 80_000m
        });

        var feeId = added.ExtraFees[0].Id;
        var updated = await service.UpdateExtraFeeAsync(seed.DraftInvoiceAId, feeId, new UpsertInvoiceExtraFeeRequestDto
        {
            FeeName = "Thay ổ khóa mới",
            Amount = 150_000m,
            Description = "Có biên lai thợ"
        });

        Assert.Equal(150_000m, updated.ExtraFeesAmount);
        Assert.Equal(seed.BaseTotalA + 150_000m, updated.TotalAmount);
        Assert.Single(updated.ExtraFees);
        Assert.Equal("Thay ổ khóa mới", updated.ExtraFees[0].FeeName);
        Assert.Equal("Có biên lai thợ", updated.ExtraFees[0].Description);

        var updateAudits = await db.AuditLogs
            .IgnoreQueryFilters()
            .Where(a => a.EntityName == nameof(Invoice)
                && a.EntityId == seed.DraftInvoiceAId
                && a.Action == AuditAction.Update)
            .ToListAsync();
        Assert.Equal(2, updateAudits.Count);
    }

    [Fact]
    public async Task DeleteExtraFee_OnDraft_RestoresTotalsAndWritesAuditLog()
    {
        var dbName = Guid.NewGuid().ToString();
        var clock = new FakeClock();
        var ownerUser = new FakeCurrentUserService { UserId = Guid.NewGuid(), Role = UserRole.Owner };
        await using var db = CreateDb(dbName, clock, ownerUser);
        var seed = await SeedDraftInvoicesAsync(db);

        var service = CreateService(db, ownerUser, clock);
        var added = await service.AddExtraFeeAsync(seed.DraftInvoiceAId, new UpsertInvoiceExtraFeeRequestDto
        {
            FeeName = "Phí dọn vệ sinh hành lang",
            Amount = 100_000m
        });

        var afterDelete = await service.DeleteExtraFeeAsync(seed.DraftInvoiceAId, added.ExtraFees[0].Id);

        Assert.Equal(0m, afterDelete.ExtraFeesAmount);
        Assert.Equal(seed.BaseTotalA, afterDelete.TotalAmount);
        Assert.Empty(afterDelete.ExtraFees);

        var updateAudits = await db.AuditLogs
            .IgnoreQueryFilters()
            .Where(a => a.EntityName == nameof(Invoice)
                && a.EntityId == seed.DraftInvoiceAId
                && a.Action == AuditAction.Update)
            .ToListAsync();
        Assert.Equal(2, updateAudits.Count);
    }

    [Fact]
    public async Task AddExtraFee_ZeroAmountOrEmptyName_ThrowsValidationException()
    {
        var dbName = Guid.NewGuid().ToString();
        var clock = new FakeClock();
        var ownerUser = new FakeCurrentUserService { UserId = Guid.NewGuid(), Role = UserRole.Owner };
        await using var db = CreateDb(dbName, clock, ownerUser);
        var seed = await SeedDraftInvoicesAsync(db);

        var service = CreateService(db, ownerUser, clock);

        await Assert.ThrowsAsync<ValidationException>(() =>
            service.AddExtraFeeAsync(seed.DraftInvoiceAId, new UpsertInvoiceExtraFeeRequestDto
            {
                FeeName = "Khoản không hợp lệ",
                Amount = 0m
            }));

        await Assert.ThrowsAsync<ValidationException>(() =>
            service.AddExtraFeeAsync(seed.DraftInvoiceAId, new UpsertInvoiceExtraFeeRequestDto
            {
                FeeName = "   ",
                Amount = 50_000m
            }));
    }

    [Fact]
    public async Task AddOrUpdateExtraFee_DiscountCausingNegativeTotal_ThrowsBusinessRuleWithoutMutatingDb()
    {
        var dbName = Guid.NewGuid().ToString();
        var clock = new FakeClock();
        var ownerUser = new FakeCurrentUserService { UserId = Guid.NewGuid(), Role = UserRole.Owner };
        await using var db = CreateDb(dbName, clock, ownerUser);
        var seed = await SeedDraftInvoicesAsync(db);

        var service = CreateService(db, ownerUser, clock);

        var ex = await Assert.ThrowsAsync<BusinessRuleException>(() =>
            service.AddExtraFeeAsync(seed.DraftInvoiceAId, new UpsertInvoiceExtraFeeRequestDto
            {
                FeeName = "Giảm trừ quá lớn",
                Amount = -(seed.BaseTotalA + 1_000m)
            }));

        Assert.Equal("FR-23", ex.RuleCode);

        var inv = await db.Invoices.IgnoreQueryFilters().SingleAsync(i => i.Id == seed.DraftInvoiceAId);
        Assert.Equal(0m, inv.ExtraFeesAmount);
        Assert.Equal(seed.BaseTotalA, inv.TotalAmount);
        Assert.Equal(0, await db.InvoiceExtraFees.IgnoreQueryFilters().CountAsync());
    }

    [Theory]
    [InlineData(InvoiceStatus.Sent)]
    [InlineData(InvoiceStatus.Paid)]
    [InlineData(InvoiceStatus.Overdue)]
    [InlineData(InvoiceStatus.Cancelled)]
    public async Task ExtraFeeMutations_OnNonDraftInvoice_AllThrowFR23BusinessRuleException(InvoiceStatus lockedStatus)
    {
        var dbName = Guid.NewGuid().ToString();
        var clock = new FakeClock();
        var ownerUser = new FakeCurrentUserService { UserId = Guid.NewGuid(), Role = UserRole.Owner };
        await using var db = CreateDb(dbName, clock, ownerUser);
        var seed = await SeedDraftInvoicesAsync(db);

        var service = CreateService(db, ownerUser, clock);
        var added = await service.AddExtraFeeAsync(seed.DraftInvoiceAId, new UpsertInvoiceExtraFeeRequestDto
        {
            FeeName = "Thẻ từ",
            Amount = 50_000m
        });
        var feeId = added.ExtraFees[0].Id;

        var inv = await db.Invoices.IgnoreQueryFilters().SingleAsync(i => i.Id == seed.DraftInvoiceAId);
        inv.Status = lockedStatus;
        await db.SaveChangesAsync();

        var addEx = await Assert.ThrowsAsync<BusinessRuleException>(() =>
            service.AddExtraFeeAsync(seed.DraftInvoiceAId, new UpsertInvoiceExtraFeeRequestDto
            {
                FeeName = "Thêm mới sau chốt",
                Amount = 20_000m
            }));
        Assert.Equal("FR-23", addEx.RuleCode);

        var updEx = await Assert.ThrowsAsync<BusinessRuleException>(() =>
            service.UpdateExtraFeeAsync(seed.DraftInvoiceAId, feeId, new UpsertInvoiceExtraFeeRequestDto
            {
                FeeName = "Sửa sau chốt",
                Amount = 60_000m
            }));
        Assert.Equal("FR-23", updEx.RuleCode);

        var delEx = await Assert.ThrowsAsync<BusinessRuleException>(() =>
            service.DeleteExtraFeeAsync(seed.DraftInvoiceAId, feeId));
        Assert.Equal("FR-23", delEx.RuleCode);
    }

    [Fact]
    public async Task ManagerBR14_CanMutateOwnBuildingDraft_AndBlocked403OnOtherBuilding()
    {
        var dbName = Guid.NewGuid().ToString();
        var clock = new FakeClock();
        var ownerUser = new FakeCurrentUserService { UserId = Guid.NewGuid(), Role = UserRole.Owner };

        SeedInfo seed;
        await using (var seedDb = CreateDb(dbName, clock, ownerUser))
        {
            seed = await SeedDraftInvoicesAsync(seedDb);
        }

        var managerUser = new FakeCurrentUserService
        {
            UserId = seed.ManagerAId,
            Role = UserRole.Manager,
            AssignedBuildingIds = new[] { seed.BuildingAId }
        };
        await using var mgrDb = CreateDb(dbName, clock, managerUser);
        var mgrService = CreateService(mgrDb, managerUser, clock);

        // Được phép thêm trên Dãy A của mình
        var added = await mgrService.AddExtraFeeAsync(seed.DraftInvoiceAId, new UpsertInvoiceExtraFeeRequestDto
        {
            FeeName = "Sửa vòi nước",
            Amount = 70_000m
        });
        Assert.Equal(70_000m, added.ExtraFeesAmount);

        // Bị chặn 403 trên Dãy B
        await Assert.ThrowsAsync<ForbiddenAccessException>(() =>
            mgrService.AddExtraFeeAsync(seed.DraftInvoiceBId, new UpsertInvoiceExtraFeeRequestDto
            {
                FeeName = "Phí chéo dãy",
                Amount = 30_000m
            }));
    }

    [Fact]
    public async Task Tenant_IsBlocked403_OnAllExtraFeeMutations()
    {
        var dbName = Guid.NewGuid().ToString();
        var clock = new FakeClock();
        var ownerUser = new FakeCurrentUserService { UserId = Guid.NewGuid(), Role = UserRole.Owner };

        SeedInfo seed;
        Guid feeId;
        await using (var seedDb = CreateDb(dbName, clock, ownerUser))
        {
            seed = await SeedDraftInvoicesAsync(seedDb);
            var ownerService = CreateService(seedDb, ownerUser, clock);
            var added = await ownerService.AddExtraFeeAsync(seed.DraftInvoiceAId, new UpsertInvoiceExtraFeeRequestDto
            {
                FeeName = "Thẻ từ",
                Amount = 50_000m
            });
            feeId = added.ExtraFees[0].Id;
        }

        var tenantUser = new FakeCurrentUserService { UserId = seed.TenantAId, Role = UserRole.Tenant };
        await using var tenantDb = CreateDb(dbName, clock, tenantUser);
        var tenantService = CreateService(tenantDb, tenantUser, clock);

        await Assert.ThrowsAsync<ForbiddenAccessException>(() =>
            tenantService.AddExtraFeeAsync(seed.DraftInvoiceAId, new UpsertInvoiceExtraFeeRequestDto
            {
                FeeName = "Tự giảm giá",
                Amount = -500_000m
            }));

        await Assert.ThrowsAsync<ForbiddenAccessException>(() =>
            tenantService.UpdateExtraFeeAsync(seed.DraftInvoiceAId, feeId, new UpsertInvoiceExtraFeeRequestDto
            {
                FeeName = "Sửa trộm",
                Amount = 1_000m
            }));

        await Assert.ThrowsAsync<ForbiddenAccessException>(() =>
            tenantService.DeleteExtraFeeAsync(seed.DraftInvoiceAId, feeId));
    }

    [Fact]
    public async Task UpdateOrDeleteExtraFee_CrossInvoiceOrMissingIds_ThrowsNotFoundException()
    {
        var dbName = Guid.NewGuid().ToString();
        var clock = new FakeClock();
        var ownerUser = new FakeCurrentUserService { UserId = Guid.NewGuid(), Role = UserRole.Owner };
        await using var db = CreateDb(dbName, clock, ownerUser);
        var seed = await SeedDraftInvoicesAsync(db);

        var service = CreateService(db, ownerUser, clock);
        var feeOnB = await service.AddExtraFeeAsync(seed.DraftInvoiceBId, new UpsertInvoiceExtraFeeRequestDto
        {
            FeeName = "Phí dãy B",
            Amount = 40_000m
        });

        // Fee thuộc hóa đơn B nhưng gọi qua hóa đơn A -> 404
        await Assert.ThrowsAsync<NotFoundException>(() =>
            service.UpdateExtraFeeAsync(seed.DraftInvoiceAId, feeOnB.ExtraFees[0].Id, new UpsertInvoiceExtraFeeRequestDto
            {
                FeeName = "Đổi tên",
                Amount = 45_000m
            }));

        await Assert.ThrowsAsync<NotFoundException>(() =>
            service.DeleteExtraFeeAsync(seed.DraftInvoiceAId, feeOnB.ExtraFees[0].Id));

        await Assert.ThrowsAsync<NotFoundException>(() =>
            service.AddExtraFeeAsync(Guid.NewGuid(), new UpsertInvoiceExtraFeeRequestDto
            {
                FeeName = "Hóa đơn không tồn tại",
                Amount = 10_000m
            }));
    }

    [Fact]
    public async Task MultipleChargesAndDiscounts_MaintainExactRunningTotal()
    {
        var dbName = Guid.NewGuid().ToString();
        var clock = new FakeClock();
        var ownerUser = new FakeCurrentUserService { UserId = Guid.NewGuid(), Role = UserRole.Owner };
        await using var db = CreateDb(dbName, clock, ownerUser);
        var seed = await SeedDraftInvoicesAsync(db);

        var service = CreateService(db, ownerUser, clock);
        await service.AddExtraFeeAsync(seed.DraftInvoiceAId, new UpsertInvoiceExtraFeeRequestDto { FeeName = "Thẻ từ", Amount = 50_000m });
        await service.AddExtraFeeAsync(seed.DraftInvoiceAId, new UpsertInvoiceExtraFeeRequestDto { FeeName = "Bóng đèn LED", Amount = 90_000m });
        var finalState = await service.AddExtraFeeAsync(seed.DraftInvoiceAId, new UpsertInvoiceExtraFeeRequestDto { FeeName = "Giảm trừ thanh toán sớm", Amount = -40_000m });

        Assert.Equal(3, finalState.ExtraFees.Count);
        Assert.Equal(100_000m, finalState.ExtraFeesAmount);
        Assert.Equal(seed.BaseTotalA + 100_000m, finalState.TotalAmount);
    }
}
