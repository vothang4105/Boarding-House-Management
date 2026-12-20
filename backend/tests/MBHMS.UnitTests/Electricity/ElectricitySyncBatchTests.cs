using MBHMS.Application.Common.Interfaces;
using MBHMS.Application.Features.ElectricityReadings.DTOs;
using MBHMS.Application.Features.ElectricityReadings.Validators;
using MBHMS.Domain.Common;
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

public class ElectricitySyncBatchTests
{
    private sealed class FakeDateTimeProvider : IDateTimeProvider
    {
        public DateTimeOffset Current { get; set; } = new(2026, 12, 26, 10, 0, 0, TimeSpan.FromHours(7));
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

    private static ElectricityReadingService CreateService(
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
        return new ElectricityReadingService(
            db,
            currentUser,
            clock,
            new StubStorageService(),
            config,
            priceService,
            new UpsertElectricityReadingRequestValidator(),
            new SyncElectricityReadingsBatchRequestValidator());
    }

    private sealed record SeedData(
        Guid OwnerId,
        Guid ManagerAId,
        Guid BuildingAId,
        Guid BuildingBId,
        Guid RoomA101,
        Guid RoomA102WithHistory,
        Guid RoomA103,
        Guid RoomB201,
        Guid ContractA103);

    private static async Task<SeedData> SeedAsync(AppDbContext db)
    {
        var ownerId = Guid.NewGuid();
        var managerAId = Guid.NewGuid();

        var buildingA = new Building { Id = Guid.NewGuid(), Name = "Dãy A", Address = "12 Đường 6", TotalRooms = 10, ManagerId = managerAId };
        var buildingB = new Building { Id = Guid.NewGuid(), Name = "Dãy B", Address = "34 Đường 8", TotalRooms = 10, ManagerId = ownerId };

        var roomA101 = new Room { Id = Guid.NewGuid(), BuildingId = buildingA.Id, RoomNumber = "A101", RoomType = RoomType.Single, AreaSquareMeters = 18, BasePrice = 2200000m, MaxOccupants = 1, Status = RoomStatus.Occupied };
        var roomA102 = new Room { Id = Guid.NewGuid(), BuildingId = buildingA.Id, RoomNumber = "A102", RoomType = RoomType.Double, AreaSquareMeters = 24, BasePrice = 3000000m, MaxOccupants = 2, Status = RoomStatus.Occupied };
        var roomA103 = new Room { Id = Guid.NewGuid(), BuildingId = buildingA.Id, RoomNumber = "A103", RoomType = RoomType.Single, AreaSquareMeters = 18, BasePrice = 2200000m, MaxOccupants = 1, Status = RoomStatus.Occupied };
        var roomB201 = new Room { Id = Guid.NewGuid(), BuildingId = buildingB.Id, RoomNumber = "B201", RoomType = RoomType.Double, AreaSquareMeters = 25, BasePrice = 3500000m, MaxOccupants = 2, Status = RoomStatus.Occupied };

        var tenant = new Tenant { Id = Guid.NewGuid(), FullName = "Nguyễn Văn An", IdentityNumber = "079201001122", PhoneNumber = "0901112233" };
        var contractA103 = new Contract
        {
            Id = Guid.NewGuid(),
            ContractCode = "HD-A103-202601",
            RoomId = roomA103.Id,
            RepresentativeTenantId = tenant.Id,
            StartDate = new DateOnly(2026, 1, 1),
            EndDate = new DateOnly(2027, 1, 1),
            MonthlyRent = 2200000m,
            DepositAmount = 2200000m,
            Status = ContractStatus.Active
        };

        // Lịch sử 3 tháng của A102: TB = 100 kWh, NewIndex cuối = 1300
        var history = new[]
        {
            new ElectricityReading { Id = Guid.NewGuid(), RoomId = roomA102.Id, BillingMonth = "2026-09", OldIndex = 1000, NewIndex = 1100, UsageKwh = 100, ClientSyncId = Guid.NewGuid(), RecordedByUserId = managerAId, RecordedAt = DateTimeOffset.UtcNow, CreatedAt = DateTimeOffset.UtcNow },
            new ElectricityReading { Id = Guid.NewGuid(), RoomId = roomA102.Id, BillingMonth = "2026-10", OldIndex = 1100, NewIndex = 1200, UsageKwh = 100, ClientSyncId = Guid.NewGuid(), RecordedByUserId = managerAId, RecordedAt = DateTimeOffset.UtcNow, CreatedAt = DateTimeOffset.UtcNow },
            new ElectricityReading { Id = Guid.NewGuid(), RoomId = roomA102.Id, BillingMonth = "2026-11", OldIndex = 1200, NewIndex = 1300, UsageKwh = 100, ClientSyncId = Guid.NewGuid(), RecordedByUserId = managerAId, RecordedAt = DateTimeOffset.UtcNow, CreatedAt = DateTimeOffset.UtcNow }
        };

        db.Buildings.AddRange(buildingA, buildingB);
        db.Rooms.AddRange(roomA101, roomA102, roomA103, roomB201);
        db.Tenants.Add(tenant);
        db.Contracts.Add(contractA103);
        db.ElectricityReadings.AddRange(history);
        await db.SaveChangesAsync();

        return new SeedData(ownerId, managerAId, buildingA.Id, buildingB.Id, roomA101.Id, roomA102.Id, roomA103.Id, roomB201.Id, contractA103.Id);
    }

