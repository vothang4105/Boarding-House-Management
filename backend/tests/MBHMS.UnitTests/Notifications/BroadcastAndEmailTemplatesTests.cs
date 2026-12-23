using MBHMS.Application.Common.Interfaces;
using MBHMS.Application.Features.Notifications.DTOs;
using MBHMS.Application.Features.Notifications.Validators;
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

namespace MBHMS.UnitTests.Notifications;

public class BroadcastAndEmailTemplatesTests
{
    private sealed class FakeDateTimeProvider : IDateTimeProvider
    {
        public DateTimeOffset Current { get; set; } = new(2027, 1, 7, 10, 30, 0, TimeSpan.FromHours(7));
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

    private sealed class FakeEmailService : IEmailService
    {
        public List<(string To, string Subject, string Body)> SentEmails { get; } = new();
        public HashSet<string> FailingRecipients { get; } = new(StringComparer.OrdinalIgnoreCase);

        public Task SendEmailAsync(string to, string subject, string body, bool isHtml = true, CancellationToken cancellationToken = default)
        {
            if (FailingRecipients.Contains(to))
            {
                throw new InvalidOperationException($"Simulated Resend failure for {to}");
            }

            SentEmails.Add((to, subject, body));
            return Task.CompletedTask;
        }

        public Task SendEmailWithAttachmentAsync(string to, string subject, string body, byte[] attachmentBytes, string attachmentFileName, CancellationToken cancellationToken = default)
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

    private static NotificationService CreateService(
        AppDbContext db,
        ICurrentUserService currentUser,
        IDateTimeProvider clock,
        FakeEmailService? emailService = null)
    {
        var config = new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["Frontend:BaseUrl"] = "https://mbhms.demo"
            })
            .Build();

        return new NotificationService(
            db,
            currentUser,
            clock,
            emailService ?? new FakeEmailService(),
            config,
            new BroadcastBuildingNotificationRequestValidator());
    }

    private sealed record SeedData(
        Guid OwnerId,
        Guid ManagerAId,
        Guid TenantA1UserId,
        Guid TenantA2UserId,
        Guid TenantB1UserId,
        Guid TenantExpiredUserId,
        Guid BuildingAId,
        Guid BuildingBId,
        Guid BuildingEmptyId);

