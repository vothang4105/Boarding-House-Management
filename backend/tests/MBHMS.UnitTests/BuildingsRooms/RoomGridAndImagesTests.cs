using System.Net;
using MBHMS.Application.Common.Interfaces;
using MBHMS.Application.Features.Rooms.DTOs;
using MBHMS.Application.Features.Rooms.Validators;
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
using Microsoft.Extensions.Logging.Abstractions;
using Xunit;

namespace MBHMS.UnitTests.BuildingsRooms;

public class RoomGridAndImagesTests
{
    private sealed class FakeDateTimeProvider : IDateTimeProvider
    {
        public DateTimeOffset Current { get; set; } = new(2026, 12, 18, 14, 0, 0, TimeSpan.FromHours(7));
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
        public List<(string Bucket, string Key)> UploadedPublic { get; } = new();
        public List<(string Bucket, string Key)> Deleted { get; } = new();

        public Task<string> UploadPublicFileAsync(string bucketName, string fileName, Stream content, string contentType, CancellationToken cancellationToken = default)
        {
            UploadedPublic.Add((bucketName, fileName));
            return Task.FromResult($"https://demo.supabase.co/storage/v1/object/public/{bucketName}/{fileName}");
        }

        public Task<string> UploadPrivateFileAsync(string bucketName, string fileName, Stream content, string contentType, CancellationToken cancellationToken = default)
            => Task.FromResult(fileName);

        public Task<string> GetSignedUrlAsync(string bucketName, string fileName, int expirySeconds = 900, CancellationToken cancellationToken = default)
            => Task.FromResult($"https://demo.supabase.co/storage/v1/object/sign/{bucketName}/{fileName}?token=sig");

        public Task DeleteFileAsync(string bucketName, string fileName, CancellationToken cancellationToken = default)
        {
            Deleted.Add((bucketName, fileName));
            return Task.CompletedTask;
        }
    }

    private sealed class StubHttpMessageHandler : HttpMessageHandler
    {
        public List<HttpRequestMessage> Requests { get; } = new();

        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            Requests.Add(request);

