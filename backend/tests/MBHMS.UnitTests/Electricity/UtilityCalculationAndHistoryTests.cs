using MBHMS.Application.Common.Interfaces;
using MBHMS.Application.Features.ElectricityReadings.DTOs;
using MBHMS.Application.Features.ElectricityReadings.Services;
using MBHMS.Application.Features.ElectricityReadings.Validators;
using MBHMS.Domain.Common;
using MBHMS.Domain.Constants;
using MBHMS.Domain.Entities;
using MBHMS.Domain.Enums;
using MBHMS.Domain.Exceptions;
using MBHMS.Infrastructure.Persistence;
using MBHMS.Infrastructure.Persistence.Interceptors;
using MBHMS.Infrastructure.Services;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Xunit;
using ValidationException = MBHMS.Domain.Exceptions.ValidationException;

namespace MBHMS.UnitTests.Electricity;

public class UtilityCalculationAndHistoryTests
{
    private sealed class FakeDateTimeProvider : IDateTimeProvider
    {
        public DateTimeOffset Current { get; set; } = new(2026, 12, 27, 10, 0, 0, TimeSpan.FromHours(7));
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

    private sealed class StubStorageService : IStorageService
    {
        public Task<string> UploadPublicFileAsync(string bucketName, string fileName, Stream content, string contentType, CancellationToken cancellationToken = default)
            => Task.FromResult(fileName);
        public Task<string> UploadPrivateFileAsync(string bucketName, string fileName, Stream content, string contentType, CancellationToken cancellationToken = default)
            => Task.FromResult(fileName);
        public Task<string> GetSignedUrlAsync(string bucketName, string fileName, int expirySeconds = 900, CancellationToken cancellationToken = default)
            => Task.FromResult($"https://demo.supabase.co/storage/v1/object/sign/{bucketName}/{fileName}");
        public Task DeleteFileAsync(string bucketName, string fileName, CancellationToken cancellationToken = default)
            => Task.CompletedTask;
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

    private static (UtilityPriceService PriceService, ElectricityReadingService ReadingService) CreateServices(
        AppDbContext db,
        ICurrentUserService currentUser,
        IDateTimeProvider clock)
    {
        var config = new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["Supabase:Storage:PrivateDocumentsBucket"] = "private-documents"
            })
            .Build();

        var priceService = new UtilityPriceService(db, currentUser, new UpdateUtilityPricesRequestValidator());
        var readingService = new ElectricityReadingService(
            db,
            currentUser,
            clock,
            new StubStorageService(),
            config,
            priceService,
            new UpsertElectricityReadingRequestValidator(),
            new SyncElectricityReadingsBatchRequestValidator());

        return (priceService, readingService);
    }

    private sealed record SeedData(
        Guid OwnerId,
        Guid ManagerAId,
        Guid Tenant1UserId,
        Guid Tenant2UserId,
        Guid BuildingAId,
        Guid BuildingBId,
        Guid RoomA101,
        Guid RoomA102EmptyHistory,
        Guid RoomB201);

