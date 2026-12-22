using MBHMS.Application.Common.Interfaces;
using MBHMS.Application.Features.ElectricityReadings.DTOs;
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

public class ElectricityReadingTests
{
    private sealed class FakeDateTimeProvider : IDateTimeProvider
    {
        public DateTimeOffset Current { get; set; } = new(2026, 12, 25, 10, 0, 0, TimeSpan.FromHours(7));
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

    private sealed class FakeStorageService : IStorageService
    {
        public List<(string Bucket, string Key, string ContentType)> UploadedPrivate { get; } = new();
        public List<(string Bucket, string Key)> Deleted { get; } = new();

        public Task<string> UploadPublicFileAsync(string bucketName, string fileName, Stream content, string contentType, CancellationToken cancellationToken = default)
            => Task.FromResult(fileName);

        public Task<string> UploadPrivateFileAsync(string bucketName, string fileName, Stream content, string contentType, CancellationToken cancellationToken = default)
        {
            UploadedPrivate.Add((bucketName, fileName, contentType));
            return Task.FromResult(fileName);
        }

        public Task<string> GetSignedUrlAsync(string bucketName, string fileName, int expirySeconds = 900, CancellationToken cancellationToken = default)
            => Task.FromResult($"https://demo.supabase.co/storage/v1/object/sign/{bucketName}/{fileName}?exp={expirySeconds}");