            if (request.RequestUri!.AbsolutePath.Contains("/object/sign/", StringComparison.OrdinalIgnoreCase))
            {
                return Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK)
                {
                    Content = new StringContent("{\"signedURL\":\"/object/sign/private-documents/cccd/front.jpg?token=abc123\"}")
                });
            }

            return Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK)
            {
                Content = new StringContent("{\"Key\":\"public-rooms/rooms/test.jpg\"}")
            });
        }
    }

    private static AppDbContext CreateDb(string dbName, IDateTimeProvider clock, ICurrentUserService currentUser)
    {
        var options = new DbContextOptionsBuilder<AppDbContext>()
            .UseInMemoryDatabase(dbName)
            .Options;
        return new AppDbContext(options, new AuditableEntitySaveChangesInterceptor(clock), currentUser);
    }

    private static RoomService CreateRoomService(
        AppDbContext db,
        ICurrentUserService currentUser,
        FakeStorageService storage,
        FakeDateTimeProvider clock)
    {
        var config = new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["Supabase:Storage:PublicRoomsBucket"] = "public-rooms"
            })
            .Build();

        return new RoomService(
            db,
            currentUser,
            storage,
            clock,
            config,
            new CreateRoomRequestValidator(),
            new UpdateRoomRequestValidator(),
            new UpdateRoomStatusRequestValidator());
    }

    private static RoomImageUploadItem MakeFakeImage(string fileName, string contentType = "image/jpeg", long length = 1024)
    {
        return new RoomImageUploadItem
        {
            FileName = fileName,
            ContentType = contentType,
            Length = length,
            Content = new MemoryStream(new byte[] { 0xFF, 0xD8, 0xFF, 0xE0 })
        };
    }

    [Fact]
    public async Task GetRoomGridAsync_ComputesFourStatusSummaryAndGroupsByBuilding_FR05()
    {
        var clock = new FakeDateTimeProvider();
        var ownerId = Guid.NewGuid();
        var buildingAId = Guid.NewGuid();
        var buildingBId = Guid.NewGuid();
        var ownerCtx = new FakeCurrentUserService { UserId = ownerId, Role = UserRole.Owner };

        await using var db = CreateDb(Guid.NewGuid().ToString(), clock, ownerCtx);
        db.Users.Add(new User { Id = ownerId, Email = "owner@mbhms.vn", PasswordHash = "h", FullName = "Nguyễn Thị Lan", PhoneNumber = "0909123456", Role = UserRole.Owner });
        db.Buildings.AddRange(
            new Building { Id = buildingAId, Name = "Dãy A", Address = "Thủ Đức", TotalRooms = 24, ManagerId = ownerId },
            new Building { Id = buildingBId, Name = "Dãy B", Address = "Thủ Đức", TotalRooms = 20, ManagerId = ownerId });
        db.Rooms.AddRange(
            new Room { Id = Guid.NewGuid(), BuildingId = buildingAId, RoomNumber = "A101", RoomType = RoomType.Single, AreaSquareMeters = 18, BasePrice = 2200000, MaxOccupants = 1, Status = RoomStatus.Empty },
            new Room { Id = Guid.NewGuid(), BuildingId = buildingAId, RoomNumber = "A102", RoomType = RoomType.Double, AreaSquareMeters = 22, BasePrice = 2600000, MaxOccupants = 2, Status = RoomStatus.Occupied },
            new Room { Id = Guid.NewGuid(), BuildingId = buildingBId, RoomNumber = "B101", RoomType = RoomType.Double, AreaSquareMeters = 22, BasePrice = 2600000, MaxOccupants = 2, Status = RoomStatus.Deposited },
            new Room { Id = Guid.NewGuid(), BuildingId = buildingBId, RoomNumber = "B102", RoomType = RoomType.Family, AreaSquareMeters = 32, BasePrice = 4200000, MaxOccupants = 4, Status = RoomStatus.Maintenance });
        await db.SaveChangesAsync();

        var service = CreateRoomService(db, ownerCtx, new FakeStorageService(), clock);
        var grid = await service.GetRoomGridAsync(new RoomGridQueryDto());

        Assert.Equal(4, grid.Summary.TotalRooms);
        Assert.Equal(1, grid.Summary.EmptyCount);
        Assert.Equal(1, grid.Summary.OccupiedCount);
        Assert.Equal(1, grid.Summary.DepositedCount);
        Assert.Equal(1, grid.Summary.MaintenanceCount);
        Assert.Equal(2, grid.Buildings.Count);
        Assert.Equal(2, grid.Buildings[0].Rooms.Count);
        Assert.Equal(2, grid.Buildings[1].Rooms.Count);
    }

    [Fact]
    public async Task GetRoomGridAsync_StatusAndSearchFilter_PreservesSummaryAndFiltersCells_FR05()
    {
        var clock = new FakeDateTimeProvider();
        var ownerId = Guid.NewGuid();
        var buildingAId = Guid.NewGuid();
        var ownerCtx = new FakeCurrentUserService { UserId = ownerId, Role = UserRole.Owner };

        await using var db = CreateDb(Guid.NewGuid().ToString(), clock, ownerCtx);
        db.Users.Add(new User { Id = ownerId, Email = "owner@mbhms.vn", PasswordHash = "h", FullName = "Owner", PhoneNumber = "0909123456", Role = UserRole.Owner });
        db.Buildings.Add(new Building { Id = buildingAId, Name = "Dãy A", Address = "Thủ Đức", TotalRooms = 24, ManagerId = ownerId });
        db.Rooms.AddRange(
            new Room { Id = Guid.NewGuid(), BuildingId = buildingAId, RoomNumber = "A101", RoomType = RoomType.Single, AreaSquareMeters = 18, BasePrice = 2200000, MaxOccupants = 1, Status = RoomStatus.Empty },
            new Room { Id = Guid.NewGuid(), BuildingId = buildingAId, RoomNumber = "A102", RoomType = RoomType.Single, AreaSquareMeters = 18, BasePrice = 2200000, MaxOccupants = 1, Status = RoomStatus.Empty },
            new Room { Id = Guid.NewGuid(), BuildingId = buildingAId, RoomNumber = "A201", RoomType = RoomType.Double, AreaSquareMeters = 22, BasePrice = 2600000, MaxOccupants = 2, Status = RoomStatus.Maintenance });
        await db.SaveChangesAsync();

        var service = CreateRoomService(db, ownerCtx, new FakeStorageService(), clock);
        var filtered = await service.GetRoomGridAsync(new RoomGridQueryDto { Status = "EMPTY", Search = "102" });

        // Summary vẫn đếm đủ 3 phòng trong Dãy A
        Assert.Equal(3, filtered.Summary.TotalRooms);
        Assert.Equal(2, filtered.Summary.EmptyCount);
        // Nhưng danh sách ô hiển thị chỉ còn A102
        var visibleRooms = filtered.Buildings.SelectMany(b => b.Rooms).ToList();
        Assert.Single(visibleRooms);
        Assert.Equal("A102", visibleRooms[0].RoomNumber);
    }

    [Fact]
    public async Task GetRoomGridAsync_Manager_IsIsolatedToAssignedBuildingAndBlockedOnOtherBuilding_BR14()
    {
        var clock = new FakeDateTimeProvider();
        var dbName = Guid.NewGuid().ToString();
        var ownerId = Guid.NewGuid();
        var managerAId = Guid.NewGuid();
        var buildingAId = Guid.NewGuid();
        var buildingBId = Guid.NewGuid();

        await using (var seedDb = CreateDb(dbName, clock, new FakeCurrentUserService { UserId = ownerId, Role = UserRole.Owner }))
        {
            seedDb.Users.AddRange(
                new User { Id = ownerId, Email = "owner@mbhms.vn", PasswordHash = "h", FullName = "Owner", PhoneNumber = "0909123456", Role = UserRole.Owner },
                new User { Id = managerAId, Email = "mgra@mbhms.vn", PasswordHash = "h", FullName = "Manager A", PhoneNumber = "0912345678", Role = UserRole.Manager });
            seedDb.Buildings.AddRange(
                new Building { Id = buildingAId, Name = "Dãy A", Address = "Thủ Đức", TotalRooms = 24, ManagerId = managerAId },
                new Building { Id = buildingBId, Name = "Dãy B", Address = "Thủ Đức", TotalRooms = 20, ManagerId = ownerId });
            seedDb.Rooms.AddRange(
                new Room { Id = Guid.NewGuid(), BuildingId = buildingAId, RoomNumber = "A101", RoomType = RoomType.Single, AreaSquareMeters = 18, BasePrice = 2200000, MaxOccupants = 1, Status = RoomStatus.Empty },
                new Room { Id = Guid.NewGuid(), BuildingId = buildingBId, RoomNumber = "B101", RoomType = RoomType.Single, AreaSquareMeters = 18, BasePrice = 2200000, MaxOccupants = 1, Status = RoomStatus.Empty });
            await seedDb.SaveChangesAsync();
        }

        var managerCtx = new FakeCurrentUserService
        {
            UserId = managerAId,
            Role = UserRole.Manager,
            AssignedBuildingIds = new[] { buildingAId }
        };
        await using var managerDb = CreateDb(dbName, clock, managerCtx);
        var service = CreateRoomService(managerDb, managerCtx, new FakeStorageService(), clock);

        var grid = await service.GetRoomGridAsync(new RoomGridQueryDto());
        Assert.Single(grid.Buildings);
        Assert.Equal(buildingAId, grid.Buildings[0].BuildingId);
        Assert.Equal(1, grid.Summary.TotalRooms);

        // Manager A cố lọc Dãy B -> 403 Forbidden
        await Assert.ThrowsAsync<ForbiddenAccessException>(() =>
            service.GetRoomGridAsync(new RoomGridQueryDto { BuildingId = buildingBId }));
    }

    [Fact]
    public async Task UploadRoomImagesAsync_ValidImages_UploadsAndSetsFirstAsPrimary_FR06()
    {
        var clock = new FakeDateTimeProvider();
        var ownerId = Guid.NewGuid();
        var buildingId = Guid.NewGuid();
        var roomId = Guid.NewGuid();
        var ownerCtx = new FakeCurrentUserService { UserId = ownerId, Role = UserRole.Owner };
        var storage = new FakeStorageService();

        await using var db = CreateDb(Guid.NewGuid().ToString(), clock, ownerCtx);
        db.Buildings.Add(new Building { Id = buildingId, Name = "Dãy A", Address = "Thủ Đức", TotalRooms = 24, ManagerId = ownerId });
        db.Rooms.Add(new Room { Id = roomId, BuildingId = buildingId, RoomNumber = "A101", RoomType = RoomType.Single, AreaSquareMeters = 18, BasePrice = 2200000, MaxOccupants = 1, Status = RoomStatus.Empty });
        await db.SaveChangesAsync();

        var service = CreateRoomService(db, ownerCtx, storage, clock);
        var result = await service.UploadRoomImagesAsync(roomId, new[]
        {
            MakeFakeImage("front.jpg", "image/jpeg", 2048),
            MakeFakeImage("interior.png", "image/png", 4096)
        });

        Assert.Equal(2, result.Count);
        Assert.True(result[0].IsPrimary);
        Assert.False(result[1].IsPrimary);
        Assert.Equal(2, storage.UploadedPublic.Count);
        Assert.All(storage.UploadedPublic, u => Assert.Equal("public-rooms", u.Bucket));
    }

    [Fact]
    public async Task UploadRoomImagesAsync_ExceedingFiveImagesPerRoom_ThrowsBusinessRuleException_FR06()
    {
        var clock = new FakeDateTimeProvider();
        var ownerId = Guid.NewGuid();
        var buildingId = Guid.NewGuid();
        var roomId = Guid.NewGuid();
        var ownerCtx = new FakeCurrentUserService { UserId = ownerId, Role = UserRole.Owner };

        await using var db = CreateDb(Guid.NewGuid().ToString(), clock, ownerCtx);
        db.Buildings.Add(new Building { Id = buildingId, Name = "Dãy A", Address = "Thủ Đức", TotalRooms = 24, ManagerId = ownerId });
        db.Rooms.Add(new Room { Id = roomId, BuildingId = buildingId, RoomNumber = "A101", RoomType = RoomType.Single, AreaSquareMeters = 18, BasePrice = 2200000, MaxOccupants = 1, Status = RoomStatus.Empty });
        for (var i = 0; i < 4; i++)
        {
            db.RoomImages.Add(new RoomImage { Id = Guid.NewGuid(), RoomId = roomId, ImageKey = $"https://demo.supabase.co/storage/v1/object/public/public-rooms/existing-{i}.jpg", IsPrimary = i == 0, DisplayOrder = i, CreatedAt = clock.NowOffset });
        }
        await db.SaveChangesAsync();

        var service = CreateRoomService(db, ownerCtx, new FakeStorageService(), clock);

        // Đã có 4 ảnh, tải thêm 2 ảnh (= 6 > 5) -> phải chặn 400
        await Assert.ThrowsAsync<BusinessRuleException>(() => service.UploadRoomImagesAsync(roomId, new[]
        {
            MakeFakeImage("img5.jpg"),
            MakeFakeImage("img6.jpg")
        }));
    }

    [Fact]
    public async Task UploadRoomImagesAsync_Exceeding5MB_ThrowsBusinessRuleException_FR06()
    {
        var clock = new FakeDateTimeProvider();
        var ownerId = Guid.NewGuid();
        var buildingId = Guid.NewGuid();
        var roomId = Guid.NewGuid();
        var ownerCtx = new FakeCurrentUserService { UserId = ownerId, Role = UserRole.Owner };

        await using var db = CreateDb(Guid.NewGuid().ToString(), clock, ownerCtx);
        db.Buildings.Add(new Building { Id = buildingId, Name = "Dãy A", Address = "Thủ Đức", TotalRooms = 24, ManagerId = ownerId });
        db.Rooms.Add(new Room { Id = roomId, BuildingId = buildingId, RoomNumber = "A101", RoomType = RoomType.Single, AreaSquareMeters = 18, BasePrice = 2200000, MaxOccupants = 1, Status = RoomStatus.Empty });
        await db.SaveChangesAsync();

        var service = CreateRoomService(db, ownerCtx, new FakeStorageService(), clock);

        await Assert.ThrowsAsync<BusinessRuleException>(() => service.UploadRoomImagesAsync(roomId, new[]
        {
            MakeFakeImage("too-big.jpg", "image/jpeg", BusinessRulesConstants.MaxRoomImageSizeBytes + 1)
        }));
    }

    [Fact]
    public async Task UploadRoomImagesAsync_InvalidMimeOrExtension_ThrowsBusinessRuleException_FR06()
    {
        var clock = new FakeDateTimeProvider();
        var ownerId = Guid.NewGuid();
        var buildingId = Guid.NewGuid();
        var roomId = Guid.NewGuid();
        var ownerCtx = new FakeCurrentUserService { UserId = ownerId, Role = UserRole.Owner };

        await using var db = CreateDb(Guid.NewGuid().ToString(), clock, ownerCtx);
        db.Buildings.Add(new Building { Id = buildingId, Name = "Dãy A", Address = "Thủ Đức", TotalRooms = 24, ManagerId = ownerId });
        db.Rooms.Add(new Room { Id = roomId, BuildingId = buildingId, RoomNumber = "A101", RoomType = RoomType.Single, AreaSquareMeters = 18, BasePrice = 2200000, MaxOccupants = 1, Status = RoomStatus.Empty });
        await db.SaveChangesAsync();

        var service = CreateRoomService(db, ownerCtx, new FakeStorageService(), clock);

        await Assert.ThrowsAsync<BusinessRuleException>(() => service.UploadRoomImagesAsync(roomId, new[]
        {
            MakeFakeImage("document.pdf", "application/pdf", 2048)
        }));
    }

    [Fact]
    public async Task RoomImages_ManagerCrossBuildingUploadOrDelete_ThrowsForbidden_BR14()
    {
        var clock = new FakeDateTimeProvider();
        var managerAId = Guid.NewGuid();
        var buildingAId = Guid.NewGuid();
        var buildingBId = Guid.NewGuid();
        var roomBId = Guid.NewGuid();
        var imgBId = Guid.NewGuid();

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
        db.Rooms.Add(new Room { Id = roomBId, BuildingId = buildingBId, RoomNumber = "B101", RoomType = RoomType.Single, AreaSquareMeters = 18, BasePrice = 2200000, MaxOccupants = 1, Status = RoomStatus.Empty });
        db.RoomImages.Add(new RoomImage { Id = imgBId, RoomId = roomBId, ImageKey = "rooms/b101/1.jpg", IsPrimary = true, DisplayOrder = 0, CreatedAt = clock.NowOffset });
        await db.SaveChangesAsync();

        var service = CreateRoomService(db, managerCtx, new FakeStorageService(), clock);

        await Assert.ThrowsAsync<ForbiddenAccessException>(() =>
            service.UploadRoomImagesAsync(roomBId, new[] { MakeFakeImage("hack.jpg") }));

        await Assert.ThrowsAsync<ForbiddenAccessException>(() =>
            service.DeleteRoomImageAsync(roomBId, imgBId));
    }

    [Fact]
    public async Task SetPrimaryAndDeleteRoomImage_ReassignsNextPrimaryAndDeletesFromStorage_FR06()
    {
        var clock = new FakeDateTimeProvider();
        var ownerId = Guid.NewGuid();
        var buildingId = Guid.NewGuid();
        var roomId = Guid.NewGuid();
        var ownerCtx = new FakeCurrentUserService { UserId = ownerId, Role = UserRole.Owner };
        var storage = new FakeStorageService();

        await using var db = CreateDb(Guid.NewGuid().ToString(), clock, ownerCtx);
        db.Buildings.Add(new Building { Id = buildingId, Name = "Dãy A", Address = "Thủ Đức", TotalRooms = 24, ManagerId = ownerId });
        db.Rooms.Add(new Room { Id = roomId, BuildingId = buildingId, RoomNumber = "A101", RoomType = RoomType.Single, AreaSquareMeters = 18, BasePrice = 2200000, MaxOccupants = 1, Status = RoomStatus.Empty });
        await db.SaveChangesAsync();

        var service = CreateRoomService(db, ownerCtx, storage, clock);
        var uploaded = await service.UploadRoomImagesAsync(roomId, new[]
        {
            MakeFakeImage("a.jpg"),
            MakeFakeImage("b.png", "image/png")
        });

        // Đổi ảnh thứ 2 làm ảnh đại diện
        var afterPrimary = await service.SetPrimaryRoomImageAsync(roomId, uploaded[1].Id);
        Assert.Equal(uploaded[1].Id, afterPrimary.First(i => i.IsPrimary).Id);

        // Xóa ảnh đại diện hiện tại -> tự động trả quyền ảnh đại diện cho ảnh còn lại & gọi DeleteFileAsync
        var afterDelete = await service.DeleteRoomImageAsync(roomId, uploaded[1].Id);
        Assert.Single(afterDelete);
        Assert.True(afterDelete[0].IsPrimary);
        Assert.Equal(uploaded[0].Id, afterDelete[0].Id);
        Assert.Single(storage.Deleted);
    }

    [Fact]
    public async Task SupabaseStorageService_CallsSupabaseRestEndpointsWithServiceRoleKey_NFR06()
    {
        var handler = new StubHttpMessageHandler();
        using var httpClient = new HttpClient(handler);
        var config = new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["Supabase:Url"] = "https://mbhmsdemo.supabase.co",
                ["Supabase:ServiceRoleKey"] = "sb_service_role_live_test_key"
            })
            .Build();

        var storage = new SupabaseStorageService(config, NullLogger<SupabaseStorageService>.Instance, httpClient);

        using var stream = new MemoryStream(new byte[] { 1, 2, 3, 4 });
        var publicUrl = await storage.UploadPublicFileAsync("public-rooms", "rooms/a101/photo.jpg", stream, "image/jpeg");
        Assert.Equal("https://mbhmsdemo.supabase.co/storage/v1/object/public/public-rooms/rooms/a101/photo.jpg", publicUrl);

        var signedUrl = await storage.GetSignedUrlAsync("private-documents", "cccd/front.jpg", 900);
        Assert.Equal("https://mbhmsdemo.supabase.co/storage/v1/object/sign/private-documents/cccd/front.jpg?token=abc123", signedUrl);

        await storage.DeleteFileAsync("public-rooms", "rooms/a101/photo.jpg");

        Assert.Equal(3, handler.Requests.Count);
        Assert.All(handler.Requests, req =>
        {
            Assert.Equal("Bearer", req.Headers.Authorization?.Scheme);
            Assert.Equal("sb_service_role_live_test_key", req.Headers.Authorization?.Parameter);
            Assert.True(req.Headers.Contains("apikey"));
        });
    }
}