    [Fact]
    public async Task SyncBatchAsync_ThreeValidReadings_SyncsAllAndPersistsToDatabase()
    {
        var clock = new FakeDateTimeProvider();
        var owner = new FakeCurrentUserService { UserId = Guid.NewGuid(), Role = UserRole.Owner };
        await using var db = CreateDb(nameof(SyncBatchAsync_ThreeValidReadings_SyncsAllAndPersistsToDatabase), clock, owner);
        var seed = await SeedAsync(db);
        var service = CreateService(db, owner, clock);

        var id1 = Guid.NewGuid();
        var id2 = Guid.NewGuid();
        var id3 = Guid.NewGuid();

        var result = await service.SyncBatchAsync(new SyncElectricityReadingsBatchRequestDto
        {
            Readings = new List<SyncElectricityReadingItemDto>
            {
                new() { ClientSyncId = id1, RoomId = seed.RoomA101, BillingMonth = "2026-12", OldIndexOverride = 500, NewIndex = 580 },
                new() { ClientSyncId = id2, RoomId = seed.RoomA102WithHistory, BillingMonth = "2026-12", NewIndex = 1410 },
                new() { ClientSyncId = id3, RoomId = seed.RoomA103, BillingMonth = "2026-12", NewIndex = 95 }
            }
        });

        Assert.Equal(3, result.TotalReceived);
        Assert.Equal(3, result.SyncedCount);
        Assert.Equal(3, result.SyncedIds.Count);
        Assert.Empty(result.AlreadySyncedIds);
        Assert.Empty(result.FailedItems);
        Assert.Empty(result.AbnormalAlerts);

        var decReadings = await db.ElectricityReadings.IgnoreQueryFilters()
            .Where(r => r.BillingMonth == "2026-12")
            .ToListAsync();
        Assert.Equal(3, decReadings.Count);
    }

    [Fact]
    public async Task SyncBatchAsync_ResendingSameClientSyncIds_IsIdempotentAndReturnsAlreadySynced()
    {
        var clock = new FakeDateTimeProvider();
        var owner = new FakeCurrentUserService { UserId = Guid.NewGuid(), Role = UserRole.Owner };
        await using var db = CreateDb(nameof(SyncBatchAsync_ResendingSameClientSyncIds_IsIdempotentAndReturnsAlreadySynced), clock, owner);
        var seed = await SeedAsync(db);
        var service = CreateService(db, owner, clock);

        var id1 = Guid.NewGuid();
        var id2 = Guid.NewGuid();
        var batch = new SyncElectricityReadingsBatchRequestDto
        {
            Readings = new List<SyncElectricityReadingItemDto>
            {
                new() { ClientSyncId = id1, RoomId = seed.RoomA101, BillingMonth = "2026-12", NewIndex = 70 },
                new() { ClientSyncId = id2, RoomId = seed.RoomA103, BillingMonth = "2026-12", NewIndex = 90 }
            }
        };

        var first = await service.SyncBatchAsync(batch);
        Assert.Equal(2, first.SyncedCount);

        // Gửi lại nguyên lô khi mạng chập chờn (NFR-09) -> không tạo bản ghi trùng
        var second = await service.SyncBatchAsync(batch);
        Assert.Equal(2, second.TotalReceived);
        Assert.Equal(0, second.SyncedCount);
        Assert.Empty(second.SyncedIds);
        Assert.Equal(2, second.AlreadySyncedIds.Count);
        Assert.Contains(id1, second.AlreadySyncedIds);
        Assert.Contains(id2, second.AlreadySyncedIds);

        var countInDb = await db.ElectricityReadings.IgnoreQueryFilters()
            .CountAsync(r => r.BillingMonth == "2026-12");
        Assert.Equal(2, countInDb);
    }

