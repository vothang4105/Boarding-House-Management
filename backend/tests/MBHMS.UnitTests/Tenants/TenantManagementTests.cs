using MBHMS.Application.Common.Interfaces;
using MBHMS.Application.Features.Tenants.DTOs;
using MBHMS.Application.Features.Tenants.Validators;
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

namespace MBHMS.UnitTests.Tenants;

public class TenantManagementTests
{
    private sealed class FakeDateTimeProvider : IDateTimeProvider
    {
        public DateTimeOffset Current { get; set; } = new(2026, 12, 19, 10, 0, 0, TimeSpan.FromHours(7));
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
        public List<(string Bucket, string Key, int ExpirySeconds)> SignedRequests { get; } = new();
        public List<(string Bucket, string Key)> Deleted { get; } = new();

        public Task<string> UploadPublicFileAsync(string bucketName, string fileName, Stream content, string contentType, CancellationToken cancellationToken = default)
            => Task.FromResult($"https://demo.supabase.co/storage/v1/object/public/{bucketName}/{fileName}");

        public Task<string> UploadPrivateFileAsync(string bucketName, string fileName, Stream content, string contentType, CancellationToken cancellationToken = default)
        {
            UploadedPrivate.Add((bucketName, fileName, contentType));
            return Task.FromResult(fileName);
        }

        public Task<string> GetSignedUrlAsync(string bucketName, string fileName, int expirySeconds = 900, CancellationToken cancellationToken = default)
        {
            SignedRequests.Add((bucketName, fileName, expirySeconds));
            return Task.FromResult($"https://demo.supabase.co/storage/v1/object/sign/{bucketName}/{fileName}?token=sig&exp={expirySeconds}");
        }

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

        var auditableInterceptor = new AuditableEntitySaveChangesInterceptor(clock);
        return new AppDbContext(options, auditableInterceptor, currentUser);
    }

