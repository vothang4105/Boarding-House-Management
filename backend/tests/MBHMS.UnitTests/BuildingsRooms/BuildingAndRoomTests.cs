using System.Reflection;
using MBHMS.Application.Common.Interfaces;
using MBHMS.Application.Features.Buildings.DTOs;
using MBHMS.Application.Features.Buildings.Validators;
using MBHMS.Application.Features.Rooms.DTOs;
using MBHMS.Application.Features.Rooms.Validators;
using MBHMS.Domain.Common;
using MBHMS.Domain.Entities;
using MBHMS.Domain.Enums;
using MBHMS.Domain.Exceptions;
using MBHMS.Infrastructure.Persistence;
using MBHMS.Infrastructure.Persistence.Interceptors;
using MBHMS.Infrastructure.Services;
using MBHMS.WebApi.Controllers;
using Microsoft.AspNetCore.Authorization;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Xunit;

namespace MBHMS.UnitTests.BuildingsRooms;

public class BuildingAndRoomTests
{
    private sealed class FakeDateTimeProvider : IDateTimeProvider
    {
        public DateTimeOffset Current { get; set; } = new(2026, 12, 18, 11, 0, 0, TimeSpan.FromHours(7));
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

    private static AppDbContext CreateDb(
        string dbName,
        IDateTimeProvider clock,
        ICurrentUserService currentUser)
    {
        var options = new DbContextOptionsBuilder<AppDbContext>()
            .UseInMemoryDatabase(dbName)
            .Options;
        return new AppDbContext(
            options,
            new AuditableEntitySaveChangesInterceptor(clock),
            currentUser);
    }

    private sealed class NoOpStorageService : IStorageService
    {
        public Task<string> UploadPublicFileAsync(string bucketName, string fileName, Stream content, string contentType, CancellationToken cancellationToken = default)
            => Task.FromResult($"https://example.supabase.co/storage/v1/object/public/{bucketName}/{fileName}");
        public Task<string> UploadPrivateFileAsync(string bucketName, string fileName, Stream content, string contentType, CancellationToken cancellationToken = default)
            => Task.FromResult(fileName);
        public Task<string> GetSignedUrlAsync(string bucketName, string fileName, int expirySeconds = 3600, CancellationToken cancellationToken = default)
            => Task.FromResult($"https://example.supabase.co/storage/v1/object/sign/{bucketName}/{fileName}");
        public Task DeleteFileAsync(string bucketName, string fileName, CancellationToken cancellationToken = default)
            => Task.CompletedTask;
    }

    private static BuildingService CreateBuildingService(AppDbContext db) => new(
        db,
        new CreateBuildingRequestValidator(),
        new UpdateBuildingRequestValidator());

    private static RoomService CreateRoomService(AppDbContext db, ICurrentUserService currentUser) => new(
        db,
        currentUser,
        new NoOpStorageService(),
        new FakeDateTimeProvider(),
        new ConfigurationBuilder().Build(),
        new CreateRoomRequestValidator(),
        new UpdateRoomRequestValidator(),
        new UpdateRoomStatusRequestValidator());

    [Fact]
    public void BuildingsController_WriteEndpoints_RequireOwnerOnlyPolicy_NFR05()
    {
        var writeMethods = new[]
        {
            nameof(BuildingsController.CreateBuilding),
            nameof(BuildingsController.UpdateBuilding),
            nameof(BuildingsController.DeleteBuilding)
        };

        foreach (var methodName in writeMethods)
        {
            var method = typeof(BuildingsController).GetMethod(methodName);
            Assert.NotNull(method);
            var attr = method!.GetCustomAttribute<AuthorizeAttribute>();
            Assert.NotNull(attr);
            Assert.Equal("OwnerOnly", attr!.Policy);
        }
    }