    [Fact]
    public async Task SyncBatchAsync_DuplicateClientSyncIdInsideSamePayload_WritesOnceAndSkipsDuplicate()
    {
        var clock = new FakeDateTimeProvider();
        var owner = new FakeCurrentUserService { UserId = Guid.NewGuid(), Role = UserRole.Owner };
        await using var db = CreateDb(nameof(SyncBatchAsync_DuplicateClientSyncIdInsideSamePayload_WritesOnceAndSkipsDuplicate), clock, owner);
        var seed = await SeedAsync(db);
        var service = CreateService(db, owner, clock);

        var dupId = Guid.NewGuid();
        var result = await service.SyncBatchAsync(new SyncElectricityReadingsBatchRequestDto
        {
            Readings = new List<SyncElectricityReadingItemDto>
            {
                new() { ClientSyncId = dupId, RoomId = seed.RoomA101, BillingMonth = "2026-12", NewIndex = 80 },
                new() { ClientSyncId = dupId, RoomId = seed.RoomA101, BillingMonth = "2026-12", NewIndex = 80 }
            }
        });

        Assert.Equal(1, result.SyncedCount);
        Assert.Single(result.SyncedIds, dupId);
        Assert.Single(result.AlreadySyncedIds, dupId);
    }

    [Fact]
    public async Task SyncBatchAsync_MixedValidDuplicateAndBR01Invalid_IsolatesFailureAndSyncsValid()
    {
        var clock = new FakeDateTimeProvider();
        var owner = new FakeCurrentUserService { UserId = Guid.NewGuid(), Role = UserRole.Owner };
        await using var db = CreateDb(nameof(SyncBatchAsync_MixedValidDuplicateAndBR01Invalid_IsolatesFailureAndSyncsValid), clock, owner);
        var seed = await SeedAsync(db);
        var service = CreateService(db, owner, clock);

        var alreadySyncedId = Guid.NewGuid();
        await service.SyncBatchAsync(new SyncElectricityReadingsBatchRequestDto
        {
            Readings = new List<SyncElectricityReadingItemDto>
            {
                new() { ClientSyncId = alreadySyncedId, RoomId = seed.RoomA103, BillingMonth = "2026-12", NewIndex = 60 }
            }
        });

        var validId = Guid.NewGuid();
        var invalidBR01Id = Guid.NewGuid();

        var result = await service.SyncBatchAsync(new SyncElectricityReadingsBatchRequestDto
        {
            Readings = new List<SyncElectricityReadingItemDto>
            {
                new() { ClientSyncId = validId, RoomId = seed.RoomA101, BillingMonth = "2026-12", NewIndex = 110 },
                new() { ClientSyncId = alreadySyncedId, RoomId = seed.RoomA103, BillingMonth = "2026-12", NewIndex = 60 },
                new() { ClientSyncId = invalidBR01Id, RoomId = seed.RoomA102WithHistory, BillingMonth = "2026-12", NewIndex = 1250 } // < 1300 (BR-01)
            }
        });

        Assert.Equal(3, result.TotalReceived);
        Assert.Equal(1, result.SyncedCount);
        Assert.Single(result.SyncedIds, validId);
        Assert.Single(result.AlreadySyncedIds, alreadySyncedId);
        var failed = Assert.Single(result.FailedItems);
        Assert.Equal(invalidBR01Id, failed.ClientSyncId);
        Assert.Equal("BR-01", failed.ErrorCode);
    }

