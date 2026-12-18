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

public class ContractRenewAndTerminateTests
{
    private sealed class FakeDateTimeProvider : IDateTimeProvider
    {
        public DateTimeOffset Current { get; set; } = new(2026, 12, 22, 10, 0, 0, TimeSpan.FromHours(7));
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

    private sealed record SeedData(
        Guid OwnerId,
        Guid ManagerAId,
        Guid TenantUserId,
        Guid BuildingA,
        Guid BuildingB,
        Guid RoomA101,
        Guid RoomA102,
        Guid RoomB201,
        Guid ActiveContractA,
        Guid ExpiredContractA,
        Guid DraftContractA,
        Guid TerminatedContractA,
        Guid ActiveContractB);

    private static async Task<SeedData> SeedAsync(AppDbContext db)
    {
        var ownerId = Guid.NewGuid();
        var managerAId = Guid.NewGuid();
        var tenantUserId = Guid.NewGuid();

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
            RoomType = RoomType.Double,
            AreaSquareMeters = 24,
            BasePrice = 3000000m,
            MaxOccupants = 2,
            Status = RoomStatus.Occupied
        };
        var roomA102 = new Room
        {
            Id = Guid.NewGuid(),
            BuildingId = buildingA.Id,
            RoomNumber = "A102",
            RoomType = RoomType.Single,
            AreaSquareMeters = 18,
            BasePrice = 2200000m,
            MaxOccupants = 1,
            Status = RoomStatus.Empty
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
            UserId = tenantUserId,
            FullName = "Nguyễn Văn An",
            IdentityNumber = "079201001122",
            PhoneNumber = "0901234567",
            Email = "an.nguyen@mbhms.vn"
        };
        var tenant2 = new Tenant
        {
            Id = Guid.NewGuid(),
            FullName = "Trần Thị Bình",
            IdentityNumber = "079201009988",
            PhoneNumber = "0908889999",
            Email = "binh.tran@mbhms.vn"
        };

        var activeContractA = new Contract
        {
            Id = Guid.NewGuid(),
            ContractCode = "HD-A101-202601",
            RoomId = roomA101.Id,
            RepresentativeTenantId = tenant1.Id,
            StartDate = new DateOnly(2026, 1, 1),
            EndDate = new DateOnly(2026, 12, 31),
            MonthlyRent = 3000000m,
            DepositAmount = 3000000m,
            VehicleCount = 2,
            Status = ContractStatus.Active,
            Members = new List<ContractMember>
            {
                new()
                {
                    Id = Guid.NewGuid(),
                    FullName = "Lê Hoàng Nam",
                    IdentityNumber = "079201003344",
                    PhoneNumber = "0912345678",
                    Relationship = "Bạn cùng phòng",
                    JoinedAt = new DateOnly(2026, 1, 1)
                }
            }
        };

        var expiredContractA = new Contract
        {
            Id = Guid.NewGuid(),
            ContractCode = "HD-A102-202501",
            RoomId = roomA102.Id,
            RepresentativeTenantId = tenant2.Id,
            StartDate = new DateOnly(2025, 1, 1),
            EndDate = new DateOnly(2025, 12, 31),
            MonthlyRent = 2200000m,
            DepositAmount = 2200000m,
            VehicleCount = 1,
            Status = ContractStatus.Expired
        };

        var draftContractA = new Contract
        {
            Id = Guid.NewGuid(),
            ContractCode = "HD-A102-202606",
            RoomId = roomA102.Id,
            RepresentativeTenantId = tenant2.Id,
            StartDate = new DateOnly(2026, 6, 1),
            EndDate = new DateOnly(2027, 5, 31),
            MonthlyRent = 2200000m,
            DepositAmount = 2200000m,
            VehicleCount = 0,
            Status = ContractStatus.Draft
        };

        var terminatedContractA = new Contract
        {
            Id = Guid.NewGuid(),
            ContractCode = "HD-A102-202401",
            RoomId = roomA102.Id,
            RepresentativeTenantId = tenant2.Id,
            StartDate = new DateOnly(2024, 1, 1),
            EndDate = new DateOnly(2024, 12, 31),
            ActualEndDate = new DateOnly(2024, 10, 15),
            MonthlyRent = 2000000m,
            DepositAmount = 2000000m,
            RefundedDepositAmount = 1000000m,
            TerminationReason = "Chuyển công tác",
            VehicleCount = 0,
            Status = ContractStatus.Terminated
        };