        public Task DeleteFileAsync(string bucketName, string fileName, CancellationToken cancellationToken = default)
        {
            Deleted.Add((bucketName, fileName));
            return Task.CompletedTask;
        }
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
        IDateTimeProvider clock,
        IStorageService storage)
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
            storage,
            config,
            priceService,
            new UpsertElectricityReadingRequestValidator(),
            new SyncElectricityReadingsBatchRequestValidator());
    }

    private static MeterPhotoUploadItem MakePhoto(string fileName = "cong-to.jpg", string contentType = "image/jpeg", long length = 4096)
    {
        return new MeterPhotoUploadItem
        {
            FileName = fileName,
            ContentType = contentType,
            Length = length,
            Content = new MemoryStream(new byte[Math.Min(length, 64)])
        };
    }

    private sealed record SeedData(
        Guid OwnerId,
        Guid ManagerAId,
        Guid Tenant1UserId,
        Guid Tenant2UserId,
        Guid BuildingAId,
        Guid BuildingBId,
        Guid RoomA101,
        Guid RoomA102WithHistory,
        Guid RoomB201,
        Guid ContractA101);

    private static async Task<SeedData> SeedAsync(AppDbContext db)
    {
        var ownerId = Guid.NewGuid();
        var managerAId = Guid.NewGuid();
        var tenant1UserId = Guid.NewGuid();
        var tenant2UserId = Guid.NewGuid();

        var buildingA = new Building
        {
            Id = Guid.NewGuid(),
            Name = "Dãy A - Lan Anh",
            Address = "12 Đường 6, Thủ Đức",
            TotalRooms = 10,
            ManagerId = managerAId
        };
        var buildingB = new Building
        {
            Id = Guid.NewGuid(),
            Name = "Dãy B - Thảo Nguyên",
            Address = "34 Đường 8, Thủ Đức",
            TotalRooms = 10,
            ManagerId = ownerId
        };

        var roomA101 = new Room
        {
            Id = Guid.NewGuid(),
            BuildingId = buildingA.Id,
            RoomNumber = "A101",
            RoomType = RoomType.Single,
            AreaSquareMeters = 18,
            BasePrice = 2200000m,
            MaxOccupants = 1,
            Status = RoomStatus.Occupied
        };
        var roomA102 = new Room
        {
            Id = Guid.NewGuid(),
            BuildingId = buildingA.Id,
            RoomNumber = "A102",
            RoomType = RoomType.Double,
            AreaSquareMeters = 24,
            BasePrice = 3000000m,
            MaxOccupants = 2,
            Status = RoomStatus.Occupied
        };
        var roomB201 = new Room
        {
            Id = Guid.NewGuid(),
            BuildingId = buildingB.Id,
            RoomNumber = "B201",
            RoomType = RoomType.Double,
            AreaSquareMeters = 25,
            BasePrice = 3500000m,
            MaxOccupants = 2,
            Status = RoomStatus.Occupied
        };

        var tenant1 = new Tenant
        {
            Id = Guid.NewGuid(),
            UserId = tenant1UserId,
            FullName = "Nguyễn Văn An",
            IdentityNumber = "079201001122",
            PhoneNumber = "0901112233",
            Email = "an@mbhms.vn"
        };
        var tenant2 = new Tenant
        {
            Id = Guid.NewGuid(),
            UserId = tenant2UserId,
            FullName = "Trần Thị Bình",
            IdentityNumber = "079201004455",
            PhoneNumber = "0904445566",
            Email = "binh@mbhms.vn"
        };

        var contractA101 = new Contract
        {
            Id = Guid.NewGuid(),
            ContractCode = "HD-A101-202601",
            RoomId = roomA101.Id,
            RepresentativeTenantId = tenant1.Id,
            StartDate = new DateOnly(2026, 1, 1),
            EndDate = new DateOnly(2027, 1, 1),
            MonthlyRent = 2200000m,
            DepositAmount = 2200000m,
            Status = ContractStatus.Active
        };
        var contractA102 = new Contract
        {
            Id = Guid.NewGuid(),
            ContractCode = "HD-A102-202601",
            RoomId = roomA102.Id,
            RepresentativeTenantId = tenant2.Id,
            StartDate = new DateOnly(2026, 1, 1),
            EndDate = new DateOnly(2027, 1, 1),
            MonthlyRent = 3000000m,
            DepositAmount = 3000000m,
            Status = ContractStatus.Active
        };

        // Lịch sử 3 tháng cho phòng A102: 2026-09 (90 kWh), 2026-10 (100 kWh), 2026-11 (110 kWh) -> TB 3 tháng = 100 kWh, NewIndex cuối = 1300
        var historyReadings = new[]
        {
            new ElectricityReading
            {
                Id = Guid.NewGuid(),
                RoomId = roomA102.Id,
                BillingMonth = "2026-09",
                OldIndex = 1000,
                NewIndex = 1090,
                UsageKwh = 90,
                ClientSyncId = Guid.NewGuid(),
                RecordedByUserId = managerAId,
                RecordedAt = new DateTimeOffset(2026, 9, 27, 15, 0, 0, TimeSpan.FromHours(7)),
                CreatedAt = new DateTimeOffset(2026, 9, 27, 15, 0, 0, TimeSpan.FromHours(7))
            },
            new ElectricityReading
            {
                Id = Guid.NewGuid(),
                RoomId = roomA102.Id,
                BillingMonth = "2026-10",
                OldIndex = 1090,
                NewIndex = 1190,
                UsageKwh = 100,
                ClientSyncId = Guid.NewGuid(),
                RecordedByUserId = managerAId,
                RecordedAt = new DateTimeOffset(2026, 10, 27, 15, 0, 0, TimeSpan.FromHours(7)),
                CreatedAt = new DateTimeOffset(2026, 10, 27, 15, 0, 0, TimeSpan.FromHours(7))
            },
            new ElectricityReading
            {
                Id = Guid.NewGuid(),
                RoomId = roomA102.Id,
                BillingMonth = "2026-11",
                OldIndex = 1190,
                NewIndex = 1300,
                UsageKwh = 110,
                ClientSyncId = Guid.NewGuid(),
                RecordedByUserId = managerAId,
                RecordedAt = new DateTimeOffset(2026, 11, 27, 15, 0, 0, TimeSpan.FromHours(7)),
                CreatedAt = new DateTimeOffset(2026, 11, 27, 15, 0, 0, TimeSpan.FromHours(7))
            }
        };

        db.Buildings.AddRange(buildingA, buildingB);
        db.Rooms.AddRange(roomA101, roomA102, roomB201);
        db.Tenants.AddRange(tenant1, tenant2);
        db.Contracts.AddRange(contractA101, contractA102);
        db.ElectricityReadings.AddRange(historyReadings);
        await db.SaveChangesAsync();

        return new SeedData(
            ownerId,
            managerAId,
            tenant1UserId,
            tenant2UserId,
            buildingA.Id,
            buildingB.Id,
            roomA101.Id,
            roomA102.Id,
            roomB201.Id,
            contractA101.Id);
    }

    [Fact]
    public async Task UpsertReadingAsync_FirstMonthWithOverride_CalculatesKwhAndAmountCorrectly()
    {
        var clock = new FakeDateTimeProvider();
        var owner = new FakeCurrentUserService { UserId = Guid.NewGuid(), Role = UserRole.Owner };
        await using var db = CreateDb(nameof(UpsertReadingAsync_FirstMonthWithOverride_CalculatesKwhAndAmountCorrectly), clock, owner);
        var seed = await SeedAsync(db);
        var service = CreateService(db, owner, clock, new FakeStorageService());

        var result = await service.UpsertReadingAsync(new UpsertElectricityReadingRequestDto
        {
            RoomId = seed.RoomA101,
            BillingMonth = "2026-12",
            OldIndexOverride = 1200,
            NewIndex = 1285
        });

        Assert.Equal(1200, result.OldIndex);
        Assert.Equal(1285, result.NewIndex);
        Assert.Equal(85, result.UsageKwh);
        Assert.Equal(85 * BusinessRulesConstants.ElectricityUnitPrice, result.EstimatedAmount);
        Assert.False(result.IsAbnormal);
        Assert.Null(result.AbnormalWarningMessage);
    }

    [Fact]
    public async Task UpsertReadingAsync_InheritsOldIndexFromPreviousMonthAutomatically()
    {
        var clock = new FakeDateTimeProvider();
        var owner = new FakeCurrentUserService { UserId = Guid.NewGuid(), Role = UserRole.Owner };
        await using var db = CreateDb(nameof(UpsertReadingAsync_InheritsOldIndexFromPreviousMonthAutomatically), clock, owner);
        var seed = await SeedAsync(db);
        var service = CreateService(db, owner, clock, new FakeStorageService());

        // Phòng A102 có tháng 2026-11 kết thúc tại 1300 -> tự kế thừa OldIndex = 1300 (bỏ qua override)
        var result = await service.UpsertReadingAsync(new UpsertElectricityReadingRequestDto
        {
            RoomId = seed.RoomA102WithHistory,
            BillingMonth = "2026-12",
            OldIndexOverride = 500,
            NewIndex = 1420
        });

        Assert.Equal(1300, result.OldIndex);
        Assert.Equal(120, result.UsageKwh);
        Assert.Equal(420000m, result.EstimatedAmount);
        Assert.False(result.IsAbnormal);
        Assert.Equal(120m, result.AbnormalPercentage);
    }

    [Fact]
    public async Task UpsertReadingAsync_NewIndexLessThanOldIndex_ThrowsBR01BusinessRuleException()
    {
        var clock = new FakeDateTimeProvider();
        var owner = new FakeCurrentUserService { UserId = Guid.NewGuid(), Role = UserRole.Owner };
        await using var db = CreateDb(nameof(UpsertReadingAsync_NewIndexLessThanOldIndex_ThrowsBR01BusinessRuleException), clock, owner);
        var seed = await SeedAsync(db);
        var service = CreateService(db, owner, clock, new FakeStorageService());

        var ex = await Assert.ThrowsAsync<BusinessRuleException>(() =>
            service.UpsertReadingAsync(new UpsertElectricityReadingRequestDto
            {
                RoomId = seed.RoomA102WithHistory,
                BillingMonth = "2026-12",
                NewIndex = 1299 // < 1300
            }));

        Assert.Equal("BR-01", ex.RuleCode);
    }

    [Fact]
    public async Task UpsertReadingAsync_Exceeds200PercentOf3MonthAvg_FlagsIsAbnormalTrue()
    {
        var clock = new FakeDateTimeProvider();
        var owner = new FakeCurrentUserService { UserId = Guid.NewGuid(), Role = UserRole.Owner };
        await using var db = CreateDb(nameof(UpsertReadingAsync_Exceeds200PercentOf3MonthAvg_FlagsIsAbnormalTrue), clock, owner);
        var seed = await SeedAsync(db);
        var service = CreateService(db, owner, clock, new FakeStorageService());

        // TB 3 tháng A102 = 100 kWh -> 201 kWh là 201% (> 200%) -> BẤT THƯỜNG
        var result = await service.UpsertReadingAsync(new UpsertElectricityReadingRequestDto
        {
            RoomId = seed.RoomA102WithHistory,
            BillingMonth = "2026-12",
            NewIndex = 1501
        });

        Assert.Equal(201, result.UsageKwh);
        Assert.True(result.IsAbnormal);
        Assert.Equal(201m, result.AbnormalPercentage);
        Assert.NotNull(result.AbnormalWarningMessage);
        Assert.Contains("201%", result.AbnormalWarningMessage);
    }

    [Fact]
    public async Task UpsertReadingAsync_Exactly200PercentOf3MonthAvg_IsNotAbnormal()
    {
        var clock = new FakeDateTimeProvider();
        var owner = new FakeCurrentUserService { UserId = Guid.NewGuid(), Role = UserRole.Owner };
        await using var db = CreateDb(nameof(UpsertReadingAsync_Exactly200PercentOf3MonthAvg_IsNotAbnormal), clock, owner);
        var seed = await SeedAsync(db);
        var service = CreateService(db, owner, clock, new FakeStorageService());

        // Đúng biên 200 kWh = 200% (FR-17 yêu cầu vượt > 200%)
        var result = await service.UpsertReadingAsync(new UpsertElectricityReadingRequestDto
        {
            RoomId = seed.RoomA102WithHistory,
            BillingMonth = "2026-12",
            NewIndex = 1500
        });

        Assert.Equal(200, result.UsageKwh);
        Assert.False(result.IsAbnormal);
        Assert.Equal(200m, result.AbnormalPercentage);
        Assert.Null(result.AbnormalWarningMessage);
    }

    [Fact]
    public async Task UpsertReadingAsync_SameMonthUpdateAllowedWhenDraftInvoice_BlockedWhenSentOrPaid()
    {
        var clock = new FakeDateTimeProvider();
        var owner = new FakeCurrentUserService { UserId = Guid.NewGuid(), Role = UserRole.Owner };
        await using var db = CreateDb(nameof(UpsertReadingAsync_SameMonthUpdateAllowedWhenDraftInvoice_BlockedWhenSentOrPaid), clock, owner);
        var seed = await SeedAsync(db);
        var service = CreateService(db, owner, clock, new FakeStorageService());

        // Có hóa đơn DRAFT -> vẫn được ghi và cập nhật đè
        var invoice = new Invoice
        {
            Id = Guid.NewGuid(),
            InvoiceCode = "HD202612A101",
            ContractId = seed.ContractA101,
            RoomId = seed.RoomA101,
            BillingMonth = "2026-12",
            Status = InvoiceStatus.Draft,
            DueDate = new DateOnly(2027, 1, 5)
        };
        db.Invoices.Add(invoice);
        await db.SaveChangesAsync();

        var first = await service.UpsertReadingAsync(new UpsertElectricityReadingRequestDto
        {
            RoomId = seed.RoomA101,
            BillingMonth = "2026-12",
            NewIndex = 100
        });
        var updated = await service.UpsertReadingAsync(new UpsertElectricityReadingRequestDto
        {
            RoomId = seed.RoomA101,
            BillingMonth = "2026-12",
            NewIndex = 120
        });
        Assert.Equal(first.Id, updated.Id);
        Assert.Equal(120, updated.UsageKwh);

        // Chuyển hóa đơn sang SENT -> chặn chỉnh sửa chỉ số điện
        invoice.Status = InvoiceStatus.Sent;
        await db.SaveChangesAsync();

        var ex = await Assert.ThrowsAsync<BusinessRuleException>(() =>
            service.UpsertReadingAsync(new UpsertElectricityReadingRequestDto
            {
                RoomId = seed.RoomA101,
                BillingMonth = "2026-12",
                NewIndex = 130
            }));
        Assert.Equal("FR-15", ex.RuleCode);
    }

    [Fact]
    public async Task UpsertReadingAsync_WithMeterPhoto_UploadsToPrivateBucketDeletesOldAndReturnsSignedUrl()
    {
        var clock = new FakeDateTimeProvider();
        var owner = new FakeCurrentUserService { UserId = Guid.NewGuid(), Role = UserRole.Owner };
        var storage = new FakeStorageService();
        await using var db = CreateDb(nameof(UpsertReadingAsync_WithMeterPhoto_UploadsToPrivateBucketDeletesOldAndReturnsSignedUrl), clock, owner);
        var seed = await SeedAsync(db);
        var service = CreateService(db, owner, clock, storage);

        var first = await service.UpsertReadingAsync(
            new UpsertElectricityReadingRequestDto { RoomId = seed.RoomA101, BillingMonth = "2026-12", NewIndex = 80 },
            MakePhoto("meter1.jpg", "image/jpeg", 2048));

        Assert.True(first.HasMeterPhoto);
        Assert.Single(storage.UploadedPrivate);
        Assert.Equal("private-documents", storage.UploadedPrivate[0].Bucket);
        var firstKey = storage.UploadedPrivate[0].Key;

        // Cập nhật ảnh mới -> xóa ảnh cũ
        await service.UpsertReadingAsync(
            new UpsertElectricityReadingRequestDto { RoomId = seed.RoomA101, BillingMonth = "2026-12", NewIndex = 90 },
            MakePhoto("meter2.png", "image/png", 4096));
        Assert.Contains(storage.Deleted, d => d.Key == firstKey);

        var signed = await service.GetMeterPhotoSignedUrlAsync(first.Id);
        Assert.Equal(BusinessRulesConstants.DefaultSignedUrlExpirySeconds, signed.ExpiresInSeconds);
        Assert.Contains("private-documents", signed.SignedPhotoUrl);
    }

    [Fact]
    public async Task UpsertReadingAsync_InvalidPhotoTypeOrOver5MB_ThrowsBusinessRuleException()
    {
        var clock = new FakeDateTimeProvider();
        var owner = new FakeCurrentUserService { UserId = Guid.NewGuid(), Role = UserRole.Owner };
        await using var db = CreateDb(nameof(UpsertReadingAsync_InvalidPhotoTypeOrOver5MB_ThrowsBusinessRuleException), clock, owner);
        var seed = await SeedAsync(db);
        var service = CreateService(db, owner, clock, new FakeStorageService());

        await Assert.ThrowsAsync<BusinessRuleException>(() =>
            service.UpsertReadingAsync(
                new UpsertElectricityReadingRequestDto { RoomId = seed.RoomA101, BillingMonth = "2026-12", NewIndex = 80 },
                MakePhoto("document.pdf", "application/pdf", 2048)));

        await Assert.ThrowsAsync<BusinessRuleException>(() =>
            service.UpsertReadingAsync(
                new UpsertElectricityReadingRequestDto { RoomId = seed.RoomA101, BillingMonth = "2026-12", NewIndex = 80 },
                MakePhoto("huge.jpg", "image/jpeg", BusinessRulesConstants.MaxMeterPhotoSizeBytes + 1)));
    }

    [Fact]
    public async Task UpsertReadingAsync_InvalidBillingMonthFormat_ThrowsValidationException()
    {
        var clock = new FakeDateTimeProvider();
        var owner = new FakeCurrentUserService { UserId = Guid.NewGuid(), Role = UserRole.Owner };
        await using var db = CreateDb(nameof(UpsertReadingAsync_InvalidBillingMonthFormat_ThrowsValidationException), clock, owner);
        var seed = await SeedAsync(db);
        var service = CreateService(db, owner, clock, new FakeStorageService());

        await Assert.ThrowsAsync<ValidationException>(() =>
            service.UpsertReadingAsync(new UpsertElectricityReadingRequestDto
            {
                RoomId = seed.RoomA101,
                BillingMonth = "2026-13",
                NewIndex = 100
            }));
    }

    [Fact]
    public async Task GetBuildingReadingsAsync_ReturnsSheetWithOldIndexAvg3AndSummaryKpis()
    {
        var clock = new FakeDateTimeProvider();
        var owner = new FakeCurrentUserService { UserId = Guid.NewGuid(), Role = UserRole.Owner };
        await using var db = CreateDb(nameof(GetBuildingReadingsAsync_ReturnsSheetWithOldIndexAvg3AndSummaryKpis), clock, owner);
        var seed = await SeedAsync(db);
        var service = CreateService(db, owner, clock, new FakeStorageService());

        await service.UpsertReadingAsync(new UpsertElectricityReadingRequestDto
        {
            RoomId = seed.RoomA102WithHistory,
            BillingMonth = "2026-12",
            NewIndex = 1520 // 220 kWh > 200% TB 100 kWh
        });

        var sheet = await service.GetBuildingReadingsAsync(new ElectricityReadingsQueryDto
        {
            BuildingId = seed.BuildingAId,
            BillingMonth = "2026-12"
        });

        Assert.Equal(seed.BuildingAId, sheet.BuildingId);
        Assert.Equal(2, sheet.TotalRooms);
        Assert.Equal(1, sheet.RecordedRoomsCount);
        Assert.Equal(1, sheet.AbnormalRoomsCount);
        Assert.Equal(220, sheet.TotalUsageKwh);
        Assert.Equal(770000m, sheet.TotalEstimatedAmount);

        var rowA102 = Assert.Single(sheet.Rooms, r => r.RoomId == seed.RoomA102WithHistory);
        Assert.Equal(1300, rowA102.OldIndex);
        Assert.True(rowA102.HasPreviousReading);
        Assert.Equal(100m, rowA102.AvgUsageLast3MonthsKwh);
        Assert.NotNull(rowA102.CurrentReading);
        Assert.True(rowA102.CurrentReading!.IsAbnormal);
    }

    [Fact]
    public async Task ManagerBuildingA_CannotAccessOrRecordBuildingB_ThrowsForbidden_BR14()
    {
        var clock = new FakeDateTimeProvider();
        var seedUser = new FakeCurrentUserService { UserId = Guid.NewGuid(), Role = UserRole.Owner };
        await using var db = CreateDb(nameof(ManagerBuildingA_CannotAccessOrRecordBuildingB_ThrowsForbidden_BR14), clock, seedUser);
        var seed = await SeedAsync(db);

        var managerA = new FakeCurrentUserService
        {
            UserId = seed.ManagerAId,
            Role = UserRole.Manager,
            AssignedBuildingIds = new[] { seed.BuildingAId }
        };
        var service = CreateService(db, managerA, clock, new FakeStorageService());

        await Assert.ThrowsAsync<ForbiddenAccessException>(() =>
            service.GetBuildingReadingsAsync(new ElectricityReadingsQueryDto
            {
                BuildingId = seed.BuildingBId,
                BillingMonth = "2026-12"
            }));

        await Assert.ThrowsAsync<ForbiddenAccessException>(() =>
            service.UpsertReadingAsync(new UpsertElectricityReadingRequestDto
            {
                RoomId = seed.RoomB201,
                BillingMonth = "2026-12",
                NewIndex = 100
            }));
    }

    [Fact]
    public async Task TenantRole_BlockedFromRecording_CanViewOwnMeterPhotoAndBlockedFromOtherRoom()
    {
        var clock = new FakeDateTimeProvider();
        var owner = new FakeCurrentUserService { UserId = Guid.NewGuid(), Role = UserRole.Owner };
        var storage = new FakeStorageService();
        await using var db = CreateDb(nameof(TenantRole_BlockedFromRecording_CanViewOwnMeterPhotoAndBlockedFromOtherRoom), clock, owner);
        var seed = await SeedAsync(db);

        var ownerService = CreateService(db, owner, clock, storage);
        var savedA101 = await ownerService.UpsertReadingAsync(
            new UpsertElectricityReadingRequestDto { RoomId = seed.RoomA101, BillingMonth = "2026-12", NewIndex = 50 },
            MakePhoto("a101.jpg"));

        // Tenant 1 (thuê A101) bị chặn ghi điện, nhưng xem được ảnh công tơ A101
        var tenant1 = new FakeCurrentUserService { UserId = seed.Tenant1UserId, Role = UserRole.Tenant };
        var tenant1Service = CreateService(db, tenant1, clock, storage);

        await Assert.ThrowsAsync<ForbiddenAccessException>(() =>
            tenant1Service.UpsertReadingAsync(new UpsertElectricityReadingRequestDto
            {
                RoomId = seed.RoomA101,
                BillingMonth = "2026-12",
                NewIndex = 60
            }));

        var ownPhoto = await tenant1Service.GetMeterPhotoSignedUrlAsync(savedA101.Id);
        Assert.Contains("private-documents", ownPhoto.SignedPhotoUrl);

        // Tenant 2 (thuê A102) bị chặn 403 khi cố xem ảnh công tơ của A101
        var tenant2 = new FakeCurrentUserService { UserId = seed.Tenant2UserId, Role = UserRole.Tenant };
        var tenant2Service = CreateService(db, tenant2, clock, storage);
        await Assert.ThrowsAsync<ForbiddenAccessException>(() =>
            tenant2Service.GetMeterPhotoSignedUrlAsync(savedA101.Id));
    }
}