    private static async Task<SeedData> SeedAsync(AppDbContext db)
    {
        var ownerId = Guid.NewGuid();
        var managerAId = Guid.NewGuid();
        var tenant1UserId = Guid.NewGuid();
        var tenant2UserId = Guid.NewGuid();

        var buildingA = new Building { Id = Guid.NewGuid(), Name = "Dãy A - Lan Anh", Address = "12 Đường 6", TotalRooms = 10, ManagerId = managerAId };
        var buildingB = new Building { Id = Guid.NewGuid(), Name = "Dãy B - Thảo Nguyên", Address = "34 Đường 8", TotalRooms = 10, ManagerId = ownerId };

        var roomA101 = new Room { Id = Guid.NewGuid(), BuildingId = buildingA.Id, RoomNumber = "A101", RoomType = RoomType.Double, AreaSquareMeters = 24, BasePrice = 3000000m, MaxOccupants = 2, Status = RoomStatus.Occupied };
        var roomA102 = new Room { Id = Guid.NewGuid(), BuildingId = buildingA.Id, RoomNumber = "A102", RoomType = RoomType.Single, AreaSquareMeters = 18, BasePrice = 2200000m, MaxOccupants = 1, Status = RoomStatus.Empty };
        var roomB201 = new Room { Id = Guid.NewGuid(), BuildingId = buildingB.Id, RoomNumber = "B201", RoomType = RoomType.Family, AreaSquareMeters = 32, BasePrice = 4200000m, MaxOccupants = 4, Status = RoomStatus.Occupied };

        var tenant1 = new Tenant { Id = Guid.NewGuid(), UserId = tenant1UserId, FullName = "Nguyễn Văn An", IdentityNumber = "079201001122", PhoneNumber = "0901112233" };
        var tenant2 = new Tenant { Id = Guid.NewGuid(), UserId = tenant2UserId, FullName = "Trần Thị Bình", IdentityNumber = "079201004455", PhoneNumber = "0904445566" };

        var contractA101 = new Contract
        {
            Id = Guid.NewGuid(),
            ContractCode = "HD-A101-202601",
            RoomId = roomA101.Id,
            RepresentativeTenantId = tenant1.Id,
            StartDate = new DateOnly(2026, 1, 1),
            EndDate = new DateOnly(2027, 1, 1),
            MonthlyRent = 3000000m,
            DepositAmount = 3000000m,
            VehicleCount = 2,
            Status = ContractStatus.Active,
            Members = new List<ContractMember>
            {
                new() { Id = Guid.NewGuid(), FullName = "Lê Minh Hoàng", Relationship = "Bạn cùng phòng", JoinedAt = new DateOnly(2026, 1, 1) }
            }
        };

        var contractB201 = new Contract
        {
            Id = Guid.NewGuid(),
            ContractCode = "HD-B201-202601",
            RoomId = roomB201.Id,
            RepresentativeTenantId = tenant2.Id,
            StartDate = new DateOnly(2026, 1, 1),
            EndDate = new DateOnly(2027, 1, 1),
            MonthlyRent = 4200000m,
            DepositAmount = 4200000m,
            VehicleCount = 3,
            Status = ContractStatus.Active
        };

        // 15 tháng liên tiếp cho A101 (từ 2025-10 đến 2026-12) để kiểm tra cắt đúng 12 kỳ gần nhất (2026-01 -> 2026-12)
        var readings = new List<ElectricityReading>();
        var cursor = 1000;
        var startMonth = new DateOnly(2025, 10, 1);
        for (var i = 0; i < 15; i++)
        {
            var m = startMonth.AddMonths(i);
            var usage = i == 14 ? 250 : 100 + (i % 3) * 10; // Tháng cuối 2026-12 = 250 kWh (bất thường)
            var next = cursor + usage;
            readings.Add(new ElectricityReading
            {
                Id = Guid.NewGuid(),
                RoomId = roomA101.Id,
                BillingMonth = m.ToString("yyyy-MM"),
                OldIndex = cursor,
                NewIndex = next,
                UsageKwh = usage,
                IsAbnormal = i == 14,
                MeterPhotoKey = i == 14 ? "meter-photos/2026-12/A101/photo.jpg" : null,
                ClientSyncId = Guid.NewGuid(),
                RecordedByUserId = managerAId,
                RecordedAt = new DateTimeOffset(m.Year, m.Month, 27, 15, 0, 0, TimeSpan.FromHours(7)),
                CreatedAt = new DateTimeOffset(m.Year, m.Month, 27, 15, 0, 0, TimeSpan.FromHours(7))
            });
            cursor = next;
        }

        db.Buildings.AddRange(buildingA, buildingB);
        db.Rooms.AddRange(roomA101, roomA102, roomB201);
        db.Tenants.AddRange(tenant1, tenant2);
        db.Contracts.AddRange(contractA101, contractB201);
        db.ElectricityReadings.AddRange(readings);
        await db.SaveChangesAsync();

        return new SeedData(ownerId, managerAId, tenant1UserId, tenant2UserId, buildingA.Id, buildingB.Id, roomA101.Id, roomA102.Id, roomB201.Id);
    }