        var activeContractB = new Contract
        {
            Id = Guid.NewGuid(),
            ContractCode = "HD-B201-202601",
            RoomId = roomB201.Id,
            RepresentativeTenantId = tenant2.Id,
            StartDate = new DateOnly(2026, 1, 1),
            EndDate = new DateOnly(2026, 12, 31),
            MonthlyRent = 3500000m,
            DepositAmount = 3500000m,
            VehicleCount = 1,
            Status = ContractStatus.Active
        };

        db.Buildings.AddRange(buildingA, buildingB);
        db.Rooms.AddRange(roomA101, roomA102, roomB201);
        db.Tenants.AddRange(tenant1, tenant2);
        db.Contracts.AddRange(activeContractA, expiredContractA, draftContractA, terminatedContractA, activeContractB);
        await db.SaveChangesAsync();

        return new SeedData(
            ownerId,
            managerAId,
            tenantUserId,
            buildingA.Id,
            buildingB.Id,
            roomA101.Id,
            roomA102.Id,
            roomB201.Id,
            activeContractA.Id,
            expiredContractA.Id,
            draftContractA.Id,
            terminatedContractA.Id,
            activeContractB.Id);
    }

    [Fact]
    public async Task RenewContractAsync_ActiveContract_LinksPreviousCopiesMembersExpiresOldAndLogsAudit()
    {
        var clock = new FakeDateTimeProvider();
        var owner = new FakeCurrentUserService { UserId = Guid.NewGuid(), Email = "owner@mbhms.vn", Role = UserRole.Owner };
        await using var db = CreateDb(nameof(RenewContractAsync_ActiveContract_LinksPreviousCopiesMembersExpiresOldAndLogsAudit), clock, owner);
        var seed = await SeedAsync(db);
        var service = CreateService(db, owner);

        var renewed = await service.RenewContractAsync(seed.ActiveContractA, new RenewContractRequestDto
        {
            NewStartDate = new DateOnly(2027, 1, 1),
            NewEndDate = new DateOnly(2027, 12, 31),
            NewMonthlyRent = 3200000m,
            NewDepositAmount = 3000000m,
            VehicleCount = 2,
            CopyMembers = true
        });

        Assert.Equal("ACTIVE", renewed.Status);
        Assert.Equal("HD-A101-202701", renewed.ContractCode);
        Assert.Equal(seed.ActiveContractA, renewed.PreviousContractId);
        Assert.Equal("HD-A101-202601", renewed.PreviousContractCode);
        Assert.Single(renewed.Members);
        Assert.Equal("Lê Hoàng Nam", renewed.Members[0].FullName);
        Assert.Equal(new DateOnly(2027, 1, 1), renewed.Members[0].JoinedAt);

        var oldContractInDb = await db.Contracts.IgnoreQueryFilters().FirstAsync(c => c.Id == seed.ActiveContractA);
        Assert.Equal(ContractStatus.Expired, oldContractInDb.Status);

        var roomInDb = await db.Rooms.IgnoreQueryFilters().FirstAsync(r => r.Id == seed.RoomA101);
        Assert.Equal(RoomStatus.Occupied, roomInDb.Status);

        // Kiểm tra Detail của hợp đồng cũ đã hiển thị liên kết sang kỳ kế tiếp
        var oldDetail = await service.GetContractByIdAsync(seed.ActiveContractA);
        Assert.Equal(renewed.Id, oldDetail.RenewedContractId);
        Assert.Equal(renewed.ContractCode, oldDetail.RenewedContractCode);

        // NFR-11: AuditLogs ghi nhận cả INSERT hợp đồng mới và UPDATE hợp đồng cũ
        var auditLogs = await db.AuditLogs.Where(a => a.EntityName == nameof(Contract)).ToListAsync();
        Assert.Contains(auditLogs, a => a.EntityId == renewed.Id && a.Action == AuditAction.Insert);
        Assert.Contains(auditLogs, a => a.EntityId == seed.ActiveContractA && a.Action == AuditAction.Update);
    }