    private static async Task<SeedData> SeedAsync(AppDbContext db)
    {
        var ownerId = Guid.NewGuid();
        var managerAId = Guid.NewGuid();
        var tenantA1UserId = Guid.NewGuid();
        var tenantA2UserId = Guid.NewGuid();
        var tenantB1UserId = Guid.NewGuid();
        var tenantExpiredUserId = Guid.NewGuid();

        var buildingAId = Guid.NewGuid();
        var buildingBId = Guid.NewGuid();
        var buildingEmptyId = Guid.NewGuid();

        var roomA101Id = Guid.NewGuid();
        var roomA102Id = Guid.NewGuid();
        var roomA103Id = Guid.NewGuid();
        var roomA104Id = Guid.NewGuid();
        var roomB201Id = Guid.NewGuid();
        var roomC301Id = Guid.NewGuid();

        var tenantA1Id = Guid.NewGuid();
        var tenantA2Id = Guid.NewGuid();
        var tenantA3NoUserId = Guid.NewGuid();
        var tenantB1Id = Guid.NewGuid();
        var tenantExpiredId = Guid.NewGuid();

        db.Users.AddRange(
            new User { Id = ownerId, Email = "owner@mbhms.vn", PasswordHash = "hash", FullName = "Nguyễn Thị Lan", PhoneNumber = "0909123456", Role = UserRole.Owner, IsActive = true },
            new User { Id = managerAId, Email = "mana@mbhms.vn", PasswordHash = "hash", FullName = "Trần Quốc Bảo", PhoneNumber = "0912345678", Role = UserRole.Manager, IsActive = true },
            new User { Id = tenantA1UserId, Email = "minh.a1@sv.vn", PasswordHash = "hash", FullName = "Nguyễn Văn Minh", PhoneNumber = "0987654321", Role = UserRole.Tenant, IsActive = true },
            new User { Id = tenantA2UserId, Email = "linh.a2@sv.vn", PasswordHash = "hash", FullName = "Phạm Thùy Linh", PhoneNumber = "0987654322", Role = UserRole.Tenant, IsActive = true },
            new User { Id = tenantB1UserId, Email = "khoa.b1@sv.vn", PasswordHash = "hash", FullName = "Lê Anh Khoa", PhoneNumber = "0987654323", Role = UserRole.Tenant, IsActive = true },
            new User { Id = tenantExpiredUserId, Email = "cu.a@sv.vn", PasswordHash = "hash", FullName = "Trần Cũ", PhoneNumber = "0987654324", Role = UserRole.Tenant, IsActive = true });

        db.Buildings.AddRange(
            new Building { Id = buildingAId, Name = "Dãy A - Khu ĐHQG", Address = "Thủ Đức", TotalRooms = 24, ManagerId = managerAId },
            new Building { Id = buildingBId, Name = "Dãy B - Khu ĐHQG", Address = "Thủ Đức", TotalRooms = 20, ManagerId = ownerId },
            new Building { Id = buildingEmptyId, Name = "Dãy C - Mới xây", Address = "Thủ Đức", TotalRooms = 10, ManagerId = ownerId });

        db.Rooms.AddRange(
            new Room { Id = roomA101Id, BuildingId = buildingAId, RoomNumber = "A101", RoomType = RoomType.Double, AreaSquareMeters = 22, BasePrice = 2500000m, MaxOccupants = 2, Status = RoomStatus.Occupied },
            new Room { Id = roomA102Id, BuildingId = buildingAId, RoomNumber = "A102", RoomType = RoomType.Single, AreaSquareMeters = 18, BasePrice = 1800000m, MaxOccupants = 1, Status = RoomStatus.Occupied },
            new Room { Id = roomA103Id, BuildingId = buildingAId, RoomNumber = "A103", RoomType = RoomType.Single, AreaSquareMeters = 18, BasePrice = 1800000m, MaxOccupants = 1, Status = RoomStatus.Occupied },
            new Room { Id = roomA104Id, BuildingId = buildingAId, RoomNumber = "A104", RoomType = RoomType.Single, AreaSquareMeters = 18, BasePrice = 1800000m, MaxOccupants = 1, Status = RoomStatus.Empty },
            new Room { Id = roomB201Id, BuildingId = buildingBId, RoomNumber = "B201", RoomType = RoomType.Single, AreaSquareMeters = 18, BasePrice = 2000000m, MaxOccupants = 1, Status = RoomStatus.Occupied },
            new Room { Id = roomC301Id, BuildingId = buildingEmptyId, RoomNumber = "C301", RoomType = RoomType.Single, AreaSquareMeters = 18, BasePrice = 2000000m, MaxOccupants = 1, Status = RoomStatus.Empty });

        db.Tenants.AddRange(
            new Tenant { Id = tenantA1Id, UserId = tenantA1UserId, FullName = "Nguyễn Văn Minh", IdentityNumber = "079204001111", PhoneNumber = "0987654321", Email = "minh.a1@sv.vn" },
            new Tenant { Id = tenantA2Id, UserId = tenantA2UserId, FullName = "Phạm Thùy Linh", IdentityNumber = "079204002222", PhoneNumber = "0987654322", Email = "linh.a2@sv.vn" },
            new Tenant { Id = tenantA3NoUserId, UserId = null, FullName = "Võ Không Tài Khoản", IdentityNumber = "079204003333", PhoneNumber = "0987654325", Email = "nouser.a3@sv.vn" },
            new Tenant { Id = tenantB1Id, UserId = tenantB1UserId, FullName = "Lê Anh Khoa", IdentityNumber = "079204004444", PhoneNumber = "0987654323", Email = "khoa.b1@sv.vn" },
            new Tenant { Id = tenantExpiredId, UserId = tenantExpiredUserId, FullName = "Trần Cũ", IdentityNumber = "079204005555", PhoneNumber = "0987654324", Email = "cu.a@sv.vn" });

        db.Contracts.AddRange(
            new Contract
            {
                Id = Guid.NewGuid(),
                ContractCode = "HD-A101-202609",
                RoomId = roomA101Id,
                RepresentativeTenantId = tenantA1Id,
                StartDate = new DateOnly(2026, 9, 1),
                EndDate = new DateOnly(2027, 8, 31),
                MonthlyRent = 2500000m,
                DepositAmount = 2500000m,
                Status = ContractStatus.Active
            },
            new Contract
            {
                Id = Guid.NewGuid(),
                ContractCode = "HD-A102-202609",
                RoomId = roomA102Id,
                RepresentativeTenantId = tenantA2Id,
                StartDate = new DateOnly(2026, 9, 1),
                EndDate = new DateOnly(2027, 8, 31),
                MonthlyRent = 1800000m,
                DepositAmount = 1800000m,
                Status = ContractStatus.Active
            },
            new Contract
            {
                Id = Guid.NewGuid(),
                ContractCode = "HD-A103-202609",
                RoomId = roomA103Id,
                RepresentativeTenantId = tenantA3NoUserId,
                StartDate = new DateOnly(2026, 9, 1),
                EndDate = new DateOnly(2027, 8, 31),
                MonthlyRent = 1800000m,
                DepositAmount = 1800000m,
                Status = ContractStatus.Active
            },
            new Contract
            {
                Id = Guid.NewGuid(),
                ContractCode = "HD-A104-202501",
                RoomId = roomA104Id,
                RepresentativeTenantId = tenantExpiredId,
                StartDate = new DateOnly(2025, 1, 1),
                EndDate = new DateOnly(2026, 1, 1),
                MonthlyRent = 1800000m,
                DepositAmount = 1800000m,
                Status = ContractStatus.Expired
            },
            new Contract
            {
                Id = Guid.NewGuid(),
                ContractCode = "HD-B201-202609",
                RoomId = roomB201Id,
                RepresentativeTenantId = tenantB1Id,
                StartDate = new DateOnly(2026, 9, 1),
                EndDate = new DateOnly(2027, 8, 31),
                MonthlyRent = 2000000m,
                DepositAmount = 2000000m,
                Status = ContractStatus.Active
            });

        await db.SaveChangesAsync();

        return new SeedData(
            ownerId,
            managerAId,
            tenantA1UserId,
            tenantA2UserId,
            tenantB1UserId,
            tenantExpiredUserId,
            buildingAId,
            buildingBId,
            buildingEmptyId);
    }