    [Fact]
    public async Task BuildingService_OwnerCrudAndDuplicateNameCheck_FR01()
    {
        var clock = new FakeDateTimeProvider();
        var ownerId = Guid.NewGuid();
        var ownerCtx = new FakeCurrentUserService { UserId = ownerId, Role = UserRole.Owner };

        await using var db = CreateDb(Guid.NewGuid().ToString(), clock, ownerCtx);
        db.Users.Add(new User { Id = ownerId, Email = "owner@mbhms.vn", PasswordHash = "h", FullName = "Nguyễn Thị Lan", PhoneNumber = "0909123456", Role = UserRole.Owner });
        await db.SaveChangesAsync();

        var service = CreateBuildingService(db);

        // Tạo dãy mới
        var created = await service.CreateBuildingAsync(ownerId, new CreateBuildingRequestDto
        {
            Name = "Dãy A - Khu ĐHQG",
            Address = "128 Võ Văn Ngân, Thủ Đức",
            TotalRooms = 24
        });
        Assert.Equal("Dãy A - Khu ĐHQG", created.Name);
        Assert.Equal(ownerId, created.ManagerId);

        // Trùng tên -> 409 Conflict
        await Assert.ThrowsAsync<ConflictException>(() => service.CreateBuildingAsync(ownerId, new CreateBuildingRequestDto
        {
            Name = "dãy a - khu đhqg",
            Address = "Địa chỉ khác",
            TotalRooms = 10
        }));

        // Cập nhật thành công
        var updated = await service.UpdateBuildingAsync(ownerId, created.Id, new UpdateBuildingRequestDto
        {
            Name = "Dãy A - Cơ sở chính",
            Address = "128 Võ Văn Ngân, TP. Thủ Đức",
            TotalRooms = 26,
            ManagerId = ownerId
        });
        Assert.Equal("Dãy A - Cơ sở chính", updated.Name);
        Assert.Equal(26, updated.TotalRooms);

        // Xóa mềm dãy trống thành công
        await service.DeleteBuildingAsync(created.Id);
        var remaining = await service.GetBuildingsAsync();
        Assert.Empty(remaining);
    }

    [Fact]
    public async Task BuildingService_DeleteBuildingWithOccupiedRoom_ThrowsBusinessRuleException_FR01()
    {
        var clock = new FakeDateTimeProvider();
        var ownerId = Guid.NewGuid();
        var buildingId = Guid.NewGuid();
        var ownerCtx = new FakeCurrentUserService { UserId = ownerId, Role = UserRole.Owner };

        await using var db = CreateDb(Guid.NewGuid().ToString(), clock, ownerCtx);
        db.Users.Add(new User { Id = ownerId, Email = "owner@mbhms.vn", PasswordHash = "h", FullName = "Chủ trọ", PhoneNumber = "0909123456", Role = UserRole.Owner });
        db.Buildings.Add(new Building { Id = buildingId, Name = "Dãy A", Address = "Thủ Đức", TotalRooms = 24, ManagerId = ownerId });
        db.Rooms.Add(new Room { Id = Guid.NewGuid(), BuildingId = buildingId, RoomNumber = "A101", RoomType = RoomType.Single, AreaSquareMeters = 18, BasePrice = 2200000, MaxOccupants = 1, Status = RoomStatus.Occupied });
        await db.SaveChangesAsync();

        var service = CreateBuildingService(db);

        await Assert.ThrowsAsync<BusinessRuleException>(() => service.DeleteBuildingAsync(buildingId));
    }

    [Fact]
    public async Task BuildingService_ManagerGetBuildings_IsIsolatedByGlobalQueryFilter_BR14()
    {
        var clock = new FakeDateTimeProvider();
        var dbName = Guid.NewGuid().ToString();
        var ownerId = Guid.NewGuid();
        var managerAId = Guid.NewGuid();
        var buildingAId = Guid.NewGuid();
        var buildingBId = Guid.NewGuid();

        // Seed dưới ngữ cảnh Owner
        await using (var seedDb = CreateDb(dbName, clock, new FakeCurrentUserService { UserId = ownerId, Role = UserRole.Owner }))
        {
            seedDb.Users.AddRange(
                new User { Id = ownerId, Email = "owner@mbhms.vn", PasswordHash = "h", FullName = "Owner", PhoneNumber = "0909123456", Role = UserRole.Owner },
                new User { Id = managerAId, Email = "mgra@mbhms.vn", PasswordHash = "h", FullName = "Manager A", PhoneNumber = "0912345678", Role = UserRole.Manager });
            seedDb.Buildings.AddRange(
                new Building { Id = buildingAId, Name = "Dãy A", Address = "Thủ Đức", TotalRooms = 24, ManagerId = managerAId },
                new Building { Id = buildingBId, Name = "Dãy B", Address = "Thủ Đức", TotalRooms = 20, ManagerId = ownerId });
            await seedDb.SaveChangesAsync();
        }

        // Truy vấn dưới ngữ cảnh Manager A -> chỉ thấy Dãy A
        var managerCtx = new FakeCurrentUserService
        {
            UserId = managerAId,
            Role = UserRole.Manager,
            AssignedBuildingIds = new[] { buildingAId }
        };
        await using var managerDb = CreateDb(dbName, clock, managerCtx);
        var service = CreateBuildingService(managerDb);

        var buildings = await service.GetBuildingsAsync();
        Assert.Single(buildings);
        Assert.Equal(buildingAId, buildings[0].Id);
    }