    [Fact]
    public async Task RenewContractAsync_ExpiredContract_SucceedsAndSetsRoomOccupied()
    {
        var clock = new FakeDateTimeProvider();
        var owner = new FakeCurrentUserService { UserId = Guid.NewGuid(), Email = "owner@mbhms.vn", Role = UserRole.Owner };
        await using var db = CreateDb(nameof(RenewContractAsync_ExpiredContract_SucceedsAndSetsRoomOccupied), clock, owner);
        var seed = await SeedAsync(db);
        var service = CreateService(db, owner);

        var renewed = await service.RenewContractAsync(seed.ExpiredContractA, new RenewContractRequestDto
        {
            NewStartDate = new DateOnly(2026, 1, 1),
            NewEndDate = new DateOnly(2026, 12, 31),
            NewMonthlyRent = 2300000m,
            NewDepositAmount = 2200000m,
            VehicleCount = 1,
            CopyMembers = false
        });

        Assert.Equal("ACTIVE", renewed.Status);
        Assert.Equal(seed.ExpiredContractA, renewed.PreviousContractId);

        var roomA102 = await db.Rooms.IgnoreQueryFilters().FirstAsync(r => r.Id == seed.RoomA102);
        Assert.Equal(RoomStatus.Occupied, roomA102.Status);
    }

    [Fact]
    public async Task RenewContractAsync_TerminatedOrDraftOrOverlappingDate_ThrowsBusinessRuleException()
    {
        var clock = new FakeDateTimeProvider();
        var owner = new FakeCurrentUserService { UserId = Guid.NewGuid(), Email = "owner@mbhms.vn", Role = UserRole.Owner };
        await using var db = CreateDb(nameof(RenewContractAsync_TerminatedOrDraftOrOverlappingDate_ThrowsBusinessRuleException), clock, owner);
        var seed = await SeedAsync(db);
        var service = CreateService(db, owner);

        // Chặn gia hạn hợp đồng đã TERMINATED
        var terminatedEx = await Assert.ThrowsAsync<BusinessRuleException>(() =>
            service.RenewContractAsync(seed.TerminatedContractA, new RenewContractRequestDto
            {
                NewStartDate = new DateOnly(2025, 1, 1),
                NewEndDate = new DateOnly(2025, 12, 31),
                NewMonthlyRent = 2200000m,
                NewDepositAmount = 2200000m,
                VehicleCount = 0
            }));
        Assert.Equal("FR-10", terminatedEx.RuleCode);

        // Chặn gia hạn hợp đồng đang DRAFT
        var draftEx = await Assert.ThrowsAsync<BusinessRuleException>(() =>
            service.RenewContractAsync(seed.DraftContractA, new RenewContractRequestDto
            {
                NewStartDate = new DateOnly(2027, 6, 1),
                NewEndDate = new DateOnly(2028, 5, 31),
                NewMonthlyRent = 2200000m,
                NewDepositAmount = 2200000m,
                VehicleCount = 0
            }));
        Assert.Equal("FR-10", draftEx.RuleCode);

        // Chặn ngày bắt đầu kỳ mới <= ngày kết thúc hợp đồng cũ (chồng lấn ngày)
        var overlapEx = await Assert.ThrowsAsync<BusinessRuleException>(() =>
            service.RenewContractAsync(seed.ActiveContractA, new RenewContractRequestDto
            {
                NewStartDate = new DateOnly(2026, 12, 31),
                NewEndDate = new DateOnly(2027, 12, 31),
                NewMonthlyRent = 3000000m,
                NewDepositAmount = 3000000m,
                VehicleCount = 1
            }));
        Assert.Equal("FR-10", overlapEx.RuleCode);
    }