    [Fact]
    public async Task Broadcast_ByOwner_SendsInAppAndEmailOnlyToActiveTenantsOfTargetBuilding()
    {
        var dbName = Guid.NewGuid().ToString("N");
        var clock = new FakeDateTimeProvider();
        var email = new FakeEmailService();

        var ownerSeed = new FakeCurrentUserService { UserId = Guid.NewGuid(), Role = UserRole.Owner };
        await using var seedDb = CreateDb(dbName, clock, ownerSeed);
        var seed = await SeedAsync(seedDb);

        var owner = new FakeCurrentUserService { UserId = seed.OwnerId, Role = UserRole.Owner };
        await using var db = CreateDb(dbName, clock, owner);
        var service = CreateService(db, owner, clock, email);

        var result = await service.BroadcastToBuildingAsync(new BroadcastBuildingNotificationRequestDto
        {
            BuildingId = seed.BuildingAId,
            Title = "Lịch vệ sinh bể nước định kỳ",
            Content = "Từ 08:00 đến 11:00 Chủ nhật sẽ tạm ngưng cấp nước.",
            SendEmail = true
        });

        Assert.Equal(seed.BuildingAId, result.BuildingId);
        Assert.Equal("Dãy A - Khu ĐHQG", result.BuildingName);
        Assert.Equal(3, result.RecipientCount);
        Assert.Equal(2, result.InAppSentCount); // A1 & A2 có UserId; A3 không có UserId
        Assert.Equal(3, result.EmailSentCount); // A1, A2 và A3 đều có email
        Assert.Equal(0, result.EmailFailedCount);

        var allNotifs = await db.Notifications.IgnoreQueryFilters().ToListAsync();
        Assert.Equal(2, allNotifs.Count);
        Assert.All(allNotifs, n =>
        {
            Assert.Equal(NotificationType.System, n.Type);
            Assert.False(n.IsRead);
            Assert.Equal("Lịch vệ sinh bể nước định kỳ", n.Title);
            Assert.Contains("Dãy A - Khu ĐHQG", n.Content);
        });
        Assert.DoesNotContain(allNotifs, n => n.UserId == seed.TenantB1UserId);
        Assert.DoesNotContain(allNotifs, n => n.UserId == seed.TenantExpiredUserId);

        Assert.Equal(3, email.SentEmails.Count);
        Assert.Contains(email.SentEmails, e => e.To == "minh.a1@sv.vn");
        Assert.Contains(email.SentEmails, e => e.To == "linh.a2@sv.vn");
        Assert.Contains(email.SentEmails, e => e.To == "nouser.a3@sv.vn");
        Assert.DoesNotContain(email.SentEmails, e => e.To == "khoa.b1@sv.vn");
    }