    [Fact]
    public void UtilityFeeCalculator_SingleDoubleFamilyAndExtraFees_CalculatesExactAmounts()
    {
        // Phòng đơn: 1 người, 0 xe, 100 kWh
        var single = UtilityFeeCalculator.Calculate(new UtilityFeeCalculationInput
        {
            RoomPrice = 2200000m,
            ElectricityUsageKwh = 100,
            OccupantsCount = 1,
            VehicleCount = 0
        });
        Assert.Equal(350000m, single.ElectricityAmount);
        Assert.Equal(100000m, single.WaterAmount);
        Assert.Equal(50000m, single.InternetAmount);
        Assert.Equal(20000m, single.WasteAmount);
        Assert.Equal(0m, single.ParkingAmount);
        Assert.Equal(520000m, single.TotalUtilitiesAmount);
        Assert.Equal(2720000m, single.TotalAmount);

        // Phòng đôi: 2 người, 2 xe, 150 kWh + 50.000đ phụ thu
        var doubleRoom = UtilityFeeCalculator.Calculate(new UtilityFeeCalculationInput
        {
            RoomPrice = 3000000m,
            ElectricityUsageKwh = 150,
            OccupantsCount = 2,
            VehicleCount = 2,
            ExtraFeesAmount = 50000m
        });
        Assert.Equal(525000m, doubleRoom.ElectricityAmount);
        Assert.Equal(200000m, doubleRoom.WaterAmount);
        Assert.Equal(100000m, doubleRoom.InternetAmount);
        Assert.Equal(20000m, doubleRoom.WasteAmount);
        Assert.Equal(200000m, doubleRoom.ParkingAmount);
        Assert.Equal(1045000m, doubleRoom.TotalUtilitiesAmount);
        Assert.Equal(4095000m, doubleRoom.TotalAmount);

        // Phòng gia đình: 4 người, 3 xe, 0 kWh với đơn giá Chủ nhà tùy chỉnh
        var customRates = new UtilityPriceRates
        {
            ElectricityUnitPrice = 4000m,
            WaterUnitPricePerPerson = 120000m,
            InternetUnitPricePerPerson = 60000m,
            WasteUnitPricePerRoom = 30000m,
            ParkingUnitPricePerVehicle = 150000m
        };
        var family = UtilityFeeCalculator.Calculate(
            new UtilityFeeCalculationInput
            {
                RoomPrice = 4500000m,
                ElectricityUsageKwh = 0,
                OccupantsCount = 4,
                VehicleCount = 3
            },
            customRates);
        Assert.Equal(480000m, family.WaterAmount);
        Assert.Equal(240000m, family.InternetAmount);
        Assert.Equal(30000m, family.WasteAmount);
        Assert.Equal(450000m, family.ParkingAmount);
        Assert.Equal(1200000m, family.TotalUtilitiesAmount);
        Assert.Equal(5700000m, family.TotalAmount);
    }

    [Fact]
    public void UtilityFeeCalculator_NegativeInputs_ThrowsBusinessRuleException()
    {
        Assert.Throws<BusinessRuleException>(() => UtilityFeeCalculator.Calculate(new UtilityFeeCalculationInput { RoomPrice = -1 }));
        Assert.Throws<BusinessRuleException>(() => UtilityFeeCalculator.Calculate(new UtilityFeeCalculationInput { ElectricityUsageKwh = -5 }));
        Assert.Throws<BusinessRuleException>(() => UtilityFeeCalculator.Calculate(new UtilityFeeCalculationInput { OccupantsCount = -1 }));
        Assert.Throws<BusinessRuleException>(() => UtilityFeeCalculator.Calculate(new UtilityFeeCalculationInput { VehicleCount = -1 }));
    }