    [Fact]
    public async Task SyncBatchAsync_RoomLockedBySentInvoice_FailsOnlyLockedItemAndSyncsOthers()
    {
        var clock = new FakeDateTimeProvider();
        var owner = new FakeCurrentUserService { UserId = Guid.NewGuid(), Role = UserRole.Owner };
        await using var db = CreateDb(nameof(SyncBatchAsync_RoomLockedBySentInvoice_FailsOnlyLockedItemAndSyncsOthers), clock, owner);
        var seed = await SeedAsync(db);
        var service = CreateService(db, owner, clock);

        db.Invoices.Add(new Invoice
        {
            Id = Guid.NewGuid(),
            InvoiceCode = "HD202612A103",
            ContractId = seed.ContractA103,
            RoomId = seed.RoomA103,
            BillingMonth = "2026-12",
            Status = InvoiceStatus.Sent,
            DueDate = new DateOnly(2027, 1, 5)
        });
        await db.SaveChangesAsync();

        var lockedId = Guid.NewGuid();
        var okId = Guid.NewGuid();

        var result = await service.SyncBatchAsync(new SyncElectricityReadingsBatchRequestDto
        {
            Readings = new List<SyncElectricityReadingItemDto>
            {
                new() { ClientSyncId = lockedId, RoomId = seed.RoomA103, BillingMonth = "2026-12", NewIndex = 100 },
                new() { ClientSyncId = okId, RoomId = seed.RoomA101, BillingMonth = "2026-12", NewIndex = 75 }
            }
        });

        Assert.Equal(1, result.SyncedCount);
        Assert.Single(result.SyncedIds, okId);
        var failed = Assert.Single(result.FailedItems);
        Assert.Equal(lockedId, failed.ClientSyncId);
        Assert.Equal("FR-15", failed.ErrorCode);
    }

    [Fact]
    public async Task SyncBatchAsync_AbnormalSpikeOver200Percent_ReturnsAbnormalAlert()
    {
        var clock = new FakeDateTimeProvider();
        var owner = new FakeCurrentUserService { UserId = Guid.NewGuid(), Role = UserRole.Owner };
        await using var db = CreateDb(nameof(SyncBatchAsync_AbnormalSpikeOver200Percent_ReturnsAbnormalAlert), clock, owner);
        var seed = await SeedAsync(db);
        var service = CreateService(db, owner, clock);

        var result = await service.SyncBatchAsync(new SyncElectricityReadingsBatchRequestDto
        {
            Readings = new List<SyncElectricityReadingItemDto>
            {
                new() { ClientSyncId = Guid.NewGuid(), RoomId = seed.RoomA102WithHistory, BillingMonth = "2026-12", NewIndex = 1540 } // 240 kWh = 240% TB 100
            }
        });

        Assert.Equal(1, result.SyncedCount);
        var alert = Assert.Single(result.AbnormalAlerts);
        Assert.Equal(seed.RoomA102WithHistory, alert.RoomId);
        Assert.Equal(240, alert.UsageKwh);
        Assert.Equal(100m, alert.AvgLast3MonthsKwh);
        Assert.Equal(240m, alert.AbnormalPercentage);
    }

    [Fact]
    public async Task SyncBatchAsync_ConsecutiveMonthsForSameRoomInSingleBatch_ChainsOldIndexCorrectly()
    {
        var clock = new FakeDateTimeProvider();
        var owner = new FakeCurrentUserService { UserId = Guid.NewGuid(), Role = UserRole.Owner };
        await using var db = CreateDb(nameof(SyncBatchAsync_ConsecutiveMonthsForSameRoomInSingleBatch_ChainsOldIndexCorrectly), clock, owner);
        var seed = await SeedAsync(db);
        var service = CreateService(db, owner, clock);

        // Truyền ngược thứ tự tháng (2026-12 trước, 2026-11 sau) -> Service tự sắp xếp 2026-11 trước rồi 2026-12 kế thừa
        var result = await service.SyncBatchAsync(new SyncElectricityReadingsBatchRequestDto
        {
            Readings = new List<SyncElectricityReadingItemDto>
            {
                new() { ClientSyncId = Guid.NewGuid(), RoomId = seed.RoomA101, BillingMonth = "2026-12", NewIndex = 310 },
                new() { ClientSyncId = Guid.NewGuid(), RoomId = seed.RoomA101, BillingMonth = "2026-11", OldIndexOverride = 100, NewIndex = 200 }
            }
        });

        Assert.Equal(2, result.SyncedCount);
        var dec = await db.ElectricityReadings.IgnoreQueryFilters()
            .FirstAsync(r => r.RoomId == seed.RoomA101 && r.BillingMonth == "2026-12");
        Assert.Equal(200, dec.OldIndex);
        Assert.Equal(110, dec.UsageKwh);
    }