    [Fact]
    public async Task RenewContractAsync_AlreadyRenewedContract_ThrowsConflictException()
    {
        var clock = new FakeDateTimeProvider();
        var owner = new FakeCurrentUserService { UserId = Guid.NewGuid(), Email = "owner@mbhms.vn", Role = UserRole.Owner };
        await using var db = CreateDb(nameof(RenewContractAsync_AlreadyRenewedContract_ThrowsConflictException), clock, owner);
        var seed = await SeedAsync(db);
        var service = CreateService(db, owner);

        await service.RenewContractAsync(seed.ActiveContractA, new RenewContractRequestDto
        {
            NewStartDate = new DateOnly(2027, 1, 1),
            NewEndDate = new DateOnly(2027, 12, 31),
            NewMonthlyRent = 3100000m,
            NewDepositAmount = 3000000m,
            VehicleCount = 1
        });

        var conflict = await Assert.ThrowsAsync<ConflictException>(() =>
            service.RenewContractAsync(seed.ActiveContractA, new RenewContractRequestDto
            {
                NewStartDate = new DateOnly(2027, 1, 2),
                NewEndDate = new DateOnly(2027, 12, 31),
                NewMonthlyRent = 3100000m,
                NewDepositAmount = 3000000m,
                VehicleCount = 1
            }));

        Assert.Equal("FR-10", conflict.RuleCode);
    }

    [Fact]
    public async Task TerminateContractAsync_NoticeExactly30Days_RefundsFullDepositAndSetsRoomEmpty()
    {
        var clock = new FakeDateTimeProvider();
        var owner = new FakeCurrentUserService { UserId = Guid.NewGuid(), Email = "owner@mbhms.vn", Role = UserRole.Owner };
        await using var db = CreateDb(nameof(TerminateContractAsync_NoticeExactly30Days_RefundsFullDepositAndSetsRoomEmpty), clock, owner);
        var seed = await SeedAsync(db);
        var service = CreateService(db, owner);

        var result = await service.TerminateContractAsync(seed.ActiveContractA, new TerminateContractRequestDto
        {
            NoticeDate = new DateOnly(2026, 7, 1),
            ActualEndDate = new DateOnly(2026, 7, 31), // Đúng 30 ngày
            TerminationReason = "Hoàn thành kỳ thực tập và chuyển nơi ở",
            NextRoomStatus = "EMPTY"
        });

        Assert.Equal("TERMINATED", result.Status);
        Assert.Equal(30, result.NoticeDays);
        Assert.False(result.PenaltyApplied);
        Assert.Equal(0m, result.PenaltyRate);
        Assert.Equal(0m, result.ForfeitedAmount);
        Assert.Equal(3000000m, result.RefundedDepositAmount);
        Assert.Equal("EMPTY", result.RoomNewStatus);

        var contractInDb = await db.Contracts.IgnoreQueryFilters().FirstAsync(c => c.Id == seed.ActiveContractA);
        Assert.Equal(ContractStatus.Terminated, contractInDb.Status);
        Assert.Equal(3000000m, contractInDb.RefundedDepositAmount);
        Assert.Equal(new DateOnly(2026, 7, 31), contractInDb.ActualEndDate);

        var roomInDb = await db.Rooms.IgnoreQueryFilters().FirstAsync(r => r.Id == seed.RoomA101);
        Assert.Equal(RoomStatus.Empty, roomInDb.Status);
    }

    [Fact]
    public async Task TerminateContractAsync_Notice45Days_RefundsFullDepositAndSetsRoomMaintenance()
    {
        var clock = new FakeDateTimeProvider();
        var owner = new FakeCurrentUserService { UserId = Guid.NewGuid(), Email = "owner@mbhms.vn", Role = UserRole.Owner };
        await using var db = CreateDb(nameof(TerminateContractAsync_Notice45Days_RefundsFullDepositAndSetsRoomMaintenance), clock, owner);
        var seed = await SeedAsync(db);
        var service = CreateService(db, owner);

        var result = await service.TerminateContractAsync(seed.ActiveContractA, new TerminateContractRequestDto
        {
            NoticeDate = new DateOnly(2026, 6, 1),
            ActualEndDate = new DateOnly(2026, 7, 16), // 45 ngày
            TerminationReason = "Trả phòng sớm để chủ trọ bảo trì điều hòa",
            NextRoomStatus = "MAINTENANCE"
        });

        Assert.Equal(45, result.NoticeDays);
        Assert.False(result.PenaltyApplied);
        Assert.Equal(3000000m, result.RefundedDepositAmount);
        Assert.Equal("MAINTENANCE", result.RoomNewStatus);

        var roomInDb = await db.Rooms.IgnoreQueryFilters().FirstAsync(r => r.Id == seed.RoomA101);
        Assert.Equal(RoomStatus.Maintenance, roomInDb.Status);
    }

