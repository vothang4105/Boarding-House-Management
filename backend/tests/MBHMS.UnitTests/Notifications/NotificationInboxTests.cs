using MBHMS.Application.Common.Interfaces;
using MBHMS.Application.Features.Notifications.DTOs;
using MBHMS.Application.Features.Notifications.Validators;
using MBHMS.Application.Features.Tickets.DTOs;
using MBHMS.Application.Features.Tickets.Validators;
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

namespace MBHMS.UnitTests.Notifications;

public class NotificationInboxTests
{
    private sealed class FakeDateTimeProvider : IDateTimeProvider
    {
        public DateTimeOffset Current { get; set; } = new(2027, 1, 6, 9, 0, 0, TimeSpan.FromHours(7));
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
        public Task<string> UploadPublicFileAsync(string bucketName, string fileName, Stream content, string contentType, CancellationToken cancellationToken = default)
            => Task.FromResult(fileName);

        public Task<string> UploadPrivateFileAsync(string bucketName, string fileName, Stream content, string contentType, CancellationToken cancellationToken = default)
            => Task.FromResult(fileName);

        public Task<string> GetSignedUrlAsync(string bucketName, string fileName, int expirySeconds = 900, CancellationToken cancellationToken = default)
            => Task.FromResult($"https://demo.supabase.co/storage/v1/object/sign/{bucketName}/{fileName}?exp={expirySeconds}");

        public Task DeleteFileAsync(string bucketName, string fileName, CancellationToken cancellationToken = default)
            => Task.CompletedTask;
    }

    private sealed class FakeEmailService : IEmailService
    {
        public Task SendEmailAsync(string to, string subject, string body, bool isHtml = true, CancellationToken cancellationToken = default)
            => Task.CompletedTask;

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