    [Fact]
    public async Task UtilityPriceService_DefaultReturnsBusinessRulesConstants_OwnerCanUpdateAndPersist()
    {
        var clock = new FakeDateTimeProvider();
        var owner = new FakeCurrentUserService { UserId = Guid.NewGuid(), Role = UserRole.Owner };
        await using var db = CreateDb(nameof(UtilityPriceService_DefaultReturnsBusinessRulesConstants_OwnerCanUpdateAndPersist), clock, owner);
        var (priceService, _) = CreateServices(db, owner, clock);

        var initial = await priceService.GetCurrentPricesAsync();
        Assert.False(initial.IsCustomized);
        Assert.Equal(BusinessRulesConstants.ElectricityUnitPrice, initial.ElectricityUnitPrice);
        Assert.Equal(BusinessRulesConstants.WaterUnitPricePerPerson, initial.WaterUnitPricePerPerson);

        var updated = await priceService.UpdatePricesAsync(new UpdateUtilityPricesRequestDto
        {
            ElectricityUnitPrice = 4000m,
            WaterUnitPricePerPerson = 120000m,
            InternetUnitPricePerPerson = 60000m,
            WasteUnitPricePerRoom = 25000m,
            ParkingUnitPricePerVehicle = 120000m
        });

        Assert.True(updated.IsCustomized);
        Assert.Equal(4000m, updated.ElectricityUnitPrice);
        Assert.Equal(120000m, updated.WaterUnitPricePerPerson);
        Assert.Equal(60000m, updated.InternetUnitPricePerPerson);
        Assert.Equal(25000m, updated.WasteUnitPricePerRoom);
        Assert.Equal(120000m, updated.ParkingUnitPricePerVehicle);

        var fetchedAgain = await priceService.GetCurrentPricesAsync();
        Assert.True(fetchedAgain.IsCustomized);
        Assert.Equal(4000m, fetchedAgain.ElectricityUnitPrice);
    }

    [Fact]
    public async Task UtilityPriceService_ManagerAndTenantCannotUpdate_NegativePriceThrowsValidation()
    {
        var clock = new FakeDateTimeProvider();
        var owner = new FakeCurrentUserService { UserId = Guid.NewGuid(), Role = UserRole.Owner };
        await using var db = CreateDb(nameof(UtilityPriceService_ManagerAndTenantCannotUpdate_NegativePriceThrowsValidation), clock, owner);

        var manager = new FakeCurrentUserService { UserId = Guid.NewGuid(), Role = UserRole.Manager };
        var (managerPriceService, _) = CreateServices(db, manager, clock);
        await Assert.ThrowsAsync<ForbiddenAccessException>(() =>
            managerPriceService.UpdatePricesAsync(new UpdateUtilityPricesRequestDto
            {
                ElectricityUnitPrice = 4000m,
                WaterUnitPricePerPerson = 100000m,
                InternetUnitPricePerPerson = 50000m,
                WasteUnitPricePerRoom = 20000m,
                ParkingUnitPricePerVehicle = 100000m
            }));

        var tenant = new FakeCurrentUserService { UserId = Guid.NewGuid(), Role = UserRole.Tenant };
        var (tenantPriceService, _) = CreateServices(db, tenant, clock);
        await Assert.ThrowsAsync<ForbiddenAccessException>(() =>
            tenantPriceService.UpdatePricesAsync(new UpdateUtilityPricesRequestDto
            {
                ElectricityUnitPrice = 3000m,
                WaterUnitPricePerPerson = 100000m,
                InternetUnitPricePerPerson = 50000m,
                WasteUnitPricePerRoom = 20000m,
                ParkingUnitPricePerVehicle = 100000m
            }));

        var (ownerPriceService, _) = CreateServices(db, owner, clock);
        await Assert.ThrowsAsync<ValidationException>(() =>
            ownerPriceService.UpdatePricesAsync(new UpdateUtilityPricesRequestDto
            {
                ElectricityUnitPrice = -100m,
                WaterUnitPricePerPerson = 100000m,
                InternetUnitPricePerPerson = 50000m,
                WasteUnitPricePerRoom = 20000m,
                ParkingUnitPricePerVehicle = 100000m
            }));
    }