    [Fact]
    public async Task Broadcast_DeduplicatesTenantWithMultipleActiveContractsInSameBuilding()
    {
        var dbName = Guid.NewGuid().ToString("N");
        var clock = new FakeDateTimeProvider();
        var email = new FakeEmailService();

        var ownerSeed = new FakeCurrentUserService { UserId = Guid.NewGuid(), Role = UserRole.Owner };
        await using var seedDb = CreateDb(dbName, clock, ownerSeed);
        var seed = await SeedAsync(seedDb);

        // Khách A1 thuê thêm phòng A105 trong cùng Dãy A
        var extraRoomId = Guid.NewGuid();
        var tenantA1 = await seedDb.Tenants.IgnoreQueryFilters().FirstAsync(t => t.UserId == seed.TenantA1UserId);
        seedDb.Rooms.Add(new Room
        {
            Id = extraRoomId,
            BuildingId = seed.BuildingAId,
            RoomNumber = "A105",
            RoomType = RoomType.Single,
            AreaSquareMeters = 18,
            BasePrice = 1800000m,
            MaxOccupants = 1,
            Status = RoomStatus.Occupied
        });
        seedDb.Contracts.Add(new Contract
        {
            Id = Guid.NewGuid(),
            ContractCode = "HD-A105-202610",
            RoomId = extraRoomId,
            RepresentativeTenantId = tenantA1.Id,
            StartDate = new DateOnly(2026, 10, 1),
            EndDate = new DateOnly(2027, 9, 30),
            MonthlyRent = 1800000m,
            DepositAmount = 1800000m,
            Status = ContractStatus.Active
        });
        await seedDb.SaveChangesAsync();

        var owner = new FakeCurrentUserService { UserId = seed.OwnerId, Role = UserRole.Owner };
        await using var db = CreateDb(dbName, clock, owner);
        var service = CreateService(db, owner, clock, email);

        var result = await service.BroadcastToBuildingAsync(new BroadcastBuildingNotificationRequestDto
        {
            BuildingId = seed.BuildingAId,
            Title = "Thông báo bảo trì Wifi",
            Content = "Bảo trì mạng 15 phút lúc 22:00.",
            SendEmail = true
        });

        Assert.Equal(3, result.RecipientCount);
        Assert.Equal(1, email.SentEmails.Count(e => e.To == "minh.a1@sv.vn"));
    }