    [Theory]
    [InlineData("SINGLE", 1)]
    [InlineData("DOUBLE", 2)]
    [InlineData("FAMILY", 4)]
    public async Task RoomService_CreateRoom_AcceptsAllThreeRoomTypesWithValidCapacity_FR02_FR03_BR10(
        string roomType,
        int maxOccupants)
    {
        var clock = new FakeDateTimeProvider();
        var ownerId = Guid.NewGuid();
        var buildingId = Guid.NewGuid();
        var ownerCtx = new FakeCurrentUserService { UserId = ownerId, Role = UserRole.Owner };

        await using var db = CreateDb(Guid.NewGuid().ToString(), clock, ownerCtx);
        db.Buildings.Add(new Building { Id = buildingId, Name = "Dãy A", Address = "Thủ Đức", TotalRooms = 24, ManagerId = ownerId });
        await db.SaveChangesAsync();

        var service = CreateRoomService(db, ownerCtx);
        var created = await service.CreateRoomAsync(new CreateRoomRequestDto
        {
            BuildingId = buildingId,
            RoomNumber = $"A10{maxOccupants}",
            RoomType = roomType,
            AreaSquareMeters = 20,
            BasePrice = 2500000,
            MaxOccupants = maxOccupants,
            Status = "EMPTY"
        });

        Assert.Equal(roomType, created.RoomType);
        Assert.Equal(maxOccupants, created.MaxOccupants);
        Assert.Equal("EMPTY", created.Status);
    }

    [Fact]
    public async Task RoomService_CreateRoom_MismatchedTypeAndCapacity_ThrowsBusinessRuleException_BR10()
    {
        var clock = new FakeDateTimeProvider();
        var ownerId = Guid.NewGuid();
        var buildingId = Guid.NewGuid();
        var ownerCtx = new FakeCurrentUserService { UserId = ownerId, Role = UserRole.Owner };

        await using var db = CreateDb(Guid.NewGuid().ToString(), clock, ownerCtx);
        db.Buildings.Add(new Building { Id = buildingId, Name = "Dãy A", Address = "Thủ Đức", TotalRooms = 24, ManagerId = ownerId });
        await db.SaveChangesAsync();

        var service = CreateRoomService(db, ownerCtx);

        // SINGLE nhưng maxOccupants = 2 -> vi phạm BR-10
        await Assert.ThrowsAsync<BusinessRuleException>(() => service.CreateRoomAsync(new CreateRoomRequestDto
        {
            BuildingId = buildingId,
            RoomNumber = "A101",
            RoomType = "SINGLE",
            AreaSquareMeters = 18,
            BasePrice = 2000000,
            MaxOccupants = 2,
            Status = "EMPTY"
        }));
    }