    [Fact]
    public async Task SyncBatchAsync_EmptyOrOver100Items_ThrowsValidationException()
    {
        var clock = new FakeDateTimeProvider();
        var owner = new FakeCurrentUserService { UserId = Guid.NewGuid(), Role = UserRole.Owner };
        await using var db = CreateDb(nameof(SyncBatchAsync_EmptyOrOver100Items_ThrowsValidationException), clock, owner);
        var seed = await SeedAsync(db);
        var service = CreateService(db, owner, clock);

        await Assert.ThrowsAsync<ValidationException>(() =>
            service.SyncBatchAsync(new SyncElectricityReadingsBatchRequestDto { Readings = new() }));

        var overLimit = Enumerable.Range(1, 101).Select(i => new SyncElectricityReadingItemDto
        {
            ClientSyncId = Guid.NewGuid(),
            RoomId = seed.RoomA101,
            BillingMonth = "2026-12",
            NewIndex = i
        }).ToList();

        await Assert.ThrowsAsync<ValidationException>(() =>
            service.SyncBatchAsync(new SyncElectricityReadingsBatchRequestDto { Readings = overLimit }));
    }

    [Fact]
    public async Task SyncBatchAsync_ManagerIncludesBuildingBRoom_ThrowsForbiddenForEntireBatch_BR14()
    {
        var clock = new FakeDateTimeProvider();
        var seedUser = new FakeCurrentUserService { UserId = Guid.NewGuid(), Role = UserRole.Owner };
        await using var db = CreateDb(nameof(SyncBatchAsync_ManagerIncludesBuildingBRoom_ThrowsForbiddenForEntireBatch_BR14), clock, seedUser);
        var seed = await SeedAsync(db);

        var managerA = new FakeCurrentUserService
        {
            UserId = seed.ManagerAId,
            Role = UserRole.Manager,
            AssignedBuildingIds = new[] { seed.BuildingAId }
        };
        var service = CreateService(db, managerA, clock);

        await Assert.ThrowsAsync<ForbiddenAccessException>(() =>
            service.SyncBatchAsync(new SyncElectricityReadingsBatchRequestDto
            {
                Readings = new List<SyncElectricityReadingItemDto>
                {
                    new() { ClientSyncId = Guid.NewGuid(), RoomId = seed.RoomA101, BillingMonth = "2026-12", NewIndex = 80 },
                    new() { ClientSyncId = Guid.NewGuid(), RoomId = seed.RoomB201, BillingMonth = "2026-12", NewIndex = 90 }
                }
            }));

        // Đảm bảo không có bản ghi nào của tháng 2026-12 bị ghi lẻ tẻ
        Assert.Equal(0, await db.ElectricityReadings.IgnoreQueryFilters().CountAsync(r => r.BillingMonth == "2026-12"));
    }

    [Fact]
    public async Task SyncBatchAsync_TenantRole_ThrowsForbidden_NFR05()
    {
        var clock = new FakeDateTimeProvider();
        var seedUser = new FakeCurrentUserService { UserId = Guid.NewGuid(), Role = UserRole.Owner };
        await using var db = CreateDb(nameof(SyncBatchAsync_TenantRole_ThrowsForbidden_NFR05), clock, seedUser);
        var seed = await SeedAsync(db);

        var tenant = new FakeCurrentUserService { UserId = Guid.NewGuid(), Role = UserRole.Tenant };
        var service = CreateService(db, tenant, clock);

        await Assert.ThrowsAsync<ForbiddenAccessException>(() =>
            service.SyncBatchAsync(new SyncElectricityReadingsBatchRequestDto
            {
                Readings = new List<SyncElectricityReadingItemDto>
                {
                    new() { ClientSyncId = Guid.NewGuid(), RoomId = seed.RoomA101, BillingMonth = "2026-12", NewIndex = 80 }
                }
            }));
    }
}