    [Fact]
    public async Task Broadcast_WithSendEmailFalse_CreatesInAppOnlyAndSkipsEmailService()
    {
        var dbName = Guid.NewGuid().ToString("N");
        var clock = new FakeDateTimeProvider();
        var email = new FakeEmailService();

        var ownerSeed = new FakeCurrentUserService { UserId = Guid.NewGuid(), Role = UserRole.Owner };
        await using var seedDb = CreateDb(dbName, clock, ownerSeed);
        var seed = await SeedAsync(seedDb);

        var owner = new FakeCurrentUserService { UserId = seed.OwnerId, Role = UserRole.Owner };
        await using var db = CreateDb(dbName, clock, owner);
        var service = CreateService(db, owner, clock, email);

        var result = await service.BroadcastToBuildingAsync(new BroadcastBuildingNotificationRequestDto
        {
            BuildingId = seed.BuildingAId,
            Title = "Nhắc giữ vệ sinh hành lang",
            Content = "Vui lòng để giày dép gọn gàng.",
            SendEmail = false
        });

        Assert.Equal(3, result.RecipientCount);
        Assert.Equal(2, result.InAppSentCount);
        Assert.Equal(0, result.EmailSentCount);
        Assert.Equal(0, result.EmailFailedCount);
        Assert.Empty(email.SentEmails);
    }

    [Fact]
    public async Task Broadcast_WhenOneRecipientEmailFails_StillCommitsInAppAndDeliversRemainingEmails()
    {
        var dbName = Guid.NewGuid().ToString("N");
        var clock = new FakeDateTimeProvider();
        var email = new FakeEmailService();
        email.FailingRecipients.Add("linh.a2@sv.vn");

        var ownerSeed = new FakeCurrentUserService { UserId = Guid.NewGuid(), Role = UserRole.Owner };
        await using var seedDb = CreateDb(dbName, clock, ownerSeed);
        var seed = await SeedAsync(seedDb);

        var owner = new FakeCurrentUserService { UserId = seed.OwnerId, Role = UserRole.Owner };
        await using var db = CreateDb(dbName, clock, owner);
        var service = CreateService(db, owner, clock, email);

        var result = await service.BroadcastToBuildingAsync(new BroadcastBuildingNotificationRequestDto
        {
            BuildingId = seed.BuildingAId,
            Title = "Lịch kiểm tra PCCC",
            Content = "Kiểm tra bình chữa cháy lúc 09:00.",
            SendEmail = true
        });

        Assert.Equal(3, result.RecipientCount);
        Assert.Equal(2, result.InAppSentCount);
        Assert.Equal(2, result.EmailSentCount);
        Assert.Equal(1, result.EmailFailedCount);
        Assert.Equal(2, email.SentEmails.Count);
    }

    [Fact]
    public async Task Broadcast_TenantWithoutUserAccountButHasEmail_StillReceivesEmail()
    {
        var dbName = Guid.NewGuid().ToString("N");
        var clock = new FakeDateTimeProvider();
        var email = new FakeEmailService();

        var ownerSeed = new FakeCurrentUserService { UserId = Guid.NewGuid(), Role = UserRole.Owner };
        await using var seedDb = CreateDb(dbName, clock, ownerSeed);
        var seed = await SeedAsync(seedDb);

        var owner = new FakeCurrentUserService { UserId = seed.OwnerId, Role = UserRole.Owner };
        await using var db = CreateDb(dbName, clock, owner);
        var service = CreateService(db, owner, clock, email);

        var result = await service.BroadcastToBuildingAsync(new BroadcastBuildingNotificationRequestDto
        {
            BuildingId = seed.BuildingAId,
            Title = "Thông báo gửi xe",
            Content = "Sắp xếp xe đúng vạch quy định.",
            SendEmail = true
        });

        Assert.Equal(3, result.RecipientCount);
        Assert.Contains(email.SentEmails, e => e.To == "nouser.a3@sv.vn");
    }