    [Fact]
    public async Task RoomService_DuplicateRoomNumberInSameBuildingConflicts_AllowedInDifferentBuilding_FR02()
    {
        var clock = new FakeDateTimeProvider();
        var ownerId = Guid.NewGuid();
        var buildingAId = Guid.NewGuid();
        var buildingBId = Guid.NewGuid();
        var ownerCtx = new FakeCurrentUserService { UserId = ownerId, Role = UserRole.Owner };

        await using var db = CreateDb(Guid.NewGuid().ToString(), clock, ownerCtx);
        db.Buildings.AddRange(
            new Building { Id = buildingAId, Name = "Dãy A", Address = "Thủ Đức", TotalRooms = 24, ManagerId = ownerId },
            new Building { Id = buildingBId, Name = "Dãy B", Address = "Thủ Đức", TotalRooms = 20, ManagerId = ownerId });
        await db.SaveChangesAsync();

        var service = CreateRoomService(db, ownerCtx);

        await service.CreateRoomAsync(new CreateRoomRequestDto
        {
            BuildingId = buildingAId,
            RoomNumber = "101",
            RoomType = "DOUBLE",
            AreaSquareMeters = 22,
            BasePrice = 2500000,
            MaxOccupants = 2,
            Status = "EMPTY"
        });

        // Trùng số 101 trong Dãy A -> 409 Conflict
        await Assert.ThrowsAsync<ConflictException>(() => service.CreateRoomAsync(new CreateRoomRequestDto
        {
            BuildingId = buildingAId,
            RoomNumber = "101",
            RoomType = "DOUBLE",
            AreaSquareMeters = 22,
            BasePrice = 2500000,
            MaxOccupants = 2,
            Status = "EMPTY"
        }));

        // Số 101 ở Dãy B -> hợp lệ
        var roomInB = await service.CreateRoomAsync(new CreateRoomRequestDto
        {
            BuildingId = buildingBId,
            RoomNumber = "101",
            RoomType = "DOUBLE",
            AreaSquareMeters = 22,
            BasePrice = 2500000,
            MaxOccupants = 2,
            Status = "EMPTY"
        });
        Assert.Equal(buildingBId, roomInB.BuildingId);
    }

    [Fact]
    public async Task RoomService_StatusTransitions_EnforcesValidStatesAndProtectsOccupied_FR04_BR10()
    {
        var clock = new FakeDateTimeProvider();
        var ownerId = Guid.NewGuid();
        var buildingId = Guid.NewGuid();
        var occupiedRoomId = Guid.NewGuid();
        var ownerCtx = new FakeCurrentUserService { UserId = ownerId, Role = UserRole.Owner };

        await using var db = CreateDb(Guid.NewGuid().ToString(), clock, ownerCtx);
        db.Buildings.Add(new Building { Id = buildingId, Name = "Dãy A", Address = "Thủ Đức", TotalRooms = 24, ManagerId = ownerId });
        db.Rooms.Add(new Room { Id = occupiedRoomId, BuildingId = buildingId, RoomNumber = "A200", RoomType = RoomType.Single, AreaSquareMeters = 18, BasePrice = 2200000, MaxOccupants = 1, Status = RoomStatus.Occupied });
        await db.SaveChangesAsync();

        var service = CreateRoomService(db, ownerCtx);

        // Không được tạo trực tiếp ở trạng thái OCCUPIED
        await Assert.ThrowsAsync<BusinessRuleException>(() => service.CreateRoomAsync(new CreateRoomRequestDto
        {
            BuildingId = buildingId,
            RoomNumber = "A105",
            RoomType = "SINGLE",
            AreaSquareMeters = 18,
            BasePrice = 2200000,
            MaxOccupants = 1,
            Status = "OCCUPIED"
        }));

        // Tạo phòng EMPTY -> chuyển DEPOSITED -> chuyển MAINTENANCE -> về EMPTY hợp lệ
        var room = await service.CreateRoomAsync(new CreateRoomRequestDto
        {
            BuildingId = buildingId,
            RoomNumber = "A105",
            RoomType = "SINGLE",
            AreaSquareMeters = 18,
            BasePrice = 2200000,
            MaxOccupants = 1,
            Status = "EMPTY"
        });

        var deposited = await service.UpdateRoomStatusAsync(room.Id, new UpdateRoomStatusRequestDto { Status = "DEPOSITED" });
        Assert.Equal("DEPOSITED", deposited.Status);

        var maintenance = await service.UpdateRoomStatusAsync(room.Id, new UpdateRoomStatusRequestDto { Status = "MAINTENANCE" });
        Assert.Equal("MAINTENANCE", maintenance.Status);

        // Chặn chuyển thủ công sang OCCUPIED
        await Assert.ThrowsAsync<BusinessRuleException>(() =>
            service.UpdateRoomStatusAsync(room.Id, new UpdateRoomStatusRequestDto { Status = "OCCUPIED" }));

        // Chặn đổi thủ công phòng đang OCCUPIED sang EMPTY
        await Assert.ThrowsAsync<BusinessRuleException>(() =>
            service.UpdateRoomStatusAsync(occupiedRoomId, new UpdateRoomStatusRequestDto { Status = "EMPTY" }));
    }