    [Theory]
    [InlineData(29)]
    [InlineData(16)]
    public async Task TerminateContractAsync_NoticeLessThan30Days_Deducts50PercentDepositAndLogsAudit(int noticeDays)
    {
        var clock = new FakeDateTimeProvider();
        var owner = new FakeCurrentUserService { UserId = Guid.NewGuid(), Email = "owner@mbhms.vn", Role = UserRole.Owner };
        await using var db = CreateDb($"{nameof(TerminateContractAsync_NoticeLessThan30Days_Deducts50PercentDepositAndLogsAudit)}_{noticeDays}", clock, owner);
        var seed = await SeedAsync(db);
        var service = CreateService(db, owner);

        var noticeDate = new DateOnly(2026, 8, 1);
        var actualEndDate = noticeDate.AddDays(noticeDays);

        var result = await service.TerminateContractAsync(seed.ActiveContractA, new TerminateContractRequestDto
        {
            NoticeDate = noticeDate,
            ActualEndDate = actualEndDate,
            TerminationReason = "Chuyển công tác đột xuất không kịp báo trước 30 ngày",
            NextRoomStatus = "EMPTY"
        });

        Assert.Equal("TERMINATED", result.Status);
        Assert.Equal(noticeDays, result.NoticeDays);
        Assert.True(result.PenaltyApplied);
        Assert.Equal(0.50m, result.PenaltyRate);
        Assert.Equal(1500000m, result.ForfeitedAmount);
        Assert.Equal(1500000m, result.RefundedDepositAmount);
        Assert.Equal(result.DepositAmount, result.ForfeitedAmount + result.RefundedDepositAmount);

        var auditLogs = await db.AuditLogs
            .Where(a => a.EntityName == nameof(Contract) && a.EntityId == seed.ActiveContractA)
            .ToListAsync();
        Assert.Contains(auditLogs, a => a.Action == AuditAction.Update);
    }

    [Fact]
    public async Task TerminateContractAsync_NonActiveContract_ThrowsBusinessRuleException()
    {
        var clock = new FakeDateTimeProvider();
        var owner = new FakeCurrentUserService { UserId = Guid.NewGuid(), Email = "owner@mbhms.vn", Role = UserRole.Owner };
        await using var db = CreateDb(nameof(TerminateContractAsync_NonActiveContract_ThrowsBusinessRuleException), clock, owner);
        var seed = await SeedAsync(db);
        var service = CreateService(db, owner);

        var ex = await Assert.ThrowsAsync<BusinessRuleException>(() =>
            service.TerminateContractAsync(seed.ExpiredContractA, new TerminateContractRequestDto
            {
                NoticeDate = new DateOnly(2026, 8, 1),
                ActualEndDate = new DateOnly(2026, 8, 31),
                TerminationReason = "Thử chấm dứt hợp đồng đã hết hạn",
                NextRoomStatus = "EMPTY"
            }));

        Assert.Equal("FR-11", ex.RuleCode);
    }

    [Fact]
    public async Task TerminateContractAsync_InvalidInput_ThrowsValidationException()
    {
        var clock = new FakeDateTimeProvider();
        var owner = new FakeCurrentUserService { UserId = Guid.NewGuid(), Email = "owner@mbhms.vn", Role = UserRole.Owner };
        await using var db = CreateDb(nameof(TerminateContractAsync_InvalidInput_ThrowsValidationException), clock, owner);
        var seed = await SeedAsync(db);
        var service = CreateService(db, owner);

        // Thiếu lý do chấm dứt
        await Assert.ThrowsAsync<ValidationException>(() =>
            service.TerminateContractAsync(seed.ActiveContractA, new TerminateContractRequestDto
            {
                NoticeDate = new DateOnly(2026, 8, 1),
                ActualEndDate = new DateOnly(2026, 8, 31),
                TerminationReason = "  ",
                NextRoomStatus = "EMPTY"
            }));

        // ActualEndDate < NoticeDate
        await Assert.ThrowsAsync<ValidationException>(() =>
            service.TerminateContractAsync(seed.ActiveContractA, new TerminateContractRequestDto
            {
                NoticeDate = new DateOnly(2026, 8, 20),
                ActualEndDate = new DateOnly(2026, 8, 10),
                TerminationReason = "Lý do hợp lệ",
                NextRoomStatus = "EMPTY"
            }));

        // NextRoomStatus không hợp lệ (OCCUPIED)
        await Assert.ThrowsAsync<ValidationException>(() =>
            service.TerminateContractAsync(seed.ActiveContractA, new TerminateContractRequestDto
            {
                NoticeDate = new DateOnly(2026, 8, 1),
                ActualEndDate = new DateOnly(2026, 8, 31),
                TerminationReason = "Lý do hợp lệ",
                NextRoomStatus = "OCCUPIED"
            }));
    }