    [Fact]
    public async Task GetRoomUtilityPreviewAsync_UsesOwnerUpdatedPricesAndActiveContractOccupants()
    {
        var clock = new FakeDateTimeProvider();
        var owner = new FakeCurrentUserService { UserId = Guid.NewGuid(), Role = UserRole.Owner };
        await using var db = CreateDb(nameof(GetRoomUtilityPreviewAsync_UsesOwnerUpdatedPricesAndActiveContractOccupants), clock, owner);
        var seed = await SeedAsync(db);
        var (priceService, readingService) = CreateServices(db, owner, clock);

        // Chủ nhà đổi đơn giá điện lên 4.000đ/kWh và nước lên 120.000đ/người
        await priceService.UpdatePricesAsync(new UpdateUtilityPricesRequestDto
        {
            ElectricityUnitPrice = 4000m,
            WaterUnitPricePerPerson = 120000m,
            InternetUnitPricePerPerson = 50000m,
            WasteUnitPricePerRoom = 20000m,
            ParkingUnitPricePerVehicle = 100000m
        });

        // A101 có HĐ 3.000.000đ, 2 người (1 đại diện + 1 member), 2 xe, tháng 2026-12 dùng 250 kWh
        var preview = await readingService.GetRoomUtilityPreviewAsync(seed.RoomA101, "2026-12");

        Assert.True(preview.HasActiveContract);
        Assert.True(preview.HasElectricityReading);
        Assert.Equal(2, preview.OccupantsCount);
        Assert.Equal(2, preview.VehicleCount);
        Assert.Equal(250, preview.ElectricityUsageKwh);
        Assert.Equal(4000m, preview.ElectricityUnitPrice);
        Assert.Equal(1000000m, preview.ElectricityAmount); // 250 * 4000
        Assert.Equal(240000m, preview.WaterAmount);        // 2 * 120000
        Assert.Equal(100000m, preview.InternetAmount);     // 2 * 50000
        Assert.Equal(20000m, preview.WasteAmount);
        Assert.Equal(200000m, preview.ParkingAmount);      // 2 * 100000
        Assert.Equal(1560000m, preview.TotalUtilitiesAmount);
        Assert.Equal(4560000m, preview.TotalMonthlyEstimate);
    }

    [Fact]
    public async Task GetRoomUtilityPreviewAsync_NoElectricityReadingYet_ReturnsZeroElectricityAndKeepsFixedFees()
    {
        var clock = new FakeDateTimeProvider();
        var owner = new FakeCurrentUserService { UserId = Guid.NewGuid(), Role = UserRole.Owner };
        await using var db = CreateDb(nameof(GetRoomUtilityPreviewAsync_NoElectricityReadingYet_ReturnsZeroElectricityAndKeepsFixedFees), clock, owner);
        var seed = await SeedAsync(db);
        var (_, readingService) = CreateServices(db, owner, clock);

        var preview = await readingService.GetRoomUtilityPreviewAsync(seed.RoomA101, "2027-01");

        Assert.False(preview.HasElectricityReading);
        Assert.Equal(0, preview.ElectricityUsageKwh);
        Assert.Equal(0m, preview.ElectricityAmount);
        Assert.Equal(200000m, preview.WaterAmount);
        Assert.Equal(3520000m, preview.TotalMonthlyEstimate);
    }

    [Fact]
    public async Task GetRoomElectricityHistoryAsync_SlicesLatest12Of15MonthsSortedAscendingWithStats()
    {
        var clock = new FakeDateTimeProvider();
        var owner = new FakeCurrentUserService { UserId = Guid.NewGuid(), Role = UserRole.Owner };
        await using var db = CreateDb(nameof(GetRoomElectricityHistoryAsync_SlicesLatest12Of15MonthsSortedAscendingWithStats), clock, owner);
        var seed = await SeedAsync(db);
        var (_, readingService) = CreateServices(db, owner, clock);

        var history = await readingService.GetRoomElectricityHistoryAsync(seed.RoomA101, 12);

        Assert.Equal(12, history.Items.Count);
        Assert.Equal("2026-01", history.Items[0].BillingMonth);
        Assert.Equal("2026-12", history.Items[^1].BillingMonth);
        Assert.Equal(250, history.MaxMonthlyKwh);
        Assert.Equal(1, history.AbnormalMonthsCount);
        Assert.True(history.Items[^1].HasMeterPhoto);
        Assert.Equal(history.Items.Sum(i => i.UsageKwh), history.TotalKwh);
        Assert.Equal(history.TotalKwh * BusinessRulesConstants.ElectricityUnitPrice, history.TotalAmount);
    }