    [Fact]
    public async Task RoomService_DeleteRoom_BlocksOccupiedAndSoftDeletesEmpty_FR02_BR10()
    {
        var clock = new FakeDateTimeProvider();
        var ownerId = Guid.NewGuid();
        var buildingId = Guid.NewGuid();
        var occupiedRoomId = Guid.NewGuid();
        var emptyRoomId = Guid.NewGuid();
        var ownerCtx = new FakeCurrentUserService { UserId = ownerId, Role = UserRole.Owner };

        await using var db = CreateDb(Guid.NewGuid().ToString(), clock, ownerCtx);
        db.Buildings.Add(new Building { Id = buildingId, Name = "Dãy A", Address = "Thủ Đức", TotalRooms = 24, ManagerId = ownerId });
        db.Rooms.AddRange(
            new Room { Id = occupiedRoomId, BuildingId = buildingId, RoomNumber = "A101", RoomType = RoomType.Single, AreaSquareMeters = 18, BasePrice = 2200000, MaxOccupants = 1, Status = RoomStatus.Occupied },
            new Room { Id = emptyRoomId, BuildingId = buildingId, RoomNumber = "A102", RoomType = RoomType.Single, AreaSquareMeters = 18, BasePrice = 2200000, MaxOccupants = 1, Status = RoomStatus.Empty });
        await db.SaveChangesAsync();

        var service = CreateRoomService(db, ownerCtx);

        // Chặn xóa phòng OCCUPIED
        await Assert.ThrowsAsync<BusinessRuleException>(() => service.DeleteRoomAsync(occupiedRoomId));

        // Xóa mềm phòng EMPTY thành công
        await service.DeleteRoomAsync(emptyRoomId);
        var paged = await service.GetRoomsAsync(new RoomFilterQueryDto { BuildingId = buildingId });
        Assert.Single(paged.Items);
        Assert.Equal("A101", paged.Items.First().RoomNumber);
    }

    [Fact]
    public async Task RoomService_ManagerScope_BlocksCrossBuildingCreateUpdateDeleteAndFilter_BR14()
    {
        var clock = new FakeDateTimeProvider();
        var managerAId = Guid.NewGuid();
        var buildingAId = Guid.NewGuid();
        var buildingBId = Guid.NewGuid();
        var roomBId = Guid.NewGuid();

        var managerCtx = new FakeCurrentUserService
        {
            UserId = managerAId,
            Role = UserRole.Manager,
            AssignedBuildingIds = new[] { buildingAId }
        };

        await using var db = CreateDb(Guid.NewGuid().ToString(), clock, managerCtx);
        db.Buildings.AddRange(
            new Building { Id = buildingAId, Name = "Dãy A", Address = "Thủ Đức", TotalRooms = 24, ManagerId = managerAId },
            new Building { Id = buildingBId, Name = "Dãy B", Address = "Thủ Đức", TotalRooms = 20, ManagerId = Guid.NewGuid() });
        db.Rooms.Add(new Room { Id = roomBId, BuildingId = buildingBId, RoomNumber = "B201", RoomType = RoomType.Double, AreaSquareMeters = 22, BasePrice = 2600000, MaxOccupants = 2, Status = RoomStatus.Empty });
        await db.SaveChangesAsync();

        var service = CreateRoomService(db, managerCtx);

        // Manager A lọc Dãy B -> 403 Forbidden
        await Assert.ThrowsAsync<ForbiddenAccessException>(() =>
            service.GetRoomsAsync(new RoomFilterQueryDto { BuildingId = buildingBId }));

        // Manager A tạo phòng trong Dãy B -> 403 Forbidden
        await Assert.ThrowsAsync<ForbiddenAccessException>(() =>
            service.CreateRoomAsync(new CreateRoomRequestDto
            {
                BuildingId = buildingBId,
                RoomNumber = "B202",
                RoomType = "SINGLE",
                AreaSquareMeters = 18,
                BasePrice = 2200000,
                MaxOccupants = 1,
                Status = "EMPTY"
            }));

        // Manager A xóa phòng Dãy B -> 403 Forbidden
        await Assert.ThrowsAsync<ForbiddenAccessException>(() =>
            service.DeleteRoomAsync(roomBId));

        // Manager A tạo phòng trong chính Dãy A -> thành công
        var createdInA = await service.CreateRoomAsync(new CreateRoomRequestDto
        {
            BuildingId = buildingAId,
            RoomNumber = "A101",
            RoomType = "SINGLE",
            AreaSquareMeters = 18,
            BasePrice = 2200000,
            MaxOccupants = 1,
            Status = "EMPTY"
        });
        Assert.Equal(buildingAId, createdInA.BuildingId);
    }