    [Fact]
    public async Task ManagerBuildingA_CannotRenewOrTerminateBuildingBContract_ThrowsForbidden()
    {
        var clock = new FakeDateTimeProvider();
        var seedUser = new FakeCurrentUserService { UserId = Guid.NewGuid(), Email = "seed@mbhms.vn", Role = UserRole.Owner };
        await using var db = CreateDb(nameof(ManagerBuildingA_CannotRenewOrTerminateBuildingBContract_ThrowsForbidden), clock, seedUser);
        var seed = await SeedAsync(db);

        var managerA = new FakeCurrentUserService
        {
            UserId = seed.ManagerAId,
            Email = "managerA@mbhms.vn",
            Role = UserRole.Manager,
            AssignedBuildingIds = new[] { seed.BuildingA }
        };
        var service = CreateService(db, managerA);

        await Assert.ThrowsAsync<ForbiddenAccessException>(() =>
            service.RenewContractAsync(seed.ActiveContractB, new RenewContractRequestDto
            {
                NewStartDate = new DateOnly(2027, 1, 1),
                NewEndDate = new DateOnly(2027, 12, 31),
                NewMonthlyRent = 3500000m,
                NewDepositAmount = 3500000m,
                VehicleCount = 1
            }));

        await Assert.ThrowsAsync<ForbiddenAccessException>(() =>
            service.TerminateContractAsync(seed.ActiveContractB, new TerminateContractRequestDto
            {
                NoticeDate = new DateOnly(2026, 8, 1),
                ActualEndDate = new DateOnly(2026, 8, 31),
                TerminationReason = "Cố chấm dứt hợp đồng chéo dãy",
                NextRoomStatus = "EMPTY"
            }));
    }

    [Fact]
    public async Task TenantRole_CannotRenewOrTerminateOwnContract_ThrowsForbidden()
    {
        var clock = new FakeDateTimeProvider();
        var seedUser = new FakeCurrentUserService { UserId = Guid.NewGuid(), Email = "seed@mbhms.vn", Role = UserRole.Owner };
        await using var db = CreateDb(nameof(TenantRole_CannotRenewOrTerminateOwnContract_ThrowsForbidden), clock, seedUser);
        var seed = await SeedAsync(db);

        var tenant = new FakeCurrentUserService
        {
            UserId = seed.TenantUserId,
            Email = "an.nguyen@mbhms.vn",
            Role = UserRole.Tenant
        };
        var service = CreateService(db, tenant);

        await Assert.ThrowsAsync<ForbiddenAccessException>(() =>
            service.RenewContractAsync(seed.ActiveContractA, new RenewContractRequestDto
            {
                NewStartDate = new DateOnly(2027, 1, 1),
                NewEndDate = new DateOnly(2027, 12, 31),
                NewMonthlyRent = 3000000m,
                NewDepositAmount = 3000000m,
                VehicleCount = 1
            }));

        await Assert.ThrowsAsync<ForbiddenAccessException>(() =>
            service.TerminateContractAsync(seed.ActiveContractA, new TerminateContractRequestDto
            {
                NoticeDate = new DateOnly(2026, 8, 1),
                ActualEndDate = new DateOnly(2026, 8, 31),
                TerminationReason = "Khách thuê tự ý gọi chấm dứt",
                NextRoomStatus = "EMPTY"
            }));
    }
}