    [Fact]
    public async Task GetRoomElectricityHistoryAsync_EmptyRoom_ReturnsZeroStatsAndEmptyItems()
    {
        var clock = new FakeDateTimeProvider();
        var owner = new FakeCurrentUserService { UserId = Guid.NewGuid(), Role = UserRole.Owner };
        await using var db = CreateDb(nameof(GetRoomElectricityHistoryAsync_EmptyRoom_ReturnsZeroStatsAndEmptyItems), clock, owner);
        var seed = await SeedAsync(db);
        var (_, readingService) = CreateServices(db, owner, clock);

        var history = await readingService.GetRoomElectricityHistoryAsync(seed.RoomA102EmptyHistory, 12);

        Assert.Empty(history.Items);
        Assert.Equal(0m, history.AverageMonthlyKwh);
        Assert.Equal(0, history.TotalKwh);
        Assert.Equal(0m, history.TotalAmount);
    }

    [Fact]
    public async Task ManagerBuildingA_CannotViewHistoryOrPreviewOfBuildingB_ThrowsForbidden_BR14()
    {
        var clock = new FakeDateTimeProvider();
        var seedUser = new FakeCurrentUserService { UserId = Guid.NewGuid(), Role = UserRole.Owner };
        await using var db = CreateDb(nameof(ManagerBuildingA_CannotViewHistoryOrPreviewOfBuildingB_ThrowsForbidden_BR14), clock, seedUser);
        var seed = await SeedAsync(db);

        var managerA = new FakeCurrentUserService
        {
            UserId = seed.ManagerAId,
            Role = UserRole.Manager,
            AssignedBuildingIds = new[] { seed.BuildingAId }
        };
        var (_, readingService) = CreateServices(db, managerA, clock);

        // Được xem phòng A101 thuộc dãy A
        var allowedHistory = await readingService.GetRoomElectricityHistoryAsync(seed.RoomA101, 12);
        Assert.Equal(12, allowedHistory.Items.Count);

        // Chặn 403 phòng B201 thuộc dãy B
        await Assert.ThrowsAsync<ForbiddenAccessException>(() =>
            readingService.GetRoomElectricityHistoryAsync(seed.RoomB201, 12));
        await Assert.ThrowsAsync<ForbiddenAccessException>(() =>
            readingService.GetRoomUtilityPreviewAsync(seed.RoomB201, "2026-12"));
    }

    [Fact]
    public async Task TenantRole_CanViewOwnRoomHistoryAndPreview_BlockedFromOtherRoom()
    {
        var clock = new FakeDateTimeProvider();
        var seedUser = new FakeCurrentUserService { UserId = Guid.NewGuid(), Role = UserRole.Owner };
        await using var db = CreateDb(nameof(TenantRole_CanViewOwnRoomHistoryAndPreview_BlockedFromOtherRoom), clock, seedUser);
        var seed = await SeedAsync(db);

        var tenant1 = new FakeCurrentUserService { UserId = seed.Tenant1UserId, Role = UserRole.Tenant };
        var (_, tenant1Service) = CreateServices(db, tenant1, clock);

        var ownHistory = await tenant1Service.GetRoomElectricityHistoryAsync(seed.RoomA101, 12);
        Assert.Equal(12, ownHistory.Items.Count);
        var ownPreview = await tenant1Service.GetRoomUtilityPreviewAsync(seed.RoomA101, "2026-12");
        Assert.Equal("A101", ownPreview.RoomNumber);

        // Chặn 403 khi Tenant 1 xem phòng B201 của Tenant 2
        await Assert.ThrowsAsync<ForbiddenAccessException>(() =>
            tenant1Service.GetRoomElectricityHistoryAsync(seed.RoomB201, 12));
        await Assert.ThrowsAsync<ForbiddenAccessException>(() =>
            tenant1Service.GetRoomUtilityPreviewAsync(seed.RoomB201, "2026-12"));
    }

