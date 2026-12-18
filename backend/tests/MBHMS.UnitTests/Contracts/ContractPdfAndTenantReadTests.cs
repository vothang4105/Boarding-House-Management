using MBHMS.Application.Common.Interfaces;
using MBHMS.Application.Features.Contracts.DTOs;
using MBHMS.Application.Features.Contracts.Validators;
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

namespace MBHMS.UnitTests.Contracts;

public class ContractPdfAndTenantReadTests
{
    private sealed class FakeDateTimeProvider : IDateTimeProvider
    {
        public DateTimeOffset Current { get; set; } = new(2026, 12, 21, 10, 0, 0, TimeSpan.FromHours(7));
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
            return Task.FromResult($"https://demo.supabase.co/storage/v1/object/sign/{bucketName}/{fileName}?token=pdf-sig&exp={expirySeconds}");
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

        var auditable = new AuditableEntitySaveChangesInterceptor(clock, currentUser);
        var auditLog = new AuditLogSaveChangesInterceptor(clock, currentUser);
        return new AppDbContext(options, auditable, currentUser, auditLog);
    }

    private static ContractService CreateService(AppDbContext db, ICurrentUserService currentUser, IStorageService storage)
    {
        var config = new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["Supabase:Storage:PrivateDocumentsBucket"] = "private-documents"
            })
            .Build();

        return new ContractService(
            db,
            currentUser,
            storage,
            config,
            new CreateContractRequestValidator(),
            new RenewContractRequestValidator(),
            new TerminateContractRequestValidator());
    }

    private static ContractPdfUploadItem MakePdf(string fileName = "hop-dong.pdf", string contentType = "application/pdf", long length = 2048)
    {
        return new ContractPdfUploadItem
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
        Guid BuildingA,
        Guid BuildingB,
        Guid ContractAWithPdf,
        Guid ContractANoPdf,
        Guid ContractBWithPdf);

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

        var roomA1 = new Room
        {
            Id = Guid.NewGuid(),
            BuildingId = buildingA.Id,
            RoomNumber = "A101",
            RoomType = RoomType.Double,
            AreaSquareMeters = 24,
            BasePrice = 2600000,
            MaxOccupants = 2,
            Status = RoomStatus.Occupied
        };
        var roomA2 = new Room
        {
            Id = Guid.NewGuid(),
            BuildingId = buildingA.Id,
            RoomNumber = "A102",
            RoomType = RoomType.Single,
            AreaSquareMeters = 18,
            BasePrice = 2000000,
            MaxOccupants = 1,
            Status = RoomStatus.Occupied
        };
        var roomB1 = new Room
        {
            Id = Guid.NewGuid(),
            BuildingId = buildingB.Id,
            RoomNumber = "B201",
            RoomType = RoomType.Double,
            AreaSquareMeters = 25,
            BasePrice = 2900000,
            MaxOccupants = 2,
            Status = RoomStatus.Occupied
        };

        var tenant1 = new Tenant
        {
            Id = Guid.NewGuid(),
            UserId = tenant1UserId,
            FullName = "Nguyễn Văn Minh",
            IdentityNumber = "079204001234",
            PhoneNumber = "0987654321",
            Email = "minh.nguyen@sv.vnuhcm.edu.vn"
        };
        var tenant2 = new Tenant
        {
            Id = Guid.NewGuid(),
            UserId = tenant2UserId,
            FullName = "Trần Thị Lan",
            IdentityNumber = "079204005678",
            PhoneNumber = "0912345678",
            Email = "lan.tran@sv.vnuhcm.edu.vn"
        };

        var contractAWithPdf = new Contract
        {
            Id = Guid.NewGuid(),
            ContractCode = "HD-A101-202612",
            RoomId = roomA1.Id,
            RepresentativeTenantId = tenant1.Id,
            StartDate = new DateOnly(2026, 12, 1),
            EndDate = new DateOnly(2027, 11, 30),
            MonthlyRent = 2600000,
            DepositAmount = 2600000,
            Status = ContractStatus.Active,
            SignedPdfKey = "contracts/HD-A101-202612/initial.pdf"
        };
        var contractANoPdf = new Contract
        {
            Id = Guid.NewGuid(),
            ContractCode = "HD-A102-202612",
            RoomId = roomA2.Id,
            RepresentativeTenantId = tenant1.Id,
            StartDate = new DateOnly(2026, 12, 5),
            EndDate = new DateOnly(2027, 6, 5),
            MonthlyRent = 2000000,
            DepositAmount = 2000000,
            Status = ContractStatus.Draft,
            SignedPdfKey = null
        };
        var contractBWithPdf = new Contract
        {
            Id = Guid.NewGuid(),
            ContractCode = "HD-B201-202612",
            RoomId = roomB1.Id,
            RepresentativeTenantId = tenant2.Id,
            StartDate = new DateOnly(2026, 12, 1),
            EndDate = new DateOnly(2027, 11, 30),
            MonthlyRent = 2900000,
            DepositAmount = 2900000,
            Status = ContractStatus.Active,
            SignedPdfKey = "contracts/HD-B201-202612/signed.pdf"
        };

        db.Buildings.AddRange(buildingA, buildingB);
        db.Rooms.AddRange(roomA1, roomA2, roomB1);
        db.Tenants.AddRange(tenant1, tenant2);
        db.Contracts.AddRange(contractAWithPdf, contractANoPdf, contractBWithPdf);
        await db.SaveChangesAsync();

        return new SeedData(
            ownerId,
            managerAId,
            tenant1UserId,
            tenant2UserId,
            buildingA.Id,
            buildingB.Id,
            contractAWithPdf.Id,
            contractANoPdf.Id,
            contractBWithPdf.Id);
    }

    [Fact]
    public async Task UploadContractPdfAsync_ValidPdf_SavesPrivateKeyWritesAuditLogAndDeletesOldKey()
    {
        var clock = new FakeDateTimeProvider();
        var owner = new FakeCurrentUserService { UserId = Guid.NewGuid(), Role = UserRole.Owner };
        var storage = new FakeStorageService();
        await using var db = CreateDb(nameof(UploadContractPdfAsync_ValidPdf_SavesPrivateKeyWritesAuditLogAndDeletesOldKey), clock, owner);
        var seed = await SeedAsync(db);
        var service = CreateService(db, owner, storage);

        var result = await service.UploadContractPdfAsync(seed.ContractAWithPdf, MakePdf("HD-A101-v2.pdf", "application/pdf", 512_000));

        Assert.True(result.HasSignedPdf);
        Assert.Equal("HD-A101-202612", result.ContractCode);
        Assert.Single(storage.UploadedPrivate);
        Assert.Equal("private-documents", storage.UploadedPrivate[0].Bucket);
        Assert.Single(storage.Deleted);
        Assert.Equal(("private-documents", "contracts/HD-A101-202612/initial.pdf"), storage.Deleted[0]);

        var updated = await db.Contracts.IgnoreQueryFilters().FirstAsync(c => c.Id == seed.ContractAWithPdf);
        Assert.StartsWith("contracts/HD-A101-202612/", updated.SignedPdfKey);
        Assert.DoesNotContain("http", updated.SignedPdfKey!, StringComparison.OrdinalIgnoreCase);

        var auditLogs = await db.AuditLogs.IgnoreQueryFilters()
            .Where(a => a.EntityId == seed.ContractAWithPdf && a.Action == AuditAction.Update)
            .ToListAsync();
        Assert.NotEmpty(auditLogs);
    }

    [Fact]
    public async Task UploadContractPdfAsync_InvalidMimeOrExtension_ThrowsBusinessRuleException()
    {
        var clock = new FakeDateTimeProvider();
        var owner = new FakeCurrentUserService { UserId = Guid.NewGuid(), Role = UserRole.Owner };
        await using var db = CreateDb(nameof(UploadContractPdfAsync_InvalidMimeOrExtension_ThrowsBusinessRuleException), clock, owner);
        var seed = await SeedAsync(db);
        var service = CreateService(db, owner, new FakeStorageService());

        var ex1 = await Assert.ThrowsAsync<BusinessRuleException>(() =>
            service.UploadContractPdfAsync(seed.ContractANoPdf, MakePdf("scan.jpg", "image/jpeg", 2048)));
        Assert.Equal("FR-09", ex1.RuleCode);

        var ex2 = await Assert.ThrowsAsync<BusinessRuleException>(() =>
            service.UploadContractPdfAsync(seed.ContractANoPdf, MakePdf("fake.pdf", "application/octet-stream", 2048)));
        Assert.Equal("FR-09", ex2.RuleCode);
    }

    [Fact]
    public async Task UploadContractPdfAsync_Exceeds10MB_ThrowsBusinessRuleException()
    {
        var clock = new FakeDateTimeProvider();
        var owner = new FakeCurrentUserService { UserId = Guid.NewGuid(), Role = UserRole.Owner };
        await using var db = CreateDb(nameof(UploadContractPdfAsync_Exceeds10MB_ThrowsBusinessRuleException), clock, owner);
        var seed = await SeedAsync(db);
        var service = CreateService(db, owner, new FakeStorageService());

        var ex = await Assert.ThrowsAsync<BusinessRuleException>(() =>
            service.UploadContractPdfAsync(
                seed.ContractANoPdf,
                MakePdf("oversize.pdf", "application/pdf", BusinessRulesConstants.MaxContractPdfSizeBytes + 1)));

        Assert.Equal("FR-09", ex.RuleCode);
    }

    [Fact]
    public async Task UploadContractPdfAsync_OtherBuildingManagerOrTenant_ThrowsForbidden()
    {
        var clock = new FakeDateTimeProvider();
        var dbName = nameof(UploadContractPdfAsync_OtherBuildingManagerOrTenant_ThrowsForbidden);

        SeedData seed;
        await using (var seedDb = CreateDb(dbName, clock, new FakeCurrentUserService { UserId = Guid.NewGuid(), Role = UserRole.Owner }))
        {
            seed = await SeedAsync(seedDb);
        }

        // Manager Dãy A cố tải PDF lên hợp đồng Dãy B -> 403
        var managerA = new FakeCurrentUserService
        {
            UserId = seed.ManagerAId,
            Role = UserRole.Manager,
            AssignedBuildingIds = new[] { seed.BuildingA }
        };
        await using (var managerDb = CreateDb(dbName, clock, managerA))
        {
            var managerService = CreateService(managerDb, managerA, new FakeStorageService());
            await Assert.ThrowsAsync<ForbiddenAccessException>(() =>
                managerService.UploadContractPdfAsync(seed.ContractBWithPdf, MakePdf()));
        }

        // Tenant cố tải PDF lên chính hợp đồng của mình -> 403 (FR-14 chỉ đọc)
        var tenant1 = new FakeCurrentUserService { UserId = seed.Tenant1UserId, Role = UserRole.Tenant };
        await using (var tenantDb = CreateDb(dbName, clock, tenant1))
        {
            var tenantService = CreateService(tenantDb, tenant1, new FakeStorageService());
            await Assert.ThrowsAsync<ForbiddenAccessException>(() =>
                tenantService.UploadContractPdfAsync(seed.ContractAWithPdf, MakePdf()));
        }
    }

    [Fact]
    public async Task GetContractPdfSignedUrlAsync_OwnerAndAssignedManager_Returns15MinuteSignedUrl()
    {
        var clock = new FakeDateTimeProvider();
        var dbName = nameof(GetContractPdfSignedUrlAsync_OwnerAndAssignedManager_Returns15MinuteSignedUrl);

        SeedData seed;
        await using (var seedDb = CreateDb(dbName, clock, new FakeCurrentUserService { UserId = Guid.NewGuid(), Role = UserRole.Owner }))
        {
            seed = await SeedAsync(seedDb);
        }

        var managerA = new FakeCurrentUserService
        {
            UserId = seed.ManagerAId,
            Role = UserRole.Manager,
            AssignedBuildingIds = new[] { seed.BuildingA }
        };
        var storage = new FakeStorageService();
        await using var db = CreateDb(dbName, clock, managerA);
        var service = CreateService(db, managerA, storage);

        var urlResult = await service.GetContractPdfSignedUrlAsync(seed.ContractAWithPdf);

        Assert.Equal(seed.ContractAWithPdf, urlResult.ContractId);
        Assert.Equal("HD-A101-202612", urlResult.ContractCode);
        Assert.Equal(900, urlResult.ExpiresInSeconds);
        Assert.Contains("private-documents/contracts/HD-A101-202612/initial.pdf", urlResult.SignedPdfUrl);
        Assert.Single(storage.SignedRequests);
        Assert.Equal(900, storage.SignedRequests[0].ExpirySeconds);
    }

    [Fact]
    public async Task GetContractPdfSignedUrlAsync_NoPdfUploaded_ThrowsNotFound()
    {
        var clock = new FakeDateTimeProvider();
        var owner = new FakeCurrentUserService { UserId = Guid.NewGuid(), Role = UserRole.Owner };
        await using var db = CreateDb(nameof(GetContractPdfSignedUrlAsync_NoPdfUploaded_ThrowsNotFound), clock, owner);
        var seed = await SeedAsync(db);
        var service = CreateService(db, owner, new FakeStorageService());

        await Assert.ThrowsAsync<NotFoundException>(() => service.GetContractPdfSignedUrlAsync(seed.ContractANoPdf));
    }

    [Fact]
    public async Task GetContractPdfSignedUrlAsync_ManagerOtherBuilding_ThrowsForbidden()
    {
        var clock = new FakeDateTimeProvider();
        var dbName = nameof(GetContractPdfSignedUrlAsync_ManagerOtherBuilding_ThrowsForbidden);

        SeedData seed;
        await using (var seedDb = CreateDb(dbName, clock, new FakeCurrentUserService { UserId = Guid.NewGuid(), Role = UserRole.Owner }))
        {
            seed = await SeedAsync(seedDb);
        }

        var managerA = new FakeCurrentUserService
        {
            UserId = seed.ManagerAId,
            Role = UserRole.Manager,
            AssignedBuildingIds = new[] { seed.BuildingA }
        };
        await using var db = CreateDb(dbName, clock, managerA);
        var service = CreateService(db, managerA, new FakeStorageService());

        await Assert.ThrowsAsync<ForbiddenAccessException>(() =>
            service.GetContractPdfSignedUrlAsync(seed.ContractBWithPdf));
    }

    [Fact]
    public async Task TenantReadOnlyFR14_CanReadOwnContractsAndOwnPdfSignedUrl()
    {
        var clock = new FakeDateTimeProvider();
        var dbName = nameof(TenantReadOnlyFR14_CanReadOwnContractsAndOwnPdfSignedUrl);

        SeedData seed;
        await using (var seedDb = CreateDb(dbName, clock, new FakeCurrentUserService { UserId = Guid.NewGuid(), Role = UserRole.Owner }))
        {
            seed = await SeedAsync(seedDb);
        }

        var tenant1 = new FakeCurrentUserService { UserId = seed.Tenant1UserId, Role = UserRole.Tenant };
        var storage = new FakeStorageService();
        await using var db = CreateDb(dbName, clock, tenant1);
        var service = CreateService(db, tenant1, storage);

        // Tenant 1 chỉ thấy các hợp đồng của chính mình (2 hợp đồng tại Dãy A, không thấy Dãy B)
        var list = await service.GetContractsAsync(new ContractListQueryDto());
        Assert.Equal(2, list.TotalCount);
        Assert.DoesNotContain(list.Items, c => c.Id == seed.ContractBWithPdf);

        // Xem chi tiết hợp đồng của chính mình
        var detail = await service.GetContractByIdAsync(seed.ContractAWithPdf);
        Assert.Equal("HD-A101-202612", detail.ContractCode);
        Assert.True(detail.HasSignedPdf);

        // Lấy Signed URL 15 phút xem PDF hợp đồng của chính mình
        var pdf = await service.GetContractPdfSignedUrlAsync(seed.ContractAWithPdf);
        Assert.Equal(900, pdf.ExpiresInSeconds);
        Assert.Contains("contracts/HD-A101-202612/initial.pdf", pdf.SignedPdfUrl);
    }

    [Fact]
    public async Task TenantSecurityNFR05_CannotReadOtherTenantContractOrPdfUrl()
    {
        var clock = new FakeDateTimeProvider();
        var dbName = nameof(TenantSecurityNFR05_CannotReadOtherTenantContractOrPdfUrl);

        SeedData seed;
        await using (var seedDb = CreateDb(dbName, clock, new FakeCurrentUserService { UserId = Guid.NewGuid(), Role = UserRole.Owner }))
        {
            seed = await SeedAsync(seedDb);
        }

        var tenant1 = new FakeCurrentUserService { UserId = seed.Tenant1UserId, Role = UserRole.Tenant };
        await using var db = CreateDb(dbName, clock, tenant1);
        var service = CreateService(db, tenant1, new FakeStorageService());

        await Assert.ThrowsAsync<ForbiddenAccessException>(() =>
            service.GetContractByIdAsync(seed.ContractBWithPdf));

        await Assert.ThrowsAsync<ForbiddenAccessException>(() =>
            service.GetContractPdfSignedUrlAsync(seed.ContractBWithPdf));
    }

    [Fact]
    public async Task TenantReadOnlyFR14_CannotActivateContract()
    {
        var clock = new FakeDateTimeProvider();
        var dbName = nameof(TenantReadOnlyFR14_CannotActivateContract);

        SeedData seed;
        await using (var seedDb = CreateDb(dbName, clock, new FakeCurrentUserService { UserId = Guid.NewGuid(), Role = UserRole.Owner }))
        {
            seed = await SeedAsync(seedDb);
        }

        var tenant1 = new FakeCurrentUserService { UserId = seed.Tenant1UserId, Role = UserRole.Tenant };
        await using var db = CreateDb(dbName, clock, tenant1);
        var service = CreateService(db, tenant1, new FakeStorageService());

        await Assert.ThrowsAsync<ForbiddenAccessException>(() =>
            service.ActivateContractAsync(seed.ContractANoPdf));
    }
}