    [Fact]
    public async Task Broadcast_ByManager_ThrowsForbiddenAccessException()
    {
        var dbName = Guid.NewGuid().ToString("N");
        var clock = new FakeDateTimeProvider();

        var ownerSeed = new FakeCurrentUserService { UserId = Guid.NewGuid(), Role = UserRole.Owner };
        await using var seedDb = CreateDb(dbName, clock, ownerSeed);
        var seed = await SeedAsync(seedDb);

        var manager = new FakeCurrentUserService
        {
            UserId = seed.ManagerAId,
            Role = UserRole.Manager,
            AssignedBuildingIds = new[] { seed.BuildingAId }
        };
        await using var db = CreateDb(dbName, clock, manager);
        var service = CreateService(db, manager, clock);

        await Assert.ThrowsAsync<ForbiddenAccessException>(() =>
            service.BroadcastToBuildingAsync(new BroadcastBuildingNotificationRequestDto
            {
                BuildingId = seed.BuildingAId,
                Title = "Thử gửi từ quản lý",
                Content = "Nội dung kiểm tra",
                SendEmail = false
            }));
    }

    [Fact]
    public async Task Broadcast_ByTenant_ThrowsForbiddenAccessException()
    {
        var dbName = Guid.NewGuid().ToString("N");
        var clock = new FakeDateTimeProvider();

        var ownerSeed = new FakeCurrentUserService { UserId = Guid.NewGuid(), Role = UserRole.Owner };
        await using var seedDb = CreateDb(dbName, clock, ownerSeed);
        var seed = await SeedAsync(seedDb);

        var tenant = new FakeCurrentUserService { UserId = seed.TenantA1UserId, Role = UserRole.Tenant };
        await using var db = CreateDb(dbName, clock, tenant);
        var service = CreateService(db, tenant, clock);

        await Assert.ThrowsAsync<ForbiddenAccessException>(() =>
            service.BroadcastToBuildingAsync(new BroadcastBuildingNotificationRequestDto
            {
                BuildingId = seed.BuildingAId,
                Title = "Thử gửi từ khách thuê",
                Content = "Nội dung kiểm tra",
                SendEmail = false
            }));
    }

    [Fact]
    public async Task Broadcast_MissingBuilding_ThrowsNotFoundException()
    {
        var dbName = Guid.NewGuid().ToString("N");
        var clock = new FakeDateTimeProvider();

        var ownerSeed = new FakeCurrentUserService { UserId = Guid.NewGuid(), Role = UserRole.Owner };
        await using var seedDb = CreateDb(dbName, clock, ownerSeed);
        var seed = await SeedAsync(seedDb);

        var owner = new FakeCurrentUserService { UserId = seed.OwnerId, Role = UserRole.Owner };
        await using var db = CreateDb(dbName, clock, owner);
        var service = CreateService(db, owner, clock);

        await Assert.ThrowsAsync<NotFoundException>(() =>
            service.BroadcastToBuildingAsync(new BroadcastBuildingNotificationRequestDto
            {
                BuildingId = Guid.NewGuid(),
                Title = "Thông báo dãy không tồn tại",
                Content = "Nội dung kiểm tra",
                SendEmail = true
            }));
    }