    private static NotificationService CreateNotificationService(
        AppDbContext db,
        ICurrentUserService currentUser,
        IDateTimeProvider? clock = null)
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
            clock ?? new FakeDateTimeProvider(),
            new FakeEmailService(),
            config,
            new BroadcastBuildingNotificationRequestValidator());
    }

    private static TicketService CreateTicketService(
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

        return new TicketService(
            db,
            currentUser,
            clock,
            new FakeStorageService(),
            new FakeEmailService(),
            config,
            new CreateTicketRequestValidator(),
            new UpdateTicketStatusRequestValidator(),
            new CreateTicketCommentRequestValidator(),
            new RateTicketRequestValidator());
    }

    private sealed record SeedData(
        Guid OwnerId,
        Guid ManagerAId,
        Guid TenantAUserId,
        Guid TenantBUserId,
        Guid BuildingAId,
        Guid RoomA101Id,
        Guid TenantAId,
        Guid TenantAUnreadInvoiceNotifId,
        Guid TenantAReadContractNotifId,
        Guid TenantAUnreadTicketNotifId,
        Guid TenantBUnreadNotifId);

    private static async Task<SeedData> SeedAsync(AppDbContext db, FakeDateTimeProvider clock)
    {
        var ownerId = Guid.NewGuid();
        var managerAId = Guid.NewGuid();
        var tenantAUserId = Guid.NewGuid();
        var tenantBUserId = Guid.NewGuid();
        var buildingAId = Guid.NewGuid();
        var roomA101Id = Guid.NewGuid();
        var tenantAId = Guid.NewGuid();

        db.Users.AddRange(
            new User { Id = ownerId, Email = "owner@mbhms.vn", PasswordHash = "hash", FullName = "Nguyễn Thị Lan", PhoneNumber = "0909123456", Role = UserRole.Owner, IsActive = true },
            new User { Id = managerAId, Email = "mana@mbhms.vn", PasswordHash = "hash", FullName = "Trần Quốc Bảo", PhoneNumber = "0912345678", Role = UserRole.Manager, IsActive = true },
            new User { Id = tenantAUserId, Email = "tenanta@sv.vn", PasswordHash = "hash", FullName = "Nguyễn Văn Minh", PhoneNumber = "0987654321", Role = UserRole.Tenant, IsActive = true },
            new User { Id = tenantBUserId, Email = "tenantb@sv.vn", PasswordHash = "hash", FullName = "Phạm Thùy Linh", PhoneNumber = "0987654322", Role = UserRole.Tenant, IsActive = true });

        db.Buildings.Add(new Building
        {
            Id = buildingAId,
            Name = "Dãy A - ĐHQG",
            Address = "Thủ Đức",
            TotalRooms = 24,
            ManagerId = managerAId
        });

        db.Rooms.Add(new Room
        {
            Id = roomA101Id,
            BuildingId = buildingAId,
            RoomNumber = "A101",
            RoomType = RoomType.Double,
            AreaSquareMeters = 22,
            BasePrice = 2500000m,
            MaxOccupants = 2,
            Status = RoomStatus.Occupied
        });

        db.Tenants.Add(new Tenant
        {
            Id = tenantAId,
            UserId = tenantAUserId,
            FullName = "Nguyễn Văn Minh",
            IdentityNumber = "079204001111",
            PhoneNumber = "0987654321",
            Email = "tenanta@sv.vn"
        });

        db.Contracts.Add(new Contract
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
        });

        var n1Id = Guid.NewGuid();
        var n2Id = Guid.NewGuid();
        var n3Id = Guid.NewGuid();
        var nOtherId = Guid.NewGuid();

        db.Notifications.AddRange(
            new Notification
            {
                Id = n1Id,
                UserId = tenantAUserId,
                Title = "Hóa đơn tháng 12/2026 phòng A101",
                Content = "Hóa đơn HD202612A101 đã phát hành.",
                Type = NotificationType.Invoice,
                IsRead = false,
                CreatedAt = clock.NowOffset.AddMinutes(-30)
            },
            new Notification
            {
                Id = n2Id,
                UserId = tenantAUserId,
                Title = "Nhắc hợp đồng sắp hết hạn",
                Content = "Hợp đồng HD-A101-202609 còn 30 ngày.",
                Type = NotificationType.Contract,
                IsRead = true,
                CreatedAt = clock.NowOffset.AddMinutes(-20)
            },
            new Notification
            {
                Id = n3Id,
                UserId = tenantAUserId,
                Title = "Cập nhật phiếu sự cố TK-202701-001",
                Content = "Phiếu đã chuyển sang trạng thái Đang xử lý.",
                Type = NotificationType.Ticket,
                IsRead = false,
                CreatedAt = clock.NowOffset.AddMinutes(-10)
            },
            new Notification
            {
                Id = nOtherId,
                UserId = tenantBUserId,
                Title = "Thông báo riêng của Tenant B",
                Content = "Không được lộ sang Tenant A.",
                Type = NotificationType.System,
                IsRead = false,
                CreatedAt = clock.NowOffset
            });

        await db.SaveChangesAsync();

        return new SeedData(
            ownerId,
            managerAId,
            tenantAUserId,
            tenantBUserId,
            buildingAId,
            roomA101Id,
            tenantAId,
            n1Id,
            n2Id,
            n3Id,
            nOtherId);
    }

    [Fact]
    public async Task GetMyNotifications_ReturnsOnlyCurrentUserOrderedNewestFirst_WithAccurateUnreadCount()
    {
        var dbName = Guid.NewGuid().ToString("N");
        var clock = new FakeDateTimeProvider();
        var ownerSeed = new FakeCurrentUserService { UserId = Guid.NewGuid(), Role = UserRole.Owner };
        await using var seedDb = CreateDb(dbName, clock, ownerSeed);
        var seed = await SeedAsync(seedDb, clock);

        var tenantA = new FakeCurrentUserService { UserId = seed.TenantAUserId, Role = UserRole.Tenant };
        await using var db = CreateDb(dbName, clock, tenantA);
        var service = CreateNotificationService(db, tenantA);

        var inbox = await service.GetMyNotificationsAsync(new NotificationListQueryDto());

        Assert.Equal(2, inbox.UnreadCount);
        Assert.Equal(3, inbox.Page.TotalCount);
        Assert.Equal(seed.TenantAUnreadTicketNotifId, inbox.Page.Items.First().Id);
        Assert.DoesNotContain(inbox.Page.Items, n => n.Id == seed.TenantBUnreadNotifId);
    }

    [Fact]
    public async Task GetMyNotifications_UnreadCountRemainsTotal_AcrossPaginationAndTypeFilters()
    {
        var dbName = Guid.NewGuid().ToString("N");
        var clock = new FakeDateTimeProvider();
        var ownerSeed = new FakeCurrentUserService { UserId = Guid.NewGuid(), Role = UserRole.Owner };
        await using var seedDb = CreateDb(dbName, clock, ownerSeed);
        var seed = await SeedAsync(seedDb, clock);

        var tenantA = new FakeCurrentUserService { UserId = seed.TenantAUserId, Role = UserRole.Tenant };
        await using var db = CreateDb(dbName, clock, tenantA);
        var service = CreateNotificationService(db, tenantA);

        var filtered = await service.GetMyNotificationsAsync(new NotificationListQueryDto
        {
            Type = "CONTRACT",
            Page = 1,
            PageSize = 1
        });

        Assert.Equal(2, filtered.UnreadCount);
        Assert.Equal(1, filtered.Page.TotalCount);
        Assert.Single(filtered.Page.Items);
        Assert.Equal("CONTRACT", filtered.Page.Items.First().Type);
    }

    [Fact]
    public async Task GetMyNotifications_SupportsUnreadOnlyAndTypeFilters()
    {
        var dbName = Guid.NewGuid().ToString("N");
        var clock = new FakeDateTimeProvider();
        var ownerSeed = new FakeCurrentUserService { UserId = Guid.NewGuid(), Role = UserRole.Owner };
        await using var seedDb = CreateDb(dbName, clock, ownerSeed);
        var seed = await SeedAsync(seedDb, clock);

        var tenantA = new FakeCurrentUserService { UserId = seed.TenantAUserId, Role = UserRole.Tenant };
        await using var db = CreateDb(dbName, clock, tenantA);
        var service = CreateNotificationService(db, tenantA);

        var unread = await service.GetMyNotificationsAsync(new NotificationListQueryDto { UnreadOnly = true });
        Assert.Equal(2, unread.Page.TotalCount);
        Assert.All(unread.Page.Items, n => Assert.False(n.IsRead));

        var unreadTicket = await service.GetMyNotificationsAsync(new NotificationListQueryDto
        {
            UnreadOnly = true,
            Type = "TICKET"
        });
        Assert.Equal(1, unreadTicket.Page.TotalCount);
        Assert.Equal(seed.TenantAUnreadTicketNotifId, unreadTicket.Page.Items.First().Id);
    }

    [Fact]
    public async Task GetMyNotifications_InvalidType_ThrowsBusinessRuleException_FR36()
    {
        var dbName = Guid.NewGuid().ToString("N");
        var clock = new FakeDateTimeProvider();
        var ownerSeed = new FakeCurrentUserService { UserId = Guid.NewGuid(), Role = UserRole.Owner };
        await using var seedDb = CreateDb(dbName, clock, ownerSeed);
        var seed = await SeedAsync(seedDb, clock);

        var tenantA = new FakeCurrentUserService { UserId = seed.TenantAUserId, Role = UserRole.Tenant };
        await using var db = CreateDb(dbName, clock, tenantA);
        var service = CreateNotificationService(db, tenantA);

        var ex = await Assert.ThrowsAsync<BusinessRuleException>(() =>
            service.GetMyNotificationsAsync(new NotificationListQueryDto { Type = "UNKNOWN" }));

        Assert.Equal("FR-36", ex.RuleCode);
    }

    [Fact]
    public async Task GetMyNotifications_MapsTargetUrlCorrectlyForTenantAndStaffRoles()
    {
        var dbName = Guid.NewGuid().ToString("N");
        var clock = new FakeDateTimeProvider();
        var ownerSeed = new FakeCurrentUserService { UserId = Guid.NewGuid(), Role = UserRole.Owner };
        await using var seedDb = CreateDb(dbName, clock, ownerSeed);
        var seed = await SeedAsync(seedDb, clock);

        seedDb.Notifications.AddRange(
            new Notification { Id = Guid.NewGuid(), UserId = seed.OwnerId, Title = "Hóa đơn", Content = "A", Type = NotificationType.Invoice, CreatedAt = clock.NowOffset },
            new Notification { Id = Guid.NewGuid(), UserId = seed.OwnerId, Title = "Sự cố", Content = "B", Type = NotificationType.Ticket, CreatedAt = clock.NowOffset },
            new Notification { Id = Guid.NewGuid(), UserId = seed.OwnerId, Title = "Hợp đồng", Content = "C", Type = NotificationType.Contract, CreatedAt = clock.NowOffset },
            new Notification { Id = Guid.NewGuid(), UserId = seed.OwnerId, Title = "Hệ thống", Content = "D", Type = NotificationType.System, CreatedAt = clock.NowOffset });
        await seedDb.SaveChangesAsync();

        var tenantA = new FakeCurrentUserService { UserId = seed.TenantAUserId, Role = UserRole.Tenant };
        await using (var dbTenant = CreateDb(dbName, clock, tenantA))
        {
            var tenantSvc = CreateNotificationService(dbTenant, tenantA);
            var tenantInbox = await tenantSvc.GetMyNotificationsAsync(new NotificationListQueryDto());
            Assert.Equal("/my-invoices", tenantInbox.Page.Items.First(i => i.Type == "INVOICE").TargetUrl);
            Assert.Equal("/my-tickets", tenantInbox.Page.Items.First(i => i.Type == "TICKET").TargetUrl);
            Assert.Equal("/my-contracts", tenantInbox.Page.Items.First(i => i.Type == "CONTRACT").TargetUrl);
        }

        var owner = new FakeCurrentUserService { UserId = seed.OwnerId, Role = UserRole.Owner };
        await using var dbOwner = CreateDb(dbName, clock, owner);
        var ownerSvc = CreateNotificationService(dbOwner, owner);
        var ownerInbox = await ownerSvc.GetMyNotificationsAsync(new NotificationListQueryDto());
        Assert.Equal("/invoices", ownerInbox.Page.Items.First(i => i.Type == "INVOICE").TargetUrl);
        Assert.Equal("/tickets", ownerInbox.Page.Items.First(i => i.Type == "TICKET").TargetUrl);
        Assert.Equal("/contracts", ownerInbox.Page.Items.First(i => i.Type == "CONTRACT").TargetUrl);
        Assert.Equal("/dashboard", ownerInbox.Page.Items.First(i => i.Type == "SYSTEM").TargetUrl);
    }

    [Fact]
    public async Task MarkAsRead_MarksSingleNotification_AndDecrementsUnreadCount()
    {
        var dbName = Guid.NewGuid().ToString("N");
        var clock = new FakeDateTimeProvider();
        var ownerSeed = new FakeCurrentUserService { UserId = Guid.NewGuid(), Role = UserRole.Owner };
        await using var seedDb = CreateDb(dbName, clock, ownerSeed);
        var seed = await SeedAsync(seedDb, clock);

        var tenantA = new FakeCurrentUserService { UserId = seed.TenantAUserId, Role = UserRole.Tenant };
        await using var db = CreateDb(dbName, clock, tenantA);
        var service = CreateNotificationService(db, tenantA);

        var result = await service.MarkAsReadAsync(seed.TenantAUnreadInvoiceNotifId);

        Assert.Equal(1, result.MarkedCount);
        Assert.Equal(1, result.UnreadCount);
    }

    [Fact]
    public async Task MarkAsRead_IsIdempotent_WhenAlreadyRead()
    {
        var dbName = Guid.NewGuid().ToString("N");
        var clock = new FakeDateTimeProvider();
        var ownerSeed = new FakeCurrentUserService { UserId = Guid.NewGuid(), Role = UserRole.Owner };
        await using var seedDb = CreateDb(dbName, clock, ownerSeed);
        var seed = await SeedAsync(seedDb, clock);

        var tenantA = new FakeCurrentUserService { UserId = seed.TenantAUserId, Role = UserRole.Tenant };
        await using var db = CreateDb(dbName, clock, tenantA);
        var service = CreateNotificationService(db, tenantA);

        var result = await service.MarkAsReadAsync(seed.TenantAReadContractNotifId);

        Assert.Equal(0, result.MarkedCount);
        Assert.Equal(2, result.UnreadCount);
    }

    [Fact]
    public async Task MarkAsRead_OtherUsersNotificationOrNonExistent_ThrowsForbiddenOrNotFound()
    {
        var dbName = Guid.NewGuid().ToString("N");
        var clock = new FakeDateTimeProvider();
        var ownerSeed = new FakeCurrentUserService { UserId = Guid.NewGuid(), Role = UserRole.Owner };
        await using var seedDb = CreateDb(dbName, clock, ownerSeed);
        var seed = await SeedAsync(seedDb, clock);

        var tenantA = new FakeCurrentUserService { UserId = seed.TenantAUserId, Role = UserRole.Tenant };
        await using var db = CreateDb(dbName, clock, tenantA);
        var service = CreateNotificationService(db, tenantA);

        await Assert.ThrowsAsync<ForbiddenAccessException>(() =>
            service.MarkAsReadAsync(seed.TenantBUnreadNotifId));

        await Assert.ThrowsAsync<NotFoundException>(() =>
            service.MarkAsReadAsync(Guid.NewGuid()));
    }

    [Fact]
    public async Task MarkAllAsRead_MarksOnlyCurrentUsersUnreadNotifications()
    {
        var dbName = Guid.NewGuid().ToString("N");
        var clock = new FakeDateTimeProvider();
        var ownerSeed = new FakeCurrentUserService { UserId = Guid.NewGuid(), Role = UserRole.Owner };
        await using var seedDb = CreateDb(dbName, clock, ownerSeed);
        var seed = await SeedAsync(seedDb, clock);

        var tenantA = new FakeCurrentUserService { UserId = seed.TenantAUserId, Role = UserRole.Tenant };
        await using (var dbA = CreateDb(dbName, clock, tenantA))
        {
            var svcA = CreateNotificationService(dbA, tenantA);
            var res = await svcA.MarkAllAsReadAsync();
            Assert.Equal(2, res.MarkedCount);
            Assert.Equal(0, res.UnreadCount);
        }

        // Tenant B's unread notification remains untouched
        var tenantB = new FakeCurrentUserService { UserId = seed.TenantBUserId, Role = UserRole.Tenant };
        await using var dbB = CreateDb(dbName, clock, tenantB);
        var svcB = CreateNotificationService(dbB, tenantB);
        var inboxB = await svcB.GetMyNotificationsAsync(new NotificationListQueryDto());
        Assert.Equal(1, inboxB.UnreadCount);
    }

    [Fact]
    public async Task MarkAllAsRead_WhenNoneUnread_ReturnsZero()
    {
        var dbName = Guid.NewGuid().ToString("N");
        var clock = new FakeDateTimeProvider();
        var ownerSeed = new FakeCurrentUserService { UserId = Guid.NewGuid(), Role = UserRole.Owner };
        await using var seedDb = CreateDb(dbName, clock, ownerSeed);
        var seed = await SeedAsync(seedDb, clock);

        var owner = new FakeCurrentUserService { UserId = seed.OwnerId, Role = UserRole.Owner };
        await using var dbOwner = CreateDb(dbName, clock, owner);
        var service = CreateNotificationService(dbOwner, owner);

        var res = await service.MarkAllAsReadAsync();
        Assert.Equal(0, res.MarkedCount);
        Assert.Equal(0, res.UnreadCount);
    }

    [Fact]
    public async Task NotificationEndpoints_WhenUnauthenticated_ThrowUnauthorizedAccessException()
    {
        var dbName = Guid.NewGuid().ToString("N");
        var clock = new FakeDateTimeProvider();
        var anonymous = new FakeCurrentUserService();
        await using var db = CreateDb(dbName, clock, anonymous);
        var service = CreateNotificationService(db, anonymous);

        await Assert.ThrowsAsync<UnauthorizedAccessException>(() =>
            service.GetMyNotificationsAsync(new NotificationListQueryDto()));
        await Assert.ThrowsAsync<UnauthorizedAccessException>(() =>
            service.MarkAsReadAsync(Guid.NewGuid()));
        await Assert.ThrowsAsync<UnauthorizedAccessException>(() =>
            service.MarkAllAsReadAsync());
    }

    [Fact]
    public async Task EventDrivenFlow_FR35_FR36_TicketEventsAppearImmediatelyInStaffAndTenantInboxes()
    {
        var dbName = Guid.NewGuid().ToString("N");
        var clock = new FakeDateTimeProvider();
        var ownerSeed = new FakeCurrentUserService { UserId = Guid.NewGuid(), Role = UserRole.Owner };
        await using var seedDb = CreateDb(dbName, clock, ownerSeed);
        var seed = await SeedAsync(seedDb, clock);

        // 1. Tenant creates a new ticket -> Manager A and Owner receive TICKET notification in their inbox
        var tenantA = new FakeCurrentUserService { UserId = seed.TenantAUserId, Role = UserRole.Tenant };
        Guid createdTicketId;
        await using (var dbTenant = CreateDb(dbName, clock, tenantA))
        {
            var ticketSvc = CreateTicketService(dbTenant, tenantA, clock);
            var ticket = await ticketSvc.CreateTicketAsync(new CreateTicketRequestDto
            {
                Title = "Vỡ bóng đèn phòng tắm",
                Description = "Cần thay bóng mới sớm giúp em.",
                Severity = "URGENT"
            });
            createdTicketId = ticket.Id;
        }

        var managerA = new FakeCurrentUserService
        {
            UserId = seed.ManagerAId,
            Role = UserRole.Manager,
            AssignedBuildingIds = new[] { seed.BuildingAId }
        };
        await using (var dbMgr = CreateDb(dbName, clock, managerA))
        {
            var notifSvc = CreateNotificationService(dbMgr, managerA);
            var mgrInbox = await notifSvc.GetMyNotificationsAsync(new NotificationListQueryDto
            {
                UnreadOnly = true,
                Type = "TICKET"
            });
            Assert.Equal(1, mgrInbox.UnreadCount);
            Assert.Equal("/tickets", mgrInbox.Page.Items.First().TargetUrl);

            // 2. Manager updates status & adds comment -> Tenant gets 2 new TICKET notifications
            var ticketSvc = CreateTicketService(dbMgr, managerA, clock);
            await ticketSvc.UpdateTicketStatusAsync(createdTicketId, new UpdateTicketStatusRequestDto { Status = "IN_PROGRESS" });
            await ticketSvc.AddCommentAsync(createdTicketId, new CreateTicketCommentRequestDto { Content = "Anh đã cử thợ lên phòng lúc 15h00." });
        }

        // 3. Tenant checks inbox, sees new TICKET notifications pointing to /my-tickets, then marks all read
        await using var dbTenantCheck = CreateDb(dbName, clock, tenantA);
        var tenantNotifSvc = CreateNotificationService(dbTenantCheck, tenantA);
        var tenantInbox = await tenantNotifSvc.GetMyNotificationsAsync(new NotificationListQueryDto
        {
            UnreadOnly = true,
            Type = "TICKET"
        });
        // 1 seeded unread ticket notif + 2 newly generated (status + comment) = 3
        Assert.Equal(3, tenantInbox.Page.TotalCount);
        Assert.All(tenantInbox.Page.Items, item => Assert.Equal("/my-tickets", item.TargetUrl));

        var cleared = await tenantNotifSvc.MarkAllAsReadAsync();
        Assert.Equal(0, cleared.UnreadCount);
    }
}