    [Fact]
    public async Task RoomService_CreateRoomWithoutRoomNumber_AutoGeneratesByBuildingPrefixAndFloor()
    {
        var clock = new FakeDateTimeProvider();
        var ownerId = Guid.NewGuid();
        var buildingAId = Guid.NewGuid();
        var buildingBId = Guid.NewGuid();
        var buildingHoaSenId = Guid.NewGuid();
        var ownerCtx = new FakeCurrentUserService { UserId = ownerId, Role = UserRole.Owner };

        await using var db = CreateDb(Guid.NewGuid().ToString(), clock, ownerCtx);
        db.Buildings.AddRange(
            new Building { Id = buildingAId, Name = "Dãy A - Khu ĐHQG", Address = "Thủ Đức", TotalRooms = 24, ManagerId = ownerId },
            new Building { Id = buildingBId, Name = "Dãy B", Address = "Bình Thạnh", TotalRooms = 20, ManagerId = ownerId },
            new Building { Id = buildingHoaSenId, Name = "Nhà trọ Hoa Sen", Address = "Quận 9", TotalRooms = 12, ManagerId = ownerId });
        db.Rooms.AddRange(
            new Room { Id = Guid.NewGuid(), BuildingId = buildingAId, RoomNumber = "A101", RoomType = RoomType.Single, AreaSquareMeters = 18, BasePrice = 2000000, MaxOccupants = 1, Status = RoomStatus.Empty },
            new Room { Id = Guid.NewGuid(), BuildingId = buildingAId, RoomNumber = "A102", RoomType = RoomType.Single, AreaSquareMeters = 18, BasePrice = 2000000, MaxOccupants = 1, Status = RoomStatus.Empty });
        await db.SaveChangesAsync();

        // Giả lập A102 bị xóa mềm -> mã tự động vẫn phải nhảy qua A103 để tránh đụng unique index
        var roomA102 = await db.Rooms.FirstAsync(r => r.RoomNumber == "A102");
        roomA102.IsDeleted = true;
        await db.SaveChangesAsync();

        var service = CreateRoomService(db, ownerCtx);

        var previewA1 = await service.GetNextRoomCodeAsync(buildingAId, 1);
        Assert.Equal("A", previewA1.BuildingPrefix);
        Assert.Equal(1, previewA1.Floor);
        Assert.Equal("A103", previewA1.NextRoomNumber);

        var createdA103 = await service.CreateRoomAsync(new CreateRoomRequestDto
        {
            BuildingId = buildingAId,
            Floor = 1,
            RoomType = "SINGLE",
            AreaSquareMeters = 20,
            BasePrice = 2200000,
            MaxOccupants = 1,
            Status = "EMPTY"
        });
        Assert.Equal("A103", createdA103.RoomNumber);

        var createdA201 = await service.CreateRoomAsync(new CreateRoomRequestDto
        {
            BuildingId = buildingAId,
            Floor = 2,
            RoomType = "DOUBLE",
            AreaSquareMeters = 24,
            BasePrice = 2800000,
            MaxOccupants = 2,
            Status = "EMPTY"
        });
        Assert.Equal("A201", createdA201.RoomNumber);

        var createdB301 = await service.CreateRoomAsync(new CreateRoomRequestDto
        {
            BuildingId = buildingBId,
            Floor = 3,
            RoomType = "FAMILY",
            AreaSquareMeters = 32,
            BasePrice = 4000000,
            MaxOccupants = 4,
            Status = "EMPTY"
        });
        Assert.Equal("B301", createdB301.RoomNumber);

        var createdH101 = await service.CreateRoomAsync(new CreateRoomRequestDto
        {
            BuildingId = buildingHoaSenId,
            Floor = 1,
            RoomType = "SINGLE",
            AreaSquareMeters = 19,
            BasePrice = 2100000,
            MaxOccupants = 1,
            Status = "EMPTY"
        });
        Assert.Equal("H101", createdH101.RoomNumber);
    }
}
