using MBHMS.Application.Common.Interfaces;
using MBHMS.Application.Features.Contracts.DTOs;
using MBHMS.Application.Features.Contracts.Validators;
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

namespace MBHMS.UnitTests.Contracts;

public class ContractCreationTests
{
    private sealed class FakeDateTimeProvider : IDateTimeProvider
    {
        public DateTimeOffset Current { get; set; } = new(2026, 12, 20, 9, 30, 0, TimeSpan.FromHours(7));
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

        var auditableInterceptor = new AuditableEntitySaveChangesInterceptor(clock, currentUser);
        var auditLogInterceptor = new AuditLogSaveChangesInterceptor(clock, currentUser);
        return new AppDbContext(options, auditableInterceptor, currentUser, auditLogInterceptor);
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

    private static ContractService CreateService(AppDbContext db, ICurrentUserService currentUser)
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
            new StubStorageService(),
            config,
            new CreateContractRequestValidator(),
            new RenewContractRequestValidator(),
            new TerminateContractRequestValidator());
    }

    private sealed record SeededData(
        Guid BuildingA,
        Guid BuildingB,
        Guid SingleEmptyRoomA,
        Guid DoubleEmptyRoomA,
        Guid FamilyEmptyRoomA,
        Guid DepositedRoomA,
        Guid OccupiedRoomA,
        Guid MaintenanceRoomA,
        Guid EmptyRoomB,
        Guid Tenant1,
        Guid Tenant2);

    private static async Task<SeededData> SeedAsync(AppDbContext db, Guid ownerId, Guid managerAId)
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

        var singleEmptyA = new Room
        {
            Id = Guid.NewGuid(),
            BuildingId = buildingA.Id,
            RoomNumber = "A101",
            RoomType = RoomType.Single,
            AreaSquareMeters = 18,
            BasePrice = 2000000,
            MaxOccupants = 1,
            Status = RoomStatus.Empty
        };
        var doubleEmptyA = new Room
        {
            Id = Guid.NewGuid(),
            BuildingId = buildingA.Id,
            RoomNumber = "A102",
            RoomType = RoomType.Double,
            AreaSquareMeters = 24,
            BasePrice = 2600000,
            MaxOccupants = 2,
            Status = RoomStatus.Empty
        };
        var familyEmptyA = new Room
        {
            Id = Guid.NewGuid(),
            BuildingId = buildingA.Id,
            RoomNumber = "A103",
            RoomType = RoomType.Family,
            AreaSquareMeters = 36,
            BasePrice = 4200000,
            MaxOccupants = 4,
            Status = RoomStatus.Empty
        };
        var depositedA = new Room
        {
            Id = Guid.NewGuid(),
            BuildingId = buildingA.Id,
            RoomNumber = "A104",
            RoomType = RoomType.Double,
            AreaSquareMeters = 24,
            BasePrice = 2700000,
            MaxOccupants = 2,
            Status = RoomStatus.Deposited
        };
        var occupiedA = new Room
        {
            Id = Guid.NewGuid(),
            BuildingId = buildingA.Id,
            RoomNumber = "A105",
            RoomType = RoomType.Double,
            AreaSquareMeters = 24,
            BasePrice = 2700000,
            MaxOccupants = 2,
            Status = RoomStatus.Occupied
        };
        var maintenanceA = new Room
        {
            Id = Guid.NewGuid(),
            BuildingId = buildingA.Id,
            RoomNumber = "A106",
            RoomType = RoomType.Single,
            AreaSquareMeters = 18,
            BasePrice = 2000000,
            MaxOccupants = 1,
            Status = RoomStatus.Maintenance
        };
        var emptyB = new Room
        {
            Id = Guid.NewGuid(),
            BuildingId = buildingB.Id,
            RoomNumber = "B201",
            RoomType = RoomType.Double,
            AreaSquareMeters = 25,
            BasePrice = 2900000,
            MaxOccupants = 2,
            Status = RoomStatus.Empty
        };

        var tenant1 = new Tenant
        {
            Id = Guid.NewGuid(),
            FullName = "Nguyễn Văn Minh",
            IdentityNumber = "079204001234",
            PhoneNumber = "0987654321",
            Email = "minh.nguyen@sv.vnuhcm.edu.vn"
        };
        var tenant2 = new Tenant
        {
            Id = Guid.NewGuid(),
            FullName = "Phạm Quốc Huy",
            IdentityNumber = "079204009876",
            PhoneNumber = "0977112233",
            Email = "huy.pham@sv.vnuhcm.edu.vn"
        };

        db.Buildings.AddRange(buildingA, buildingB);
        db.Rooms.AddRange(singleEmptyA, doubleEmptyA, familyEmptyA, depositedA, occupiedA, maintenanceA, emptyB);
        db.Tenants.AddRange(tenant1, tenant2);
        await db.SaveChangesAsync();

        return new SeededData(
            buildingA.Id,
            buildingB.Id,
            singleEmptyA.Id,
            doubleEmptyA.Id,
            familyEmptyA.Id,
            depositedA.Id,
            occupiedA.Id,
            maintenanceA.Id,
            emptyB.Id,
            tenant1.Id,
            tenant2.Id);
    }

    [Fact]
    public async Task CreateContractAsync_ActivateImmediately_SyncsRoomToOccupiedAndWritesAuditLog()
    {
        var clock = new FakeDateTimeProvider();
        var ownerId = Guid.NewGuid();
        var owner = new FakeCurrentUserService { UserId = ownerId, Role = UserRole.Owner };
        await using var db = CreateDb(nameof(CreateContractAsync_ActivateImmediately_SyncsRoomToOccupiedAndWritesAuditLog), clock, owner);
        var seed = await SeedAsync(db, ownerId, Guid.NewGuid());
        var service = CreateService(db, owner);

        var created = await service.CreateContractAsync(new CreateContractRequestDto
        {
            RoomId = seed.DoubleEmptyRoomA,
            RepresentativeTenantId = seed.Tenant1,
            StartDate = new DateOnly(2026, 12, 20),
            EndDate = new DateOnly(2027, 12, 20),
            MonthlyRent = 2600000,
            DepositAmount = 2600000,
            VehicleCount = 2,
            ActivateImmediately = true,
            Members = new List<CreateContractMemberInputDto>
            {
                new()
                {
                    TenantId = seed.Tenant2,
                    FullName = "Phạm Quốc Huy",
                    Relationship = "Bạn học"
                }
            }
        });

        Assert.Equal("HD-A102-202612", created.ContractCode);
        Assert.Equal("ACTIVE", created.Status);
        Assert.Equal("OCCUPIED", created.Room.RoomStatus);
        Assert.Equal(2, created.CurrentOccupants);
        Assert.Single(created.Members);

        // Kiểm chứng đồng bộ DB Room.Status == Occupied (FR-12)
        var roomInDb = await db.Rooms.IgnoreQueryFilters().FirstAsync(r => r.Id == seed.DoubleEmptyRoomA);
        Assert.Equal(RoomStatus.Occupied, roomInDb.Status);

        // Kiểm chứng tự động sinh AuditLog INSERT bất biến (NFR-11)
        var auditLogs = await db.AuditLogs.IgnoreQueryFilters().Where(a => a.EntityId == created.Id).ToListAsync();
        Assert.Contains(
            auditLogs,
            a => a.EntityName.Contains("Contract", StringComparison.OrdinalIgnoreCase) && a.Action == AuditAction.Insert);
    }

    [Fact]
    public async Task CreateDraftContract_ThenActivate_KeepsRoomEmptyUntilActivated()
    {
        var clock = new FakeDateTimeProvider();
        var ownerId = Guid.NewGuid();
        var owner = new FakeCurrentUserService { UserId = ownerId, Role = UserRole.Owner };
        await using var db = CreateDb(nameof(CreateDraftContract_ThenActivate_KeepsRoomEmptyUntilActivated), clock, owner);
        var seed = await SeedAsync(db, ownerId, Guid.NewGuid());
        var service = CreateService(db, owner);

        var draft = await service.CreateContractAsync(new CreateContractRequestDto
        {
            RoomId = seed.SingleEmptyRoomA,
            RepresentativeTenantId = seed.Tenant1,
            StartDate = new DateOnly(2026, 12, 20),
            EndDate = new DateOnly(2027, 6, 20),
            MonthlyRent = 2000000,
            DepositAmount = 2000000,
            VehicleCount = 1,
            ActivateImmediately = false
        });

        Assert.Equal("DRAFT", draft.Status);
        Assert.Equal("EMPTY", draft.Room.RoomStatus);

        var roomBefore = await db.Rooms.IgnoreQueryFilters().FirstAsync(r => r.Id == seed.SingleEmptyRoomA);
        Assert.Equal(RoomStatus.Empty, roomBefore.Status);

        var activated = await service.ActivateContractAsync(draft.Id);

        Assert.Equal("ACTIVE", activated.Status);
        Assert.Equal("OCCUPIED", activated.Room.RoomStatus);

        var roomAfter = await db.Rooms.IgnoreQueryFilters().FirstAsync(r => r.Id == seed.SingleEmptyRoomA);
        Assert.Equal(RoomStatus.Occupied, roomAfter.Status);
    }

    [Fact]
    public async Task CreateContractAsync_DepositedRoom_SucceedsAndTransitionsToOccupied()
    {
        var clock = new FakeDateTimeProvider();
        var ownerId = Guid.NewGuid();
        var owner = new FakeCurrentUserService { UserId = ownerId, Role = UserRole.Owner };
        await using var db = CreateDb(nameof(CreateContractAsync_DepositedRoom_SucceedsAndTransitionsToOccupied), clock, owner);
        var seed = await SeedAsync(db, ownerId, Guid.NewGuid());
        var service = CreateService(db, owner);

        var created = await service.CreateContractAsync(new CreateContractRequestDto
        {
            RoomId = seed.DepositedRoomA,
            RepresentativeTenantId = seed.Tenant1,
            StartDate = new DateOnly(2026, 12, 20),
            EndDate = new DateOnly(2027, 12, 20),
            MonthlyRent = 2700000,
            DepositAmount = 2700000,
            ActivateImmediately = true
        });

        Assert.Equal("ACTIVE", created.Status);
        Assert.Equal("OCCUPIED", created.Room.RoomStatus);
    }

    [Fact]
    public async Task CreateContractAsync_CapacityRuleBR10_Enforces1_2_4Limits()
    {
        var clock = new FakeDateTimeProvider();
        var ownerId = Guid.NewGuid();
        var owner = new FakeCurrentUserService { UserId = ownerId, Role = UserRole.Owner };
        await using var db = CreateDb(nameof(CreateContractAsync_CapacityRuleBR10_Enforces1_2_4Limits), clock, owner);
        var seed = await SeedAsync(db, ownerId, Guid.NewGuid());
        var service = CreateService(db, owner);

        // Phòng Đơn (max 1): thêm 1 người ở cùng (= 2) -> chặn BR-10
        var singleEx = await Assert.ThrowsAsync<BusinessRuleException>(() =>
            service.CreateContractAsync(new CreateContractRequestDto
            {
                RoomId = seed.SingleEmptyRoomA,
                RepresentativeTenantId = seed.Tenant1,
                StartDate = new DateOnly(2026, 12, 20),
                EndDate = new DateOnly(2027, 12, 20),
                MonthlyRent = 2000000,
                DepositAmount = 2000000,
                Members = new List<CreateContractMemberInputDto>
                {
                    new() { FullName = "Người thứ hai" }
                }
            }));
        Assert.Equal("BR-10", singleEx.RuleCode);

        // Phòng Đôi (max 2): thêm 2 người ở cùng (= 3) -> chặn BR-10
        var doubleEx = await Assert.ThrowsAsync<BusinessRuleException>(() =>
            service.CreateContractAsync(new CreateContractRequestDto
            {
                RoomId = seed.DoubleEmptyRoomA,
                RepresentativeTenantId = seed.Tenant1,
                StartDate = new DateOnly(2026, 12, 20),
                EndDate = new DateOnly(2027, 12, 20),
                MonthlyRent = 2600000,
                DepositAmount = 2600000,
                Members = new List<CreateContractMemberInputDto>
                {
                    new() { FullName = "Người thứ hai" },
                    new() { FullName = "Người thứ ba" }
                }
            }));
        Assert.Equal("BR-10", doubleEx.RuleCode);

        // Phòng Gia đình (max 4): thêm 3 người ở cùng (= 4) -> hợp lệ
        var familyCreated = await service.CreateContractAsync(new CreateContractRequestDto
        {
            RoomId = seed.FamilyEmptyRoomA,
            RepresentativeTenantId = seed.Tenant1,
            StartDate = new DateOnly(2026, 12, 20),
            EndDate = new DateOnly(2027, 12, 20),
            MonthlyRent = 4200000,
            DepositAmount = 4200000,
            Members = new List<CreateContractMemberInputDto>
            {
                new() { FullName = "Thành viên 1" },
                new() { FullName = "Thành viên 2" },
                new() { FullName = "Thành viên 3" }
            }
        });
        Assert.Equal(4, familyCreated.CurrentOccupants);
        Assert.Equal(3, familyCreated.Members.Count);
    }

    [Fact]
    public async Task CreateContractAsync_OccupiedOrMaintenanceRoom_ThrowsConflict()
    {
        var clock = new FakeDateTimeProvider();
        var ownerId = Guid.NewGuid();
        var owner = new FakeCurrentUserService { UserId = ownerId, Role = UserRole.Owner };
        await using var db = CreateDb(nameof(CreateContractAsync_OccupiedOrMaintenanceRoom_ThrowsConflict), clock, owner);
        var seed = await SeedAsync(db, ownerId, Guid.NewGuid());
        var service = CreateService(db, owner);

        await Assert.ThrowsAsync<ConflictException>(() =>
            service.CreateContractAsync(new CreateContractRequestDto
            {
                RoomId = seed.OccupiedRoomA,
                RepresentativeTenantId = seed.Tenant1,
                StartDate = new DateOnly(2026, 12, 20),
                EndDate = new DateOnly(2027, 12, 20),
                MonthlyRent = 2700000,
                DepositAmount = 2700000
            }));

        await Assert.ThrowsAsync<ConflictException>(() =>
            service.CreateContractAsync(new CreateContractRequestDto
            {
                RoomId = seed.MaintenanceRoomA,
                RepresentativeTenantId = seed.Tenant1,
                StartDate = new DateOnly(2026, 12, 20),
                EndDate = new DateOnly(2027, 12, 20),
                MonthlyRent = 2000000,
                DepositAmount = 2000000
            }));
    }

    [Fact]
    public async Task CreateContractAsync_InvalidDatesOrZeroRent_ThrowsValidationException()
    {
        var clock = new FakeDateTimeProvider();
        var ownerId = Guid.NewGuid();
        var owner = new FakeCurrentUserService { UserId = ownerId, Role = UserRole.Owner };
        await using var db = CreateDb(nameof(CreateContractAsync_InvalidDatesOrZeroRent_ThrowsValidationException), clock, owner);
        var seed = await SeedAsync(db, ownerId, Guid.NewGuid());
        var service = CreateService(db, owner);

        // EndDate <= StartDate
        await Assert.ThrowsAsync<ValidationException>(() =>
            service.CreateContractAsync(new CreateContractRequestDto
            {
                RoomId = seed.SingleEmptyRoomA,
                RepresentativeTenantId = seed.Tenant1,
                StartDate = new DateOnly(2026, 12, 20),
                EndDate = new DateOnly(2026, 12, 20),
                MonthlyRent = 2000000,
                DepositAmount = 2000000
            }));

        // MonthlyRent <= 0
        await Assert.ThrowsAsync<ValidationException>(() =>
            service.CreateContractAsync(new CreateContractRequestDto
            {
                RoomId = seed.SingleEmptyRoomA,
                RepresentativeTenantId = seed.Tenant1,
                StartDate = new DateOnly(2026, 12, 20),
                EndDate = new DateOnly(2027, 12, 20),
                MonthlyRent = 0,
                DepositAmount = 2000000
            }));
    }

    [Fact]
    public async Task CreateContractAsync_MemberMatchesRepresentativeTenant_ThrowsBusinessRuleException()
    {
        var clock = new FakeDateTimeProvider();
        var ownerId = Guid.NewGuid();
        var owner = new FakeCurrentUserService { UserId = ownerId, Role = UserRole.Owner };
        await using var db = CreateDb(nameof(CreateContractAsync_MemberMatchesRepresentativeTenant_ThrowsBusinessRuleException), clock, owner);
        var seed = await SeedAsync(db, ownerId, Guid.NewGuid());
        var service = CreateService(db, owner);

        var ex = await Assert.ThrowsAsync<BusinessRuleException>(() =>
            service.CreateContractAsync(new CreateContractRequestDto
            {
                RoomId = seed.DoubleEmptyRoomA,
                RepresentativeTenantId = seed.Tenant1,
                StartDate = new DateOnly(2026, 12, 20),
                EndDate = new DateOnly(2027, 12, 20),
                MonthlyRent = 2600000,
                DepositAmount = 2600000,
                Members = new List<CreateContractMemberInputDto>
                {
                    new() { TenantId = seed.Tenant1, FullName = "Nguyễn Văn Minh" }
                }
            }));

        Assert.Equal("BR-12", ex.RuleCode);
    }

    [Fact]
    public async Task CreateContractAsync_SameRoomSameMonth_GeneratesUniqueSuffixedContractCode()
    {
        var clock = new FakeDateTimeProvider();
        var ownerId = Guid.NewGuid();
        var owner = new FakeCurrentUserService { UserId = ownerId, Role = UserRole.Owner };
        await using var db = CreateDb(nameof(CreateContractAsync_SameRoomSameMonth_GeneratesUniqueSuffixedContractCode), clock, owner);
        var seed = await SeedAsync(db, ownerId, Guid.NewGuid());
        var service = CreateService(db, owner);

        var firstDraft = await service.CreateContractAsync(new CreateContractRequestDto
        {
            RoomId = seed.SingleEmptyRoomA,
            RepresentativeTenantId = seed.Tenant1,
            StartDate = new DateOnly(2026, 12, 20),
            EndDate = new DateOnly(2027, 6, 20),
            MonthlyRent = 2000000,
            DepositAmount = 2000000,
            ActivateImmediately = false
        });

        var secondDraft = await service.CreateContractAsync(new CreateContractRequestDto
        {
            RoomId = seed.SingleEmptyRoomA,
            RepresentativeTenantId = seed.Tenant2,
            StartDate = new DateOnly(2026, 12, 25),
            EndDate = new DateOnly(2027, 6, 25),
            MonthlyRent = 2100000,
            DepositAmount = 2100000,
            ActivateImmediately = false
        });

        Assert.Equal("HD-A101-202612", firstDraft.ContractCode);
        Assert.Equal("HD-A101-202612-02", secondDraft.ContractCode);
    }

    [Fact]
    public async Task ManagerScopeBR14_CannotListCreateOrViewOtherBuildingContracts()
    {
        var clock = new FakeDateTimeProvider();
        var ownerId = Guid.NewGuid();
        var managerAId = Guid.NewGuid();
        var dbName = nameof(ManagerScopeBR14_CannotListCreateOrViewOtherBuildingContracts);

        SeededData seed;
        Guid contractBId;
        await using (var ownerDb = CreateDb(dbName, clock, new FakeCurrentUserService { UserId = ownerId, Role = UserRole.Owner }))
        {
            seed = await SeedAsync(ownerDb, ownerId, managerAId);
            var ownerService = CreateService(ownerDb, new FakeCurrentUserService { UserId = ownerId, Role = UserRole.Owner });
            var contractB = await ownerService.CreateContractAsync(new CreateContractRequestDto
            {
                RoomId = seed.EmptyRoomB,
                RepresentativeTenantId = seed.Tenant1,
                StartDate = new DateOnly(2026, 12, 20),
                EndDate = new DateOnly(2027, 12, 20),
                MonthlyRent = 2900000,
                DepositAmount = 2900000,
                ActivateImmediately = false
            });
            contractBId = contractB.Id;
        }

        var managerA = new FakeCurrentUserService
        {
            UserId = managerAId,
            Role = UserRole.Manager,
            AssignedBuildingIds = new[] { seed.BuildingA }
        };
        await using var managerDb = CreateDb(dbName, clock, managerA);
        var managerService = CreateService(managerDb, managerA);

        // Danh sách Manager A không thấy hợp đồng ở Dãy B
        var list = await managerService.GetContractsAsync(new ContractListQueryDto());
        Assert.Equal(0, list.TotalCount);

        // Lọc trực tiếp BuildingB -> 403 Forbidden
        await Assert.ThrowsAsync<ForbiddenAccessException>(() =>
            managerService.GetContractsAsync(new ContractListQueryDto { BuildingId = seed.BuildingB }));

        // Xem chi tiết hợp đồng Dãy B -> 403 Forbidden
        await Assert.ThrowsAsync<ForbiddenAccessException>(() =>
            managerService.GetContractByIdAsync(contractBId));

        // Kích hoạt hợp đồng Dãy B -> 403 Forbidden
        await Assert.ThrowsAsync<ForbiddenAccessException>(() =>
            managerService.ActivateContractAsync(contractBId));

        // Tạo hợp đồng trên phòng Dãy B -> 403 Forbidden
        await Assert.ThrowsAsync<ForbiddenAccessException>(() =>
            managerService.CreateContractAsync(new CreateContractRequestDto
            {
                RoomId = seed.EmptyRoomB,
                RepresentativeTenantId = seed.Tenant2,
                StartDate = new DateOnly(2026, 12, 20),
                EndDate = new DateOnly(2027, 12, 20),
                MonthlyRent = 2900000,
                DepositAmount = 2900000
            }));
    }

    [Fact]
    public async Task ActivateContractAsync_AlreadyActiveOrRoomTaken_ThrowsErrors()
    {
        var clock = new FakeDateTimeProvider();
        var ownerId = Guid.NewGuid();
        var owner = new FakeCurrentUserService { UserId = ownerId, Role = UserRole.Owner };
        await using var db = CreateDb(nameof(ActivateContractAsync_AlreadyActiveOrRoomTaken_ThrowsErrors), clock, owner);
        var seed = await SeedAsync(db, ownerId, Guid.NewGuid());
        var service = CreateService(db, owner);

        var draft1 = await service.CreateContractAsync(new CreateContractRequestDto
        {
            RoomId = seed.SingleEmptyRoomA,
            RepresentativeTenantId = seed.Tenant1,
            StartDate = new DateOnly(2026, 12, 20),
            EndDate = new DateOnly(2027, 6, 20),
            MonthlyRent = 2000000,
            DepositAmount = 2000000,
            ActivateImmediately = false
        });

        var draft2 = await service.CreateContractAsync(new CreateContractRequestDto
        {
            RoomId = seed.SingleEmptyRoomA,
            RepresentativeTenantId = seed.Tenant2,
            StartDate = new DateOnly(2026, 12, 21),
            EndDate = new DateOnly(2027, 6, 21),
            MonthlyRent = 2000000,
            DepositAmount = 2000000,
            ActivateImmediately = false
        });

        // Kích hoạt draft1 thành công
        await service.ActivateContractAsync(draft1.Id);

        // Kích hoạt lại draft1 (đã ACTIVE) -> 400 BusinessRuleException
        await Assert.ThrowsAsync<BusinessRuleException>(() => service.ActivateContractAsync(draft1.Id));

        // Kích hoạt draft2 trên cùng phòng đã bị draft1 chiếm -> 409 ConflictException
        await Assert.ThrowsAsync<ConflictException>(() => service.ActivateContractAsync(draft2.Id));
    }

    [Fact]
    public async Task TenantRole_CallingAdminContractCreation_ThrowsForbidden()
    {
        var clock = new FakeDateTimeProvider();
        var tenantUser = new FakeCurrentUserService { UserId = Guid.NewGuid(), Role = UserRole.Tenant };
        await using var db = CreateDb(nameof(TenantRole_CallingAdminContractCreation_ThrowsForbidden), clock, tenantUser);
        var service = CreateService(db, tenantUser);

        await Assert.ThrowsAsync<ForbiddenAccessException>(() =>
            service.CreateContractAsync(new CreateContractRequestDto
            {
                RoomId = Guid.NewGuid(),
                RepresentativeTenantId = Guid.NewGuid(),
                StartDate = new DateOnly(2026, 12, 20),
                EndDate = new DateOnly(2027, 12, 20),
                MonthlyRent = 2500000,
                DepositAmount = 2500000
            }));
    }
}