    [Fact]
    public async Task GetRoomElectricityHistoryAsync_UnknownRoomId_ThrowsNotFound()
    {
        var clock = new FakeDateTimeProvider();
        var owner = new FakeCurrentUserService { UserId = Guid.NewGuid(), Role = UserRole.Owner };
        await using var db = CreateDb(nameof(GetRoomElectricityHistoryAsync_UnknownRoomId_ThrowsNotFound), clock, owner);
        var (_, readingService) = CreateServices(db, owner, clock);

        await Assert.ThrowsAsync<NotFoundException>(() =>
            readingService.GetRoomElectricityHistoryAsync(Guid.NewGuid(), 12));
    }

    [Fact]
    public async Task ElectricityReadingService_UpsertAndSheet_UsesUpdatedOwnerElectricityUnitPrice()
    {
        var clock = new FakeDateTimeProvider();
        var owner = new FakeCurrentUserService { UserId = Guid.NewGuid(), Role = UserRole.Owner };
        await using var db = CreateDb(nameof(ElectricityReadingService_UpsertAndSheet_UsesUpdatedOwnerElectricityUnitPrice), clock, owner);
        var seed = await SeedAsync(db);
        var (priceService, readingService) = CreateServices(db, owner, clock);

        await priceService.UpdatePricesAsync(new UpdateUtilityPricesRequestDto
        {
            ElectricityUnitPrice = 4200m,
            WaterUnitPricePerPerson = 110000m,
            InternetUnitPricePerPerson = 55000m,
            WasteUnitPricePerRoom = 25000m,
            ParkingUnitPricePerVehicle = 120000m
        });

        var saved = await readingService.UpsertReadingAsync(new UpsertElectricityReadingRequestDto
        {
            RoomId = seed.RoomA102EmptyHistory,
            BillingMonth = "2026-12",
            OldIndexOverride = 100,
            NewIndex = 150
        });
        Assert.Equal(50 * 4200m, saved.EstimatedAmount);

        var sheet = await readingService.GetBuildingReadingsAsync(new ElectricityReadingsQueryDto
        {
            BuildingId = seed.BuildingAId,
            BillingMonth = "2026-12"
        });
        Assert.Equal(4200m, sheet.UnitPricePerKwh);
    }

    [Fact]
    public async Task UtilityPriceService_NonIntegerPriceOrOverLimit_ThrowsValidationException()
    {
        var clock = new FakeDateTimeProvider();
        var owner = new FakeCurrentUserService { UserId = Guid.NewGuid(), Role = UserRole.Owner };
        await using var db = CreateDb(nameof(UtilityPriceService_NonIntegerPriceOrOverLimit_ThrowsValidationException), clock, owner);
        var (priceService, _) = CreateServices(db, owner, clock);

        await Assert.ThrowsAsync<ValidationException>(() =>
            priceService.UpdatePricesAsync(new UpdateUtilityPricesRequestDto
            {
                ElectricityUnitPrice = 3500.5m,
                WaterUnitPricePerPerson = 100000m,
                InternetUnitPricePerPerson = 50000m,
                WasteUnitPricePerRoom = 20000m,
                ParkingUnitPricePerVehicle = 100000m
            }));

        await Assert.ThrowsAsync<ValidationException>(() =>
            priceService.UpdatePricesAsync(new UpdateUtilityPricesRequestDto
            {
                ElectricityUnitPrice = 15_000_000m,
                WaterUnitPricePerPerson = 100000m,
                InternetUnitPricePerPerson = 50000m,
                WasteUnitPricePerRoom = 20000m,
                ParkingUnitPricePerVehicle = 100000m
            }));
    }
}