    [Fact]
    public async Task Broadcast_BuildingWithNoActiveContracts_ThrowsBusinessRuleException_FR38()
    {
        var dbName = Guid.NewGuid().ToString("N");
        var clock = new FakeDateTimeProvider();

        var ownerSeed = new FakeCurrentUserService { UserId = Guid.NewGuid(), Role = UserRole.Owner };
        await using var seedDb = CreateDb(dbName, clock, ownerSeed);
        var seed = await SeedAsync(seedDb);

        var owner = new FakeCurrentUserService { UserId = seed.OwnerId, Role = UserRole.Owner };
        await using var db = CreateDb(dbName, clock, owner);
        var service = CreateService(db, owner, clock);

        var ex = await Assert.ThrowsAsync<BusinessRuleException>(() =>
            service.BroadcastToBuildingAsync(new BroadcastBuildingNotificationRequestDto
            {
                BuildingId = seed.BuildingEmptyId,
                Title = "Thông báo dãy trống",
                Content = "Chưa có ai ở",
                SendEmail = true
            }));

        Assert.Equal("FR-38", ex.RuleCode);
    }

    [Fact]
    public async Task Broadcast_InvalidInput_EmptyOrTooLongFields_ThrowsValidationException()
    {
        var dbName = Guid.NewGuid().ToString("N");
        var clock = new FakeDateTimeProvider();

        var ownerSeed = new FakeCurrentUserService { UserId = Guid.NewGuid(), Role = UserRole.Owner };
        await using var seedDb = CreateDb(dbName, clock, ownerSeed);
        var seed = await SeedAsync(seedDb);

        var owner = new FakeCurrentUserService { UserId = seed.OwnerId, Role = UserRole.Owner };
        await using var db = CreateDb(dbName, clock, owner);
        var service = CreateService(db, owner, clock);

        await Assert.ThrowsAsync<ValidationException>(() =>
            service.BroadcastToBuildingAsync(new BroadcastBuildingNotificationRequestDto
            {
                BuildingId = seed.BuildingAId,
                Title = "   ",
                Content = "Nội dung hợp lệ",
                SendEmail = false
            }));

        await Assert.ThrowsAsync<ValidationException>(() =>
            service.BroadcastToBuildingAsync(new BroadcastBuildingNotificationRequestDto
            {
                BuildingId = seed.BuildingAId,
                Title = new string('A', 201),
                Content = "Nội dung hợp lệ",
                SendEmail = false
            }));
    }

    [Fact]
    public void EmailTemplates_InvoicePublished_ContainsVndAmountsAndActionUrl()
    {
        var (subject, html) = EmailTemplateBuilder.BuildInvoicePublishedEmail(
            recipientName: "Nguyễn Văn Minh",
            invoiceCode: "HD202612A101",
            billingMonth: "2026-12",
            roomNumber: "A101",
            buildingName: "Dãy A - Khu ĐHQG",
            dueDate: new DateOnly(2027, 1, 5),
            roomPrice: 2500000m,
            electricityUsageKwh: 100,
            electricityUnitPrice: 3500m,
            electricityAmount: 350000m,
            waterOccupants: 2,
            waterUnitPrice: 100000m,
            waterAmount: 200000m,
            internetOccupants: 2,
            internetUnitPrice: 50000m,
            internetAmount: 100000m,
            wasteAmount: 20000m,
            vehicleCount: 2,
            parkingUnitPrice: 100000m,
            parkingAmount: 200000m,
            extraFeesAmount: 50000m,
            totalAmount: 3420000m,
            actionUrl: "https://mbhms.demo/my-invoices");

        Assert.Contains("HD202612A101", subject);
        Assert.Contains("3.420.000₫", html);
        Assert.Contains("05/01/2027", html);
        Assert.Contains("https://mbhms.demo/my-invoices", html);
    }

