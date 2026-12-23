using MBHMS.Application.Common.Interfaces;
using MBHMS.Application.Features.Tickets.DTOs;
using MBHMS.Application.Features.Tickets.Validators;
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

namespace MBHMS.UnitTests.Tickets;

public class TicketCreationAndListingTests
{
    private sealed class FakeDateTimeProvider : IDateTimeProvider
    {
        public DateTimeOffset Current { get; set; } = new(2027, 1, 4, 9, 30, 0, TimeSpan.FromHours(7));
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
        public int? FailOnUploadNumber { get; set; }

        public Task<string> UploadPublicFileAsync(string bucketName, string fileName, Stream content, string contentType, CancellationToken cancellationToken = default)
            => Task.FromResult(fileName);

        public Task<string> UploadPrivateFileAsync(string bucketName, string fileName, Stream content, string contentType, CancellationToken cancellationToken = default)
        {
            if (FailOnUploadNumber.HasValue && UploadedPrivate.Count + 1 == FailOnUploadNumber.Value)
            {
                throw new IOException("Simulated storage failure");
            }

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

    private sealed class FakeEmailService : IEmailService
    {
        public Task SendEmailAsync(string to, string subject, string body, bool isHtml = true, CancellationToken cancellationToken = default)
            => Task.CompletedTask;

        public Task SendEmailWithAttachmentAsync(string to, string subject, string body, byte[] attachmentBytes, string attachmentFileName, CancellationToken cancellationToken = default)
            => Task.CompletedTask;
    }

    private static TicketService CreateService(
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

        return new TicketService(
            db,
            currentUser,
            clock,
            storage,
            new FakeEmailService(),
            config,
            new CreateTicketRequestValidator(),
            new UpdateTicketStatusRequestValidator(),
            new CreateTicketCommentRequestValidator(),
            new RateTicketRequestValidator());
    }

    private static TicketImageUploadItem MakeImage(
        string fileName = "su-co.jpg",
        string contentType = "image/jpeg",
        long length = 2048)
    {
        return new TicketImageUploadItem
        {
            FileName = fileName,
            ContentType = contentType,
            Length = length,
            Content = new MemoryStream(new byte[Math.Min(Math.Max(length, 1), 64)])
        };
    }

    private sealed record SeedData(
        Guid OwnerId,
        Guid ManagerAId,
        Guid ManagerBId,
        Guid TenantAUserId,
        Guid TenantBUserId,
        Guid TenantNoContractUserId,
        Guid BuildingAId,
        Guid BuildingBId,
        Guid RoomA101Id,
        Guid RoomB201Id,
        Guid TenantAId,
        Guid TenantBId);

    private static async Task<SeedData> SeedAsync(AppDbContext db)
    {
        var ownerId = Guid.NewGuid();
        var managerAId = Guid.NewGuid();
        var managerBId = Guid.NewGuid();
        var tenantAUserId = Guid.NewGuid();
        var tenantBUserId = Guid.NewGuid();
        var tenantNoContractUserId = Guid.NewGuid();

        var buildingAId = Guid.NewGuid();
        var buildingBId = Guid.NewGuid();
        var roomA101Id = Guid.NewGuid();
        var roomB201Id = Guid.NewGuid();
        var tenantAId = Guid.NewGuid();
        var tenantBId = Guid.NewGuid();
        var tenantNoContractId = Guid.NewGuid();

        db.Users.AddRange(
            new User { Id = ownerId, Email = "owner@mbhms.vn", PasswordHash = "hash", FullName = "Nguyễn Thị Lan", PhoneNumber = "0909123456", Role = UserRole.Owner, IsActive = true },
            new User { Id = managerAId, Email = "mana@mbhms.vn", PasswordHash = "hash", FullName = "Trần Quốc Bảo", PhoneNumber = "0912345678", Role = UserRole.Manager, IsActive = true },
            new User { Id = managerBId, Email = "manb@mbhms.vn", PasswordHash = "hash", FullName = "Lê Hoàng Dũng", PhoneNumber = "0912345679", Role = UserRole.Manager, IsActive = true },
            new User { Id = tenantAUserId, Email = "tenanta@sv.vn", PasswordHash = "hash", FullName = "Nguyễn Văn Minh", PhoneNumber = "0987654321", Role = UserRole.Tenant, IsActive = true },
            new User { Id = tenantBUserId, Email = "tenantb@sv.vn", PasswordHash = "hash", FullName = "Phạm Thùy Linh", PhoneNumber = "0987654322", Role = UserRole.Tenant, IsActive = true },
            new User { Id = tenantNoContractUserId, Email = "nocontract@sv.vn", PasswordHash = "hash", FullName = "Đỗ Hải Nam", PhoneNumber = "0987654323", Role = UserRole.Tenant, IsActive = true });

        db.Buildings.AddRange(
            new Building { Id = buildingAId, Name = "Dãy A - ĐHQG", Address = "Thủ Đức", TotalRooms = 24, ManagerId = managerAId },
            new Building { Id = buildingBId, Name = "Dãy B - ĐHQG", Address = "Thủ Đức", TotalRooms = 20, ManagerId = managerBId });

        db.Rooms.AddRange(
            new Room { Id = roomA101Id, BuildingId = buildingAId, RoomNumber = "A101", RoomType = RoomType.Double, AreaSquareMeters = 22, BasePrice = 2500000m, MaxOccupants = 2, Status = RoomStatus.Occupied },
            new Room { Id = roomB201Id, BuildingId = buildingBId, RoomNumber = "B201", RoomType = RoomType.Single, AreaSquareMeters = 18, BasePrice = 2000000m, MaxOccupants = 1, Status = RoomStatus.Occupied });

        db.Tenants.AddRange(
            new Tenant { Id = tenantAId, UserId = tenantAUserId, FullName = "Nguyễn Văn Minh", IdentityNumber = "079204001111", PhoneNumber = "0987654321", Email = "tenanta@sv.vn" },
            new Tenant { Id = tenantBId, UserId = tenantBUserId, FullName = "Phạm Thùy Linh", IdentityNumber = "079204002222", PhoneNumber = "0987654322", Email = "tenantb@sv.vn" },
            new Tenant { Id = tenantNoContractId, UserId = tenantNoContractUserId, FullName = "Đỗ Hải Nam", IdentityNumber = "079204003333", PhoneNumber = "0987654323", Email = "nocontract@sv.vn" });

        db.Contracts.AddRange(
            new Contract
            {
                Id = Guid.NewGuid(),
                ContractCode = "HD-A101-202609",
                RoomId = roomA101Id,
                RepresentativeTenantId = tenantAId,
                StartDate = new DateOnly(2026, 9, 1),
                EndDate = new DateOnly(2027, 8, 31),
                MonthlyRent = 2500000m,
                DepositAmount = 2500000m,
                VehicleCount = 1,
                Status = ContractStatus.Active
            },
            new Contract
            {
                Id = Guid.NewGuid(),
                ContractCode = "HD-B201-202609",
                RoomId = roomB201Id,
                RepresentativeTenantId = tenantBId,
                StartDate = new DateOnly(2026, 9, 1),
                EndDate = new DateOnly(2027, 8, 31),
                MonthlyRent = 2000000m,
                DepositAmount = 2000000m,
                VehicleCount = 1,
                Status = ContractStatus.Active
            },
            new Contract
            {
                Id = Guid.NewGuid(),
                ContractCode = "HD-OLD-202509",
                RoomId = roomA101Id,
                RepresentativeTenantId = tenantNoContractId,
                StartDate = new DateOnly(2025, 9, 1),
                EndDate = new DateOnly(2026, 8, 31),
                MonthlyRent = 2400000m,
                DepositAmount = 2400000m,
                VehicleCount = 0,
                Status = ContractStatus.Expired
            });

        await db.SaveChangesAsync();

        return new SeedData(
            ownerId,
            managerAId,
            managerBId,
            tenantAUserId,
            tenantBUserId,
            tenantNoContractUserId,
            buildingAId,
            buildingBId,
            roomA101Id,
            roomB201Id,
            tenantAId,
            tenantBId);
    }

    [Fact]
    public async Task CreateTicket_WithoutImages_Succeeds_GeneratesSequentialCode_AndSetsNewStatus()
    {
        var dbName = Guid.NewGuid().ToString("N");
        var clock = new FakeDateTimeProvider();
        var storage = new FakeStorageService();

        var ownerUser = new FakeCurrentUserService { UserId = Guid.NewGuid(), Role = UserRole.Owner };
        await using var seedDb = CreateDb(dbName, clock, ownerUser);
        var seed = await SeedAsync(seedDb);

        var tenantA = new FakeCurrentUserService { UserId = seed.TenantAUserId, Role = UserRole.Tenant };
        await using var db = CreateDb(dbName, clock, tenantA);
        var service = CreateService(db, tenantA, clock, storage);

        var created = await service.CreateTicketAsync(new CreateTicketRequestDto
        {
            Title = "Rò rỉ nước dưới bồn rửa mặt",
            Description = "Nước chảy liên tục từ ống xả, em có ở phòng sau 17h30.",
            Severity = "HIGH"
        });

        Assert.Equal("TK-202701-001", created.TicketCode);
        Assert.Equal("NEW", created.Status);
        Assert.Equal("Mới", created.StatusLabel);
        Assert.Equal("HIGH", created.Severity);
        Assert.Equal("Cao", created.SeverityLabel);
        Assert.Equal(seed.RoomA101Id, created.RoomId);
        Assert.Equal("A101", created.RoomNumber);
        Assert.Equal(seed.TenantAId, created.TenantId);
        Assert.Empty(created.Images);
        Assert.Equal(TimeSpan.FromHours(7), created.CreatedAt.Offset);
    }

    [Fact]
    public async Task CreateTicket_WithThreeValidImages_UploadsToPrivateBucket_AndReturnsSignedUrls900s()
    {
        var dbName = Guid.NewGuid().ToString("N");
        var clock = new FakeDateTimeProvider();
        var storage = new FakeStorageService();

        var ownerUser = new FakeCurrentUserService { UserId = Guid.NewGuid(), Role = UserRole.Owner };
        await using var seedDb = CreateDb(dbName, clock, ownerUser);
        var seed = await SeedAsync(seedDb);

        var tenantA = new FakeCurrentUserService { UserId = seed.TenantAUserId, Role = UserRole.Tenant };
        await using var db = CreateDb(dbName, clock, tenantA);
        var service = CreateService(db, tenantA, clock, storage);

        var images = new[]
        {
            MakeImage("anh-1.jpg", "image/jpeg", 1024),
            MakeImage("anh-2.png", "image/png", 2048),
            MakeImage("anh-3.webp", "image/webp", 3072)
        };

        var created = await service.CreateTicketAsync(
            new CreateTicketRequestDto
            {
                Title = "Hỏng ổ cắm gần bàn học",
                Description = "Ổ cắm bị lỏng và có tia lửa nhẹ khi cắm sạc laptop.",
                Severity = "URGENT"
            },
            images);

        Assert.Equal(3, storage.UploadedPrivate.Count);
        Assert.All(storage.UploadedPrivate, item => Assert.Equal("private-documents", item.Bucket));
        Assert.Equal(3, created.Images.Count);
        Assert.All(created.Images, img =>
        {
            Assert.Equal(BusinessRulesConstants.DefaultSignedUrlExpirySeconds, img.ExpiresInSeconds);
            Assert.Contains("private-documents/tickets/TK-202701-001/", img.SignedUrl);
        });

        var savedEntity = await db.Tickets.IgnoreQueryFilters().FirstAsync(t => t.Id == created.Id);
        Assert.NotNull(savedEntity.ImageKey1);
        Assert.NotNull(savedEntity.ImageKey2);
        Assert.NotNull(savedEntity.ImageKey3);
    }

    [Fact]
    public async Task CreateTicket_MultipleInSameMonth_IncrementsTicketCodeSequentially()
    {
        var dbName = Guid.NewGuid().ToString("N");
        var clock = new FakeDateTimeProvider();
        var storage = new FakeStorageService();

        var ownerUser = new FakeCurrentUserService { UserId = Guid.NewGuid(), Role = UserRole.Owner };
        await using var seedDb = CreateDb(dbName, clock, ownerUser);
        var seed = await SeedAsync(seedDb);

        var tenantA = new FakeCurrentUserService { UserId = seed.TenantAUserId, Role = UserRole.Tenant };
        var tenantB = new FakeCurrentUserService { UserId = seed.TenantBUserId, Role = UserRole.Tenant };

        await using var dbA = CreateDb(dbName, clock, tenantA);
        var serviceA = CreateService(dbA, tenantA, clock, storage);
        var first = await serviceA.CreateTicketAsync(new CreateTicketRequestDto
        {
            Title = "Bóng đèn ban công cháy",
            Description = "Đèn ngoài ban công không sáng từ tối qua.",
            Severity = "LOW"
        });

        await using var dbB = CreateDb(dbName, clock, tenantB);
        var serviceB = CreateService(dbB, tenantB, clock, storage);
        var second = await serviceB.CreateTicketAsync(new CreateTicketRequestDto
        {
            Title = "Máy lạnh không lạnh",
            Description = "Bật 18 độ nhưng chỉ thổi gió thường.",
            Severity = "MEDIUM"
        });

        Assert.Equal("TK-202701-001", first.TicketCode);
        Assert.Equal("TK-202701-002", second.TicketCode);
    }

    [Fact]
    public async Task CreateTicket_AutomaticallyNotifiesAssignedManagerAndOwnerWithoutDuplicates()
    {
        var dbName = Guid.NewGuid().ToString("N");
        var clock = new FakeDateTimeProvider();
        var storage = new FakeStorageService();

        var ownerUser = new FakeCurrentUserService { UserId = Guid.NewGuid(), Role = UserRole.Owner };
        await using var seedDb = CreateDb(dbName, clock, ownerUser);
        var seed = await SeedAsync(seedDb);

        var tenantA = new FakeCurrentUserService { UserId = seed.TenantAUserId, Role = UserRole.Tenant };
        await using var db = CreateDb(dbName, clock, tenantA);
        var service = CreateService(db, tenantA, clock, storage);

        var created = await service.CreateTicketAsync(new CreateTicketRequestDto
        {
            Title = "Khóa cửa chính bị kẹt",
            Description = "Cắm chìa khóa rất khó vặn mở.",
            Severity = "URGENT"
        });

        var notifications = await db.Notifications
            .IgnoreQueryFilters()
            .Where(n => n.Type == NotificationType.Ticket)
            .ToListAsync();

        Assert.Equal(2, notifications.Count);
        Assert.Contains(notifications, n => n.UserId == seed.ManagerAId && n.Title.Contains(created.TicketCode));
        Assert.Contains(notifications, n => n.UserId == seed.OwnerId && n.Title.Contains(created.TicketCode));
        Assert.DoesNotContain(notifications, n => n.UserId == seed.ManagerBId);
        Assert.All(notifications, n => Assert.False(n.IsRead));
    }

    [Fact]
    public async Task CreateTicket_WithFourImages_ThrowsBusinessRuleException_FR30()
    {
        var dbName = Guid.NewGuid().ToString("N");
        var clock = new FakeDateTimeProvider();
        var storage = new FakeStorageService();

        var ownerUser = new FakeCurrentUserService { UserId = Guid.NewGuid(), Role = UserRole.Owner };
        await using var seedDb = CreateDb(dbName, clock, ownerUser);
        var seed = await SeedAsync(seedDb);

        var tenantA = new FakeCurrentUserService { UserId = seed.TenantAUserId, Role = UserRole.Tenant };
        await using var db = CreateDb(dbName, clock, tenantA);
        var service = CreateService(db, tenantA, clock, storage);

        var fourImages = new[]
        {
            MakeImage("1.jpg"),
            MakeImage("2.jpg"),
            MakeImage("3.jpg"),
            MakeImage("4.jpg")
        };

        var ex = await Assert.ThrowsAsync<BusinessRuleException>(() =>
            service.CreateTicketAsync(
                new CreateTicketRequestDto
                {
                    Title = "Thấm tường nhà tắm",
                    Description = "Tường bị ẩm mốc góc trần.",
                    Severity = "MEDIUM"
                },
                fourImages));

        Assert.Equal("FR-30", ex.RuleCode);
        Assert.Empty(storage.UploadedPrivate);
    }

    [Fact]
    public async Task CreateTicket_WithInvalidFileFormatOrOver5MB_ThrowsBusinessRuleException()
    {
        var dbName = Guid.NewGuid().ToString("N");
        var clock = new FakeDateTimeProvider();
        var storage = new FakeStorageService();

        var ownerUser = new FakeCurrentUserService { UserId = Guid.NewGuid(), Role = UserRole.Owner };
        await using var seedDb = CreateDb(dbName, clock, ownerUser);
        var seed = await SeedAsync(seedDb);

        var tenantA = new FakeCurrentUserService { UserId = seed.TenantAUserId, Role = UserRole.Tenant };
        await using var db = CreateDb(dbName, clock, tenantA);
        var service = CreateService(db, tenantA, clock, storage);

        await Assert.ThrowsAsync<BusinessRuleException>(() =>
            service.CreateTicketAsync(
                new CreateTicketRequestDto
                {
                    Title = "Sự cố test",
                    Description = "Đính kèm file sai định dạng",
                    Severity = "LOW"
                },
                new[] { MakeImage("malicious.pdf", "application/pdf", 1024) }));

        await Assert.ThrowsAsync<BusinessRuleException>(() =>
            service.CreateTicketAsync(
                new CreateTicketRequestDto
                {
                    Title = "Sự cố test",
                    Description = "Đính kèm ảnh quá 5MB",
                    Severity = "LOW"
                },
                new[] { MakeImage("huge.jpg", "image/jpeg", BusinessRulesConstants.MaxTicketImageSizeBytes + 1) }));
    }

    [Fact]
    public async Task CreateTicket_WithMissingFieldsOrInvalidSeverity_ThrowsValidationException()
    {
        var dbName = Guid.NewGuid().ToString("N");
        var clock = new FakeDateTimeProvider();
        var storage = new FakeStorageService();

        var ownerUser = new FakeCurrentUserService { UserId = Guid.NewGuid(), Role = UserRole.Owner };
        await using var seedDb = CreateDb(dbName, clock, ownerUser);
        var seed = await SeedAsync(seedDb);

        var tenantA = new FakeCurrentUserService { UserId = seed.TenantAUserId, Role = UserRole.Tenant };
        await using var db = CreateDb(dbName, clock, tenantA);
        var service = CreateService(db, tenantA, clock, storage);

        var ex = await Assert.ThrowsAsync<ValidationException>(() =>
            service.CreateTicketAsync(new CreateTicketRequestDto
            {
                Title = "   ",
                Description = "",
                Severity = "CRITICAL"
            }));

        Assert.True(ex.Errors.ContainsKey("Title"));
        Assert.True(ex.Errors.ContainsKey("Description"));
        Assert.True(ex.Errors.ContainsKey("Severity"));
    }

    [Fact]
    public async Task CreateTicket_WhenTenantHasNoActiveContract_ThrowsBusinessRuleException()
    {
        var dbName = Guid.NewGuid().ToString("N");
        var clock = new FakeDateTimeProvider();
        var storage = new FakeStorageService();

        var ownerUser = new FakeCurrentUserService { UserId = Guid.NewGuid(), Role = UserRole.Owner };
        await using var seedDb = CreateDb(dbName, clock, ownerUser);
        var seed = await SeedAsync(seedDb);

        var tenantNoContract = new FakeCurrentUserService { UserId = seed.TenantNoContractUserId, Role = UserRole.Tenant };
        await using var db = CreateDb(dbName, clock, tenantNoContract);
        var service = CreateService(db, tenantNoContract, clock, storage);

        var ex = await Assert.ThrowsAsync<BusinessRuleException>(() =>
            service.CreateTicketAsync(new CreateTicketRequestDto
            {
                Title = "Hỏng quạt trần",
                Description = "Quạt không quay.",
                Severity = "MEDIUM"
            }));

        Assert.Equal("FR-30", ex.RuleCode);
    }

    [Fact]
    public async Task CreateTicket_WhenCalledByOwnerOrManager_ThrowsForbiddenAccessException()
    {
        var dbName = Guid.NewGuid().ToString("N");
        var clock = new FakeDateTimeProvider();
        var storage = new FakeStorageService();

        var ownerUser = new FakeCurrentUserService { UserId = Guid.NewGuid(), Role = UserRole.Owner };
        await using var seedDb = CreateDb(dbName, clock, ownerUser);
        var seed = await SeedAsync(seedDb);

        var owner = new FakeCurrentUserService { UserId = seed.OwnerId, Role = UserRole.Owner };
        await using var dbOwner = CreateDb(dbName, clock, owner);
        var ownerService = CreateService(dbOwner, owner, clock, storage);

        await Assert.ThrowsAsync<ForbiddenAccessException>(() =>
            ownerService.CreateTicketAsync(new CreateTicketRequestDto
            {
                Title = "Test Owner",
                Description = "Chủ trọ không tạo ticket thay khách.",
                Severity = "LOW"
            }));

        var managerA = new FakeCurrentUserService
        {
            UserId = seed.ManagerAId,
            Role = UserRole.Manager,
            AssignedBuildingIds = new[] { seed.BuildingAId }
        };
        await using var dbManager = CreateDb(dbName, clock, managerA);
        var managerService = CreateService(dbManager, managerA, clock, storage);

        await Assert.ThrowsAsync<ForbiddenAccessException>(() =>
            managerService.CreateTicketAsync(new CreateTicketRequestDto
            {
                Title = "Test Manager",
                Description = "Quản lý không tạo ticket thay khách.",
                Severity = "LOW"
            }));
    }

    [Fact]
    public async Task CreateTicket_WhenSecondImageUploadFails_CleansUpFirstUploadedImage()
    {
        var dbName = Guid.NewGuid().ToString("N");
        var clock = new FakeDateTimeProvider();
        var storage = new FakeStorageService { FailOnUploadNumber = 2 };

        var ownerUser = new FakeCurrentUserService { UserId = Guid.NewGuid(), Role = UserRole.Owner };
        await using var seedDb = CreateDb(dbName, clock, ownerUser);
        var seed = await SeedAsync(seedDb);

        var tenantA = new FakeCurrentUserService { UserId = seed.TenantAUserId, Role = UserRole.Tenant };
        await using var db = CreateDb(dbName, clock, tenantA);
        var service = CreateService(db, tenantA, clock, storage);

        await Assert.ThrowsAsync<IOException>(() =>
            service.CreateTicketAsync(
                new CreateTicketRequestDto
                {
                    Title = "Sự cố lỗi mạng lưu trữ",
                    Description = "Kiểm tra dọn rác tệp tạm.",
                    Severity = "HIGH"
                },
                new[] { MakeImage("1.jpg"), MakeImage("2.jpg") }));

        Assert.Single(storage.UploadedPrivate);
        Assert.Single(storage.Deleted);
        Assert.Equal(storage.UploadedPrivate[0].Key, storage.Deleted[0].Key);
    }

    [Fact]
    public async Task GetTickets_ForTenant_ReturnsOnlyOwnTickets_AndSupportsFilters()
    {
        var dbName = Guid.NewGuid().ToString("N");
        var clock = new FakeDateTimeProvider();
        var storage = new FakeStorageService();

        var ownerUser = new FakeCurrentUserService { UserId = Guid.NewGuid(), Role = UserRole.Owner };
        await using var seedDb = CreateDb(dbName, clock, ownerUser);
        var seed = await SeedAsync(seedDb);

        var tenantA = new FakeCurrentUserService { UserId = seed.TenantAUserId, Role = UserRole.Tenant };
        var tenantB = new FakeCurrentUserService { UserId = seed.TenantBUserId, Role = UserRole.Tenant };

        await using (var dbA = CreateDb(dbName, clock, tenantA))
        {
            var svcA = CreateService(dbA, tenantA, clock, storage);
            await svcA.CreateTicketAsync(new CreateTicketRequestDto
            {
                Title = "Vòi sen rò nước",
                Description = "Chảy liên tục.",
                Severity = "HIGH"
            });
            await svcA.CreateTicketAsync(new CreateTicketRequestDto
            {
                Title = "Wifi phòng yếu",
                Description = "Mất kết nối vào buổi tối.",
                Severity = "LOW"
            });
        }

        await using (var dbB = CreateDb(dbName, clock, tenantB))
        {
            var svcB = CreateService(dbB, tenantB, clock, storage);
            await svcB.CreateTicketAsync(new CreateTicketRequestDto
            {
                Title = "Hỏng điều hòa B201",
                Description = "Không mát.",
                Severity = "URGENT"
            });
        }

        await using var queryDb = CreateDb(dbName, clock, tenantA);
        var queryService = CreateService(queryDb, tenantA, clock, storage);

        var allOwn = await queryService.GetTicketsAsync(new TicketListQueryDto());
        Assert.Equal(2, allOwn.TotalCount);
        Assert.All(allOwn.Items, item => Assert.Equal(seed.TenantAId, item.TenantId));

        var filtered = await queryService.GetTicketsAsync(new TicketListQueryDto
        {
            Severity = "HIGH",
            Search = "vòi sen"
        });
        Assert.Equal(1, filtered.TotalCount);
        Assert.Equal("Vòi sen rò nước", filtered.Items.First().Title);
    }

    [Fact]
    public async Task GetTickets_And_GetTicketById_EnforcesManagerBuildingScope_BR14()
    {
        var dbName = Guid.NewGuid().ToString("N");
        var clock = new FakeDateTimeProvider();
        var storage = new FakeStorageService();

        var ownerUser = new FakeCurrentUserService { UserId = Guid.NewGuid(), Role = UserRole.Owner };
        await using var seedDb = CreateDb(dbName, clock, ownerUser);
        var seed = await SeedAsync(seedDb);

        var tenantA = new FakeCurrentUserService { UserId = seed.TenantAUserId, Role = UserRole.Tenant };
        var tenantB = new FakeCurrentUserService { UserId = seed.TenantBUserId, Role = UserRole.Tenant };

        Guid ticketAId;
        Guid ticketBId;

        await using (var dbA = CreateDb(dbName, clock, tenantA))
        {
            var svcA = CreateService(dbA, tenantA, clock, storage);
            ticketAId = (await svcA.CreateTicketAsync(new CreateTicketRequestDto
            {
                Title = "Sự cố dãy A",
                Description = "Chi tiết dãy A.",
                Severity = "MEDIUM"
            })).Id;
        }

        await using (var dbB = CreateDb(dbName, clock, tenantB))
        {
            var svcB = CreateService(dbB, tenantB, clock, storage);
            ticketBId = (await svcB.CreateTicketAsync(new CreateTicketRequestDto
            {
                Title = "Sự cố dãy B",
                Description = "Chi tiết dãy B.",
                Severity = "HIGH"
            })).Id;
        }

        var managerA = new FakeCurrentUserService
        {
            UserId = seed.ManagerAId,
            Role = UserRole.Manager,
            AssignedBuildingIds = new[] { seed.BuildingAId }
        };

        await using var dbManager = CreateDb(dbName, clock, managerA);
        var managerService = CreateService(dbManager, managerA, clock, storage);

        var list = await managerService.GetTicketsAsync(new TicketListQueryDto());
        Assert.Equal(1, list.TotalCount);
        Assert.Equal(ticketAId, list.Items.First().Id);

        var detailA = await managerService.GetTicketByIdAsync(ticketAId);
        Assert.Equal("A101", detailA.RoomNumber);

        // Chặn Manager Dãy A lọc hoặc mở trực tiếp phiếu thuộc Dãy B (BR-14)
        await Assert.ThrowsAsync<ForbiddenAccessException>(() =>
            managerService.GetTicketsAsync(new TicketListQueryDto { BuildingId = seed.BuildingBId }));

        await Assert.ThrowsAsync<ForbiddenAccessException>(() =>
            managerService.GetTicketByIdAsync(ticketBId));
    }

    [Fact]
    public async Task GetTicketById_AllowsOwnerAndTicketOwner_BlocksOtherTenant_AndReturnsSignedUrls()
    {
        var dbName = Guid.NewGuid().ToString("N");
        var clock = new FakeDateTimeProvider();
        var storage = new FakeStorageService();

        var ownerUser = new FakeCurrentUserService { UserId = Guid.NewGuid(), Role = UserRole.Owner };
        await using var seedDb = CreateDb(dbName, clock, ownerUser);
        var seed = await SeedAsync(seedDb);

        var tenantA = new FakeCurrentUserService { UserId = seed.TenantAUserId, Role = UserRole.Tenant };
        Guid ticketAId;
        await using (var dbA = CreateDb(dbName, clock, tenantA))
        {
            var svcA = CreateService(dbA, tenantA, clock, storage);
            var created = await svcA.CreateTicketAsync(
                new CreateTicketRequestDto
                {
                    Title = "Cửa sổ bung bản lề",
                    Description = "Cần thợ gia cố lại ốc vít.",
                    Severity = "HIGH"
                },
                new[] { MakeImage("ban-le.png", "image/png", 1024) });
            ticketAId = created.Id;
        }

        // Tenant A chính chủ xem được kèm Signed URL 900s
        await using (var dbA = CreateDb(dbName, clock, tenantA))
        {
            var svcA = CreateService(dbA, tenantA, clock, storage);
            var detail = await svcA.GetTicketByIdAsync(ticketAId);
            Assert.Single(detail.Images);
            Assert.Equal(900, detail.Images[0].ExpiresInSeconds);
        }

        // Owner xem toàn hệ thống
        var owner = new FakeCurrentUserService { UserId = seed.OwnerId, Role = UserRole.Owner };
        await using (var dbOwner = CreateDb(dbName, clock, owner))
        {
            var svcOwner = CreateService(dbOwner, owner, clock, storage);
            var detail = await svcOwner.GetTicketByIdAsync(ticketAId);
            Assert.Equal(ticketAId, detail.Id);
            Assert.Single(detail.Images);
        }

        // Tenant B bị chặn 403 Forbidden
        var tenantB = new FakeCurrentUserService { UserId = seed.TenantBUserId, Role = UserRole.Tenant };
        await using (var dbB = CreateDb(dbName, clock, tenantB))
        {
            var svcB = CreateService(dbB, tenantB, clock, storage);
            await Assert.ThrowsAsync<ForbiddenAccessException>(() => svcB.GetTicketByIdAsync(ticketAId));
        }
    }
}