    private static IConfiguration CreateConfig()
    {
        return new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["Supabase:Storage:PrivateDocumentsBucket"] = "private-documents"
            })
            .Build();
    }

    private static TenantService CreateService(
        AppDbContext db,
        ICurrentUserService currentUser,
        IStorageService storage,
        IDateTimeProvider clock)
    {
        return new TenantService(
            db,
            currentUser,
            storage,
            CreateConfig(),
            new CreateTenantRequestValidator(clock),
            new UpdateTenantRequestValidator(clock));
    }

    private static TenantIdCardUploadItem MakeImage(string fileName, string contentType, int bytesLength = 1024)
    {
        return new TenantIdCardUploadItem
        {
            FileName = fileName,
            ContentType = contentType,
            Length = bytesLength,
            Content = new MemoryStream(new byte[Math.Min(bytesLength, 64)])
        };
    }

    private static async Task<(Guid BuildingA, Guid BuildingB, Guid TenantA, Guid TenantB, Guid TenantUnassigned)> SeedMultiBuildingTenantsAsync(
        AppDbContext db,
        Guid ownerId,
        Guid managerAId)
    {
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

        var roomA = new Room
        {
            Id = Guid.NewGuid(),
            BuildingId = buildingA.Id,
            RoomNumber = "A101",
            RoomType = RoomType.Double,
            AreaSquareMeters = 24,
            BasePrice = 2800000,
            MaxOccupants = 2,
            Status = RoomStatus.Occupied
        };

        var roomB = new Room
        {
            Id = Guid.NewGuid(),
            BuildingId = buildingB.Id,
            RoomNumber = "B201",
            RoomType = RoomType.Single,
            AreaSquareMeters = 18,
            BasePrice = 2200000,
            MaxOccupants = 1,
            Status = RoomStatus.Occupied
        };

        var tenantA = new Tenant
        {
            Id = Guid.NewGuid(),
            FullName = "Nguyễn Văn An",
            IdentityNumber = "079204001111",
            PhoneNumber = "0901111111",
            Email = "an.nguyen@sv.vnuhcm.edu.vn"
        };

        var tenantB = new Tenant
        {
            Id = Guid.NewGuid(),
            FullName = "Trần Thị Bình",
            IdentityNumber = "079204002222",
            PhoneNumber = "0902222222",
            Email = "binh.tran@sv.vnuhcm.edu.vn",
            IdentityCardFrontKey = "cccd/tenant-b/front.jpg"
        };

        var tenantUnassigned = new Tenant
        {
            Id = Guid.NewGuid(),
            FullName = "Lê Hoàng Cường",
            IdentityNumber = "079204003333",
            PhoneNumber = "0903333333"
        };

        var contractA = new Contract
        {
            Id = Guid.NewGuid(),
            ContractCode = "HD-A101-202609",
            RoomId = roomA.Id,
            RepresentativeTenantId = tenantA.Id,
            StartDate = new DateOnly(2026, 9, 1),
            EndDate = new DateOnly(2027, 8, 31),
            MonthlyRent = 2800000,
            DepositAmount = 2800000,
            Status = ContractStatus.Active
        };

        var contractB = new Contract
        {
            Id = Guid.NewGuid(),
            ContractCode = "HD-B201-202609",
            RoomId = roomB.Id,
            RepresentativeTenantId = tenantB.Id,
            StartDate = new DateOnly(2026, 9, 1),
            EndDate = new DateOnly(2027, 8, 31),
            MonthlyRent = 2200000,
            DepositAmount = 2200000,
            Status = ContractStatus.Active
        };

        db.Buildings.AddRange(buildingA, buildingB);
        db.Rooms.AddRange(roomA, roomB);
        db.Tenants.AddRange(tenantA, tenantB, tenantUnassigned);
        db.Contracts.AddRange(contractA, contractB);
        await db.SaveChangesAsync();

        return (buildingA.Id, buildingB.Id, tenantA.Id, tenantB.Id, tenantUnassigned.Id);
    }

    [Fact]
    public async Task CreateTenantAsync_ValidPayload_CreatesProfileSuccessfully()
    {
        var clock = new FakeDateTimeProvider();
        var owner = new FakeCurrentUserService { UserId = Guid.NewGuid(), Role = UserRole.Owner };
        await using var db = CreateDb(nameof(CreateTenantAsync_ValidPayload_CreatesProfileSuccessfully), clock, owner);
        var service = CreateService(db, owner, new FakeStorageService(), clock);

        var created = await service.CreateTenantAsync(new CreateTenantRequestDto
        {
            FullName = "Nguyễn Văn Minh",
            IdentityNumber = "079204001234",
            PhoneNumber = "0987654321",
            Email = "minh.nguyen@sv.vnuhcm.edu.vn",
            DateOfBirth = new DateOnly(2004, 5, 18),
            PermanentAddress = "Phường Đông Hòa, TP. Dĩ An, Bình Dương"
        });

        Assert.NotEqual(Guid.Empty, created.Id);
        Assert.Equal("Nguyễn Văn Minh", created.FullName);
        Assert.Equal("079204001234", created.IdentityNumber);
        Assert.False(created.HasIdCardFront);
        Assert.False(created.HasIdCardBack);
        Assert.False(created.HasUserAccount);
    }

    [Theory]
    [InlineData("12345678901")]   // 11 số
    [InlineData("1234567890123")] // 13 số
    [InlineData("07920400ABCD")]  // chứa chữ cái
    public async Task CreateTenantAsync_InvalidCitizenId_ThrowsValidationException(string invalidIdentity)
    {
        var clock = new FakeDateTimeProvider();
        var owner = new FakeCurrentUserService { UserId = Guid.NewGuid(), Role = UserRole.Owner };
        await using var db = CreateDb($"{nameof(CreateTenantAsync_InvalidCitizenId_ThrowsValidationException)}_{invalidIdentity}", clock, owner);
        var service = CreateService(db, owner, new FakeStorageService(), clock);

        await Assert.ThrowsAsync<ValidationException>(() =>
            service.CreateTenantAsync(new CreateTenantRequestDto
            {
                FullName = "Nguyễn Văn Minh",
                IdentityNumber = invalidIdentity,
                PhoneNumber = "0987654321"
            }));
    }

    [Fact]
    public async Task CreateTenantAsync_DuplicateCitizenIdAcrossBuildings_Throws409ConflictWithExistingTenantId()
    {
        var clock = new FakeDateTimeProvider();
        var ownerId = Guid.NewGuid();
        var managerAId = Guid.NewGuid();
        var dbName = nameof(CreateTenantAsync_DuplicateCitizenIdAcrossBuildings_Throws409ConflictWithExistingTenantId);

        Guid buildingA;
        Guid tenantBId;
        await using (var seedDb = CreateDb(dbName, clock, new FakeCurrentUserService { UserId = ownerId, Role = UserRole.Owner }))
        {
            var seeded = await SeedMultiBuildingTenantsAsync(seedDb, ownerId, managerAId);
            buildingA = seeded.BuildingA;
            tenantBId = seeded.TenantB;
        }

        // Manager Dãy A cố tạo hồ sơ trùng CCCD của khách đang ở Dãy B -> phải phát hiện & chặn 409 (BR-13)
        var managerA = new FakeCurrentUserService
        {
            UserId = managerAId,
            Role = UserRole.Manager,
            AssignedBuildingIds = new[] { buildingA }
        };
        await using var db = CreateDb(dbName, clock, managerA);
        var service = CreateService(db, managerA, new FakeStorageService(), clock);

        var ex = await Assert.ThrowsAsync<ConflictException>(() =>
            service.CreateTenantAsync(new CreateTenantRequestDto
            {
                FullName = "Trần Thị Bình Trùng",
                IdentityNumber = "079204002222",
                PhoneNumber = "0909999999"
            }));

        Assert.Equal("BR-13", ex.RuleCode);
        Assert.NotNull(ex.Details);
        Assert.Equal(tenantBId, ex.Details!["existingTenantId"]);
        Assert.Equal("Trần Thị Bình", ex.Details["existingTenantName"]);
    }

    [Fact]
    public async Task UpdateTenantAsync_KeepOwnCitizenIdSucceeds_DuplicateOtherThrowsConflict()
    {
        var clock = new FakeDateTimeProvider();
        var ownerId = Guid.NewGuid();
        var managerAId = Guid.NewGuid();
        var dbName = nameof(UpdateTenantAsync_KeepOwnCitizenIdSucceeds_DuplicateOtherThrowsConflict);

        await using var db = CreateDb(dbName, clock, new FakeCurrentUserService { UserId = ownerId, Role = UserRole.Owner });
        var (_, _, tenantAId, _, _) = await SeedMultiBuildingTenantsAsync(db, ownerId, managerAId);
        var service = CreateService(db, new FakeCurrentUserService { UserId = ownerId, Role = UserRole.Owner }, new FakeStorageService(), clock);

        // Giữ nguyên CCCD của mình khi cập nhật tên/SĐT -> hợp lệ
        var updated = await service.UpdateTenantAsync(tenantAId, new UpdateTenantRequestDto
        {
            FullName = "Nguyễn Văn An (Đã sửa)",
            IdentityNumber = "079204001111",
            PhoneNumber = "0912345678",
            Email = "an.updated@sv.vnuhcm.edu.vn"
        });
        Assert.Equal("Nguyễn Văn An (Đã sửa)", updated.FullName);

        // Đổi sang CCCD của khách B -> chặn 409 BR-13
        var conflict = await Assert.ThrowsAsync<ConflictException>(() =>
            service.UpdateTenantAsync(tenantAId, new UpdateTenantRequestDto
            {
                FullName = "Nguyễn Văn An",
                IdentityNumber = "079204002222",
                PhoneNumber = "0912345678"
            }));
        Assert.Equal("BR-13", conflict.RuleCode);
    }

    [Fact]
    public async Task GetTenantsAsync_ManagerScope_OnlyReturnsAssignedBuildingAndUnassignedTenants()
    {
        var clock = new FakeDateTimeProvider();
        var ownerId = Guid.NewGuid();
        var managerAId = Guid.NewGuid();
        var dbName = nameof(GetTenantsAsync_ManagerScope_OnlyReturnsAssignedBuildingAndUnassignedTenants);

        Guid buildingA;
        Guid buildingB;
        Guid tenantAId;
        Guid tenantBId;
        Guid tenantUnassignedId;
        await using (var seedDb = CreateDb(dbName, clock, new FakeCurrentUserService { UserId = ownerId, Role = UserRole.Owner }))
        {
            (buildingA, buildingB, tenantAId, tenantBId, tenantUnassignedId) =
                await SeedMultiBuildingTenantsAsync(seedDb, ownerId, managerAId);
        }

        var managerA = new FakeCurrentUserService
        {
            UserId = managerAId,
            Role = UserRole.Manager,
            AssignedBuildingIds = new[] { buildingA }
        };
        await using var db = CreateDb(dbName, clock, managerA);
        var service = CreateService(db, managerA, new FakeStorageService(), clock);

        var result = await service.GetTenantsAsync(new TenantListQueryDto());

        Assert.Equal(2, result.TotalCount);
        Assert.Contains(result.Items, t => t.Id == tenantAId && t.ActiveRoomNumber == "A101");
        Assert.Contains(result.Items, t => t.Id == tenantUnassignedId);
        Assert.DoesNotContain(result.Items, t => t.Id == tenantBId);

        // Manager Dãy A lọc theo buildingId của Dãy B -> chặn 403 (BR-14)
        await Assert.ThrowsAsync<ForbiddenAccessException>(() =>
            service.GetTenantsAsync(new TenantListQueryDto { BuildingId = buildingB }));
    }

    [Fact]
    public async Task GetAndUpdateTenant_ManagerAccessingOtherBuildingTenant_ThrowsForbidden()
    {
        var clock = new FakeDateTimeProvider();
        var ownerId = Guid.NewGuid();
        var managerAId = Guid.NewGuid();
        var dbName = nameof(GetAndUpdateTenant_ManagerAccessingOtherBuildingTenant_ThrowsForbidden);

        Guid buildingA;
        Guid tenantBId;
        await using (var seedDb = CreateDb(dbName, clock, new FakeCurrentUserService { UserId = ownerId, Role = UserRole.Owner }))
        {
            var seeded = await SeedMultiBuildingTenantsAsync(seedDb, ownerId, managerAId);
            buildingA = seeded.BuildingA;
            tenantBId = seeded.TenantB;
        }

        var managerA = new FakeCurrentUserService
        {
            UserId = managerAId,
            Role = UserRole.Manager,
            AssignedBuildingIds = new[] { buildingA }
        };
        await using var db = CreateDb(dbName, clock, managerA);
        var service = CreateService(db, managerA, new FakeStorageService(), clock);

        await Assert.ThrowsAsync<ForbiddenAccessException>(() => service.GetTenantByIdAsync(tenantBId));
        await Assert.ThrowsAsync<ForbiddenAccessException>(() =>
            service.UpdateTenantAsync(tenantBId, new UpdateTenantRequestDto
            {
                FullName = "Cố sửa khách dãy khác",
                IdentityNumber = "079204002222",
                PhoneNumber = "0902222222"
            }));
    }

    [Fact]
    public async Task UploadIdCardAsync_ValidFrontAndBack_UploadsToPrivateBucketAndDeletesReplacedKey()
    {
        var clock = new FakeDateTimeProvider();
        var ownerId = Guid.NewGuid();
        var owner = new FakeCurrentUserService { UserId = ownerId, Role = UserRole.Owner };
        var storage = new FakeStorageService();
        await using var db = CreateDb(nameof(UploadIdCardAsync_ValidFrontAndBack_UploadsToPrivateBucketAndDeletesReplacedKey), clock, owner);

        var tenant = new Tenant
        {
            Id = Guid.NewGuid(),
            FullName = "Phạm Quốc Huy",
            IdentityNumber = "079204009999",
            PhoneNumber = "0977112233",
            IdentityCardFrontKey = "cccd/old/front-old.jpg"
        };
        db.Tenants.Add(tenant);
        await db.SaveChangesAsync();

        var service = CreateService(db, owner, storage, clock);

        var status = await service.UploadIdCardAsync(
            tenant.Id,
            MakeImage("front.jpg", "image/jpeg"),
            MakeImage("back.png", "image/png"));

        Assert.True(status.HasIdCardFront);
        Assert.True(status.HasIdCardBack);
        Assert.Equal(2, storage.UploadedPrivate.Count);
        Assert.All(storage.UploadedPrivate, u => Assert.Equal("private-documents", u.Bucket));
        Assert.Single(storage.Deleted);
        Assert.Equal(("private-documents", "cccd/old/front-old.jpg"), storage.Deleted[0]);

        // Đảm bảo chỉ lưu object key nội bộ, tuyệt đối không lưu public URL (NFR-06)
        var savedTenant = await db.Tenants.IgnoreQueryFilters().FirstAsync(t => t.Id == tenant.Id);
        Assert.StartsWith("cccd/", savedTenant.IdentityCardFrontKey);
        Assert.DoesNotContain("http", savedTenant.IdentityCardFrontKey!, StringComparison.OrdinalIgnoreCase);
        Assert.StartsWith("cccd/", savedTenant.IdentityCardBackKey);
    }

    [Fact]
    public async Task UploadIdCardAsync_MissingFilesInvalidTypeOrOversize_ThrowsBusinessRuleException()
    {
        var clock = new FakeDateTimeProvider();
        var owner = new FakeCurrentUserService { UserId = Guid.NewGuid(), Role = UserRole.Owner };
        await using var db = CreateDb(nameof(UploadIdCardAsync_MissingFilesInvalidTypeOrOversize_ThrowsBusinessRuleException), clock, owner);

        var tenant = new Tenant
        {
            Id = Guid.NewGuid(),
            FullName = "Nguyễn Thu Trang",
            IdentityNumber = "079204008888",
            PhoneNumber = "0988776655"
        };
        db.Tenants.Add(tenant);
        await db.SaveChangesAsync();

        var service = CreateService(db, owner, new FakeStorageService(), clock);

        // Không chọn ảnh nào
        await Assert.ThrowsAsync<BusinessRuleException>(() =>
            service.UploadIdCardAsync(tenant.Id, null, null));

        // Sai định dạng PDF
        await Assert.ThrowsAsync<BusinessRuleException>(() =>
            service.UploadIdCardAsync(tenant.Id, MakeImage("cccd.pdf", "application/pdf"), null));

        // Vượt quá 5MB
        await Assert.ThrowsAsync<BusinessRuleException>(() =>
            service.UploadIdCardAsync(
                tenant.Id,
                MakeImage("huge.jpg", "image/jpeg", (int)BusinessRulesConstants.MaxIdCardImageSizeBytes + 1),
                null));
    }

    [Fact]
    public async Task GetIdCardSignedUrlsAsync_HasBothSides_Returns15MinuteSignedUrls()
    {
        var clock = new FakeDateTimeProvider();
        var owner = new FakeCurrentUserService { UserId = Guid.NewGuid(), Role = UserRole.Owner };
        var storage = new FakeStorageService();
        await using var db = CreateDb(nameof(GetIdCardSignedUrlsAsync_HasBothSides_Returns15MinuteSignedUrls), clock, owner);

        var tenant = new Tenant
        {
            Id = Guid.NewGuid(),
            FullName = "Đỗ Minh Khôi",
            IdentityNumber = "079204007777",
            PhoneNumber = "0911223344",
            IdentityCardFrontKey = "cccd/khoi/front.jpg",
            IdentityCardBackKey = "cccd/khoi/back.jpg"
        };
        db.Tenants.Add(tenant);
        await db.SaveChangesAsync();

        var service = CreateService(db, owner, storage, clock);

        var result = await service.GetIdCardSignedUrlsAsync(tenant.Id);

        Assert.Equal(tenant.Id, result.TenantId);
        Assert.Equal(900, result.ExpiresInSeconds);
        Assert.Contains("private-documents/cccd/khoi/front.jpg", result.FrontSignedUrl);
        Assert.Contains("private-documents/cccd/khoi/back.jpg", result.BackSignedUrl);
        Assert.Equal(2, storage.SignedRequests.Count);
        Assert.All(storage.SignedRequests, req => Assert.Equal(900, req.ExpirySeconds));
    }

    [Fact]
    public async Task GetIdCardSignedUrlsAsync_NoImagesThrowsNotFound_AndOtherBuildingManagerThrowsForbidden()
    {
        var clock = new FakeDateTimeProvider();
        var ownerId = Guid.NewGuid();
        var managerAId = Guid.NewGuid();
        var dbName = nameof(GetIdCardSignedUrlsAsync_NoImagesThrowsNotFound_AndOtherBuildingManagerThrowsForbidden);

        Guid buildingA;
        Guid tenantAId;
        Guid tenantBId;
        await using (var seedDb = CreateDb(dbName, clock, new FakeCurrentUserService { UserId = ownerId, Role = UserRole.Owner }))
        {
            var seeded = await SeedMultiBuildingTenantsAsync(seedDb, ownerId, managerAId);
            buildingA = seeded.BuildingA;
            tenantAId = seeded.TenantA;
            tenantBId = seeded.TenantB;
        }

        var managerA = new FakeCurrentUserService
        {
            UserId = managerAId,
            Role = UserRole.Manager,
            AssignedBuildingIds = new[] { buildingA }
        };
        await using var db = CreateDb(dbName, clock, managerA);
        var service = CreateService(db, managerA, new FakeStorageService(), clock);

        // Khách dãy A chưa tải ảnh CCCD -> 404 Not Found
        await Assert.ThrowsAsync<NotFoundException>(() => service.GetIdCardSignedUrlsAsync(tenantAId));

        // Khách dãy B đã có ảnh nhưng Manager A không quản lý dãy B -> 403 Forbidden (BR-14)
        await Assert.ThrowsAsync<ForbiddenAccessException>(() => service.GetIdCardSignedUrlsAsync(tenantBId));
    }

    [Fact]
    public async Task TenantRole_AccessingTenantManagement_ThrowsForbidden()
    {
        var clock = new FakeDateTimeProvider();
        var tenantUser = new FakeCurrentUserService { UserId = Guid.NewGuid(), Role = UserRole.Tenant };
        await using var db = CreateDb(nameof(TenantRole_AccessingTenantManagement_ThrowsForbidden), clock, tenantUser);
        var service = CreateService(db, tenantUser, new FakeStorageService(), clock);

        await Assert.ThrowsAsync<ForbiddenAccessException>(() => service.GetTenantsAsync(new TenantListQueryDto()));
    }
}