    [Fact]
    public void EmailTemplates_OverdueThreeDayFollowUp_ContainsOverdueDaysAndAmount()
    {
        var (subject, html) = EmailTemplateBuilder.BuildInvoiceOverdueReminderEmail(
            recipientName: "Nguyễn Văn Minh",
            invoiceCode: "HD202612A101",
            billingMonth: "2026-12",
            roomNumber: "A101",
            buildingName: "Dãy A - Khu ĐHQG",
            dueDate: new DateOnly(2027, 1, 5),
            overdueDays: 3,
            totalAmount: 3420000m,
            isThreeDayFollowUp: true,
            actionUrl: "https://mbhms.demo/my-invoices");

        Assert.Contains("quá hạn 3 ngày", subject);
        Assert.Contains("3.420.000₫", html);
        Assert.Contains("Trễ 3 ngày", html);
        Assert.Contains("https://mbhms.demo/my-invoices", html);
    }

    [Fact]
    public void EmailTemplates_ContractExpiringReminder_FormatsVietnamDateAndStaffVsTenantCopy()
    {
        var (staffSubject, staffHtml) = EmailTemplateBuilder.BuildContractExpiringReminderEmail(
            recipientName: "Trần Quốc Bảo",
            contractCode: "HD-A101-202609",
            roomNumber: "A101",
            buildingName: "Dãy A - Khu ĐHQG",
            endDate: new DateOnly(2027, 2, 1),
            daysRemaining: 25,
            isStaff: true,
            actionUrl: "https://mbhms.demo/contracts");

        var (_, tenantHtml) = EmailTemplateBuilder.BuildContractExpiringReminderEmail(
            recipientName: "Nguyễn Văn Minh",
            contractCode: "HD-A101-202609",
            roomNumber: "A101",
            buildingName: "Dãy A - Khu ĐHQG",
            endDate: new DateOnly(2027, 2, 1),
            daysRemaining: 25,
            isStaff: false,
            actionUrl: "https://mbhms.demo/my-contracts");

        Assert.Contains("HD-A101-202609", staffSubject);
        Assert.Contains("01/02/2027", staffHtml);
        Assert.Contains("Xem & gia hạn hợp đồng", staffHtml);
        Assert.Contains("Xem chi tiết hợp đồng", tenantHtml);
    }

    [Fact]
    public void EmailTemplates_TicketUpdated_And_Broadcast_HtmlEncodeUntrustedInput()
    {
        var (ticketSubject, ticketHtml) = EmailTemplateBuilder.BuildTicketUpdatedEmail(
            recipientName: "Nguyễn <script>alert(1)</script>",
            ticketCode: "TK-202701-001",
            title: "Rò rỉ <b>ống nước</b>",
            roomNumber: "A101",
            buildingName: "Dãy A",
            statusLabel: "Đang xử lý",
            actionUrl: "https://mbhms.demo/my-tickets");

        Assert.Contains("TK-202701-001", ticketSubject);
        Assert.DoesNotContain("<script>", ticketHtml);
        Assert.Contains("&lt;script&gt;alert(1)&lt;/script&gt;", ticketHtml);
        Assert.Contains("https://mbhms.demo/my-tickets", ticketHtml);

        var (broadcastSubject, broadcastHtml) = EmailTemplateBuilder.BuildBuildingBroadcastEmail(
            recipientName: "Minh",
            buildingName: "Dãy A",
            title: "Cúp nước <img src=x>",
            content: "Dòng 1\nDòng 2 <b>test</b>",
            senderName: "Chị Lan",
            sentAt: new DateTimeOffset(2027, 1, 7, 10, 30, 0, TimeSpan.FromHours(7)),
            actionUrl: "https://mbhms.demo/portal");

        Assert.Contains("Dãy A", broadcastSubject);
        Assert.DoesNotContain("<img src=x>", broadcastHtml);
        Assert.DoesNotContain("<b>test</b>", broadcastHtml);
        Assert.Contains("1<br />", broadcastHtml);
        Assert.Contains("&lt;b&gt;test&lt;/b&gt;", broadcastHtml);
        Assert.Contains("10:30", broadcastHtml);
        Assert.Contains("07/01/2027", broadcastHtml);
        Assert.Contains("https://mbhms.demo/portal", broadcastHtml);
    }
}
