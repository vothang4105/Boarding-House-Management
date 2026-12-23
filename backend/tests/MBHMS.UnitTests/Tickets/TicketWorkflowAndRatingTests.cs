using MBHMS.Application.Common.Interfaces;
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
using ValidationException = MBHMS.Domain.Exceptions.ValidationException;

namespace MBHMS.UnitTests.Tickets;

public class TicketWorkflowAndRatingTests
{
    private sealed class FakeDateTimeProvider : IDateTimeProvider
    {
        public DateTimeOffset Current { get; set; } = new(2027, 1, 5, 10, 0, 0, TimeSpan.FromHours(7));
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
        public List<(string To, string Subject, string Body)> SentEmails { get; } = new();
        public bool ShouldThrow { get; set; }

        public Task SendEmailAsync(string to, string subject, string body, bool isHtml = true, CancellationToken cancellationToken = default)
        {
            if (ShouldThrow)
            {
                throw new InvalidOperationException("Simulated Resend outage");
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

    private static TicketService CreateService(
        AppDbContext db,
        ICurrentUserService currentUser,
        IDateTimeProvider clock,
        FakeEmailService? emailService = null)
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
            emailService ?? new FakeEmailService(),
            config,
            new CreateTicketRequestValidator(),
            new UpdateTicketStatusRequestValidator(),
            new CreateTicketCommentRequestValidator(),
            new RateTicketRequestValidator());
    }

    private sealed record SeedData(
        Guid OwnerId,
        Guid ManagerAId,
        Guid ManagerBId,
        Guid TenantAUserId,
        Guid TenantBUserId,
        Guid BuildingAId,
        Guid BuildingBId,
        Guid TicketAId,
        Guid TicketBId);

    private static async Task<SeedData> SeedAsync(AppDbContext db, FakeDateTimeProvider clock)
    {
        var ownerId = Guid.NewGuid();
        var managerAId = Guid.NewGuid();
        var managerBId = Guid.NewGuid();
        var tenantAUserId = Guid.NewGuid();
        var tenantBUserId = Guid.NewGuid();

        var buildingAId = Guid.NewGuid();
        var buildingBId = Guid.NewGuid();
        var roomA101Id = Guid.NewGuid();
        var roomB201Id = Guid.NewGuid();
        var tenantAId = Guid.NewGuid();
        var tenantBId = Guid.NewGuid();
        var ticketAId = Guid.NewGuid();
        var ticketBId = Guid.NewGuid();

        db.Users.AddRange(
            new User { Id = ownerId, Email = "owner@mbhms.vn", PasswordHash = "hash", FullName = "Nguyễn Thị Lan", PhoneNumber = "0909123456", Role = UserRole.Owner, IsActive = true },
            new User { Id = managerAId, Email = "mana@mbhms.vn", PasswordHash = "hash", FullName = "Trần Quốc Bảo", PhoneNumber = "0912345678", Role = UserRole.Manager, IsActive = true },
            new User { Id = managerBId, Email = "manb@mbhms.vn", PasswordHash = "hash", FullName = "Lê Hoàng Dũng", PhoneNumber = "0912345679", Role = UserRole.Manager, IsActive = true },
            new User { Id = tenantAUserId, Email = "tenanta@sv.vn", PasswordHash = "hash", FullName = "Nguyễn Văn Minh", PhoneNumber = "0987654321", Role = UserRole.Tenant, IsActive = true },
            new User { Id = tenantBUserId, Email = "tenantb@sv.vn", PasswordHash = "hash", FullName = "Phạm Thùy Linh", PhoneNumber = "0987654322", Role = UserRole.Tenant, IsActive = true });

        db.Buildings.AddRange(
            new Building { Id = buildingAId, Name = "Dãy A - ĐHQG", Address = "Thủ Đức", TotalRooms = 24, ManagerId = managerAId },
            new Building { Id = buildingBId, Name = "Dãy B - ĐHQG", Address = "Thủ Đức", TotalRooms = 20, ManagerId = managerBId });

        db.Rooms.AddRange(
            new Room { Id = roomA101Id, BuildingId = buildingAId, RoomNumber = "A101", RoomType = RoomType.Double, AreaSquareMeters = 22, BasePrice = 2500000m, MaxOccupants = 2, Status = RoomStatus.Occupied },
            new Room { Id = roomB201Id, BuildingId = buildingBId, RoomNumber = "B201", RoomType = RoomType.Single, AreaSquareMeters = 18, BasePrice = 2000000m, MaxOccupants = 1, Status = RoomStatus.Occupied });

        db.Tenants.AddRange(
            new Tenant { Id = tenantAId, UserId = tenantAUserId, FullName = "Nguyễn Văn Minh", IdentityNumber = "079204001111", PhoneNumber = "0987654321", Email = "tenanta@sv.vn" },
            new Tenant { Id = tenantBId, UserId = tenantBUserId, FullName = "Phạm Thùy Linh", IdentityNumber = "079204002222", PhoneNumber = "0987654322", Email = "tenantb@sv.vn" });

        db.Tickets.AddRange(
            new Ticket
            {
                Id = ticketAId,
                TicketCode = "TK-202701-001",
                RoomId = roomA101Id,
                TenantId = tenantAId,
                Title = "Rò rỉ ống xả bồn rửa mặt",
                Description = "Nước nhỏ giọt liên tục.",
                Severity = TicketSeverity.High,
                Status = TicketStatus.New,
                CreatedAt = clock.NowOffset,
                UpdatedAt = clock.NowOffset
            },
            new Ticket
            {
                Id = ticketBId,
                TicketCode = "TK-202701-002",
                RoomId = roomB201Id,
                TenantId = tenantBId,
                Title = "Hỏng điều hòa phòng B201",
                Description = "Máy chạy nhưng không mát.",
                Severity = TicketSeverity.Urgent,
                Status = TicketStatus.New,
                CreatedAt = clock.NowOffset,
                UpdatedAt = clock.NowOffset
            });

        await db.SaveChangesAsync();

        return new SeedData(
            ownerId,
            managerAId,
            managerBId,
            tenantAUserId,
            tenantBUserId,
            buildingAId,
            buildingBId,
            ticketAId,
            ticketBId);
    }

    [Fact]
    public async Task UpdateTicketStatus_FullLifecycle_NewToInProgressToResolvedToClosed_NotifiesAndEmailsTenant()
    {
        var dbName = Guid.NewGuid().ToString("N");
        var clock = new FakeDateTimeProvider();
        var email = new FakeEmailService();

        var ownerSeed = new FakeCurrentUserService { UserId = Guid.NewGuid(), Role = UserRole.Owner };
        await using var seedDb = CreateDb(dbName, clock, ownerSeed);
        var seed = await SeedAsync(seedDb, clock);

        var managerA = new FakeCurrentUserService
        {
            UserId = seed.ManagerAId,
            Role = UserRole.Manager,
            AssignedBuildingIds = new[] { seed.BuildingAId }
        };

        await using var db = CreateDb(dbName, clock, managerA);
        var service = CreateService(db, managerA, clock, email);

        // NEW -> IN_PROGRESS
        var inProgress = await service.UpdateTicketStatusAsync(
            seed.TicketAId,
            new UpdateTicketStatusRequestDto { Status = "IN_PROGRESS" });
        Assert.Equal("IN_PROGRESS", inProgress.Status);
        Assert.Null(inProgress.ResolvedAt);

        // IN_PROGRESS -> RESOLVED
        clock.Current = clock.Current.AddHours(3);
        var resolved = await service.UpdateTicketStatusAsync(
            seed.TicketAId,
            new UpdateTicketStatusRequestDto { Status = "RESOLVED" });
        Assert.Equal("RESOLVED", resolved.Status);
        Assert.Equal(clock.NowOffset, resolved.ResolvedAt);

        // RESOLVED -> CLOSED (chờ đủ 3 ngày khi khách chưa xác nhận)
        clock.Current = clock.Current.AddDays(3);
        var closed = await service.UpdateTicketStatusAsync(
            seed.TicketAId,
            new UpdateTicketStatusRequestDto { Status = "CLOSED" });
        Assert.Equal("CLOSED", closed.Status);
        Assert.NotNull(closed.ResolvedAt);

        var tenantNotifications = await db.Notifications
            .IgnoreQueryFilters()
            .Where(n => n.UserId == seed.TenantAUserId && n.Type == NotificationType.Ticket)
            .ToListAsync();
        Assert.Equal(3, tenantNotifications.Count);
        Assert.Equal(3, email.SentEmails.Count);
        Assert.All(email.SentEmails, item => Assert.Equal("tenanta@sv.vn", item.To));
    }

    [Fact]
    public async Task UpdateTicketStatus_OwnerReopensResolvedToInProgress_ALT091_ClearsResolvedAt()
    {
        var dbName = Guid.NewGuid().ToString("N");
        var clock = new FakeDateTimeProvider();

        var ownerSeed = new FakeCurrentUserService { UserId = Guid.NewGuid(), Role = UserRole.Owner };
        await using var seedDb = CreateDb(dbName, clock, ownerSeed);
        var seed = await SeedAsync(seedDb, clock);

        var owner = new FakeCurrentUserService { UserId = seed.OwnerId, Role = UserRole.Owner };
        await using var db = CreateDb(dbName, clock, owner);
        var service = CreateService(db, owner, clock);

        await service.UpdateTicketStatusAsync(seed.TicketAId, new UpdateTicketStatusRequestDto { Status = "IN_PROGRESS" });
        var resolved = await service.UpdateTicketStatusAsync(seed.TicketAId, new UpdateTicketStatusRequestDto { Status = "RESOLVED" });
        Assert.NotNull(resolved.ResolvedAt);

        var reopened = await service.UpdateTicketStatusAsync(seed.TicketAId, new UpdateTicketStatusRequestDto { Status = "IN_PROGRESS" });
        Assert.Equal("IN_PROGRESS", reopened.Status);
        Assert.Null(reopened.ResolvedAt);
    }

    [Fact]
    public async Task UpdateTicketStatus_TenantConfirmsCloseOnResolvedTicket_NotifiesManagerAndOwner()
    {
        var dbName = Guid.NewGuid().ToString("N");
        var clock = new FakeDateTimeProvider();

        var ownerSeed = new FakeCurrentUserService { UserId = Guid.NewGuid(), Role = UserRole.Owner };
        await using var seedDb = CreateDb(dbName, clock, ownerSeed);
        var seed = await SeedAsync(seedDb, clock);

        var managerA = new FakeCurrentUserService
        {
            UserId = seed.ManagerAId,
            Role = UserRole.Manager,
            AssignedBuildingIds = new[] { seed.BuildingAId }
        };
        await using (var dbMgr = CreateDb(dbName, clock, managerA))
        {
            var mgrSvc = CreateService(dbMgr, managerA, clock);
            await mgrSvc.UpdateTicketStatusAsync(seed.TicketAId, new UpdateTicketStatusRequestDto { Status = "IN_PROGRESS" });
            await mgrSvc.UpdateTicketStatusAsync(seed.TicketAId, new UpdateTicketStatusRequestDto { Status = "RESOLVED" });
        }

        var tenantA = new FakeCurrentUserService { UserId = seed.TenantAUserId, Role = UserRole.Tenant };
        await using var dbTenant = CreateDb(dbName, clock, tenantA);
        var tenantSvc = CreateService(dbTenant, tenantA, clock);

        var closed = await tenantSvc.UpdateTicketStatusAsync(
            seed.TicketAId,
            new UpdateTicketStatusRequestDto { Status = "CLOSED" });

        Assert.Equal("CLOSED", closed.Status);

        var staffNotifications = await dbTenant.Notifications
            .IgnoreQueryFilters()
            .Where(n => (n.UserId == seed.ManagerAId || n.UserId == seed.OwnerId) && n.Type == NotificationType.Ticket)
            .ToListAsync();
        Assert.Equal(2, staffNotifications.Count);
    }

    [Fact]
    public async Task UpdateTicketStatus_InvalidTransitionsOrClosedTicket_ThrowsBusinessRuleException_FR31()
    {
        var dbName = Guid.NewGuid().ToString("N");
        var clock = new FakeDateTimeProvider();

        var ownerSeed = new FakeCurrentUserService { UserId = Guid.NewGuid(), Role = UserRole.Owner };
        await using var seedDb = CreateDb(dbName, clock, ownerSeed);
        var seed = await SeedAsync(seedDb, clock);

        var owner = new FakeCurrentUserService { UserId = seed.OwnerId, Role = UserRole.Owner };
        await using var db = CreateDb(dbName, clock, owner);
        var service = CreateService(db, owner, clock);

        // NEW -> RESOLVED (skip IN_PROGRESS)
        var ex1 = await Assert.ThrowsAsync<BusinessRuleException>(() =>
            service.UpdateTicketStatusAsync(seed.TicketAId, new UpdateTicketStatusRequestDto { Status = "RESOLVED" }));
        Assert.Equal("FR-31", ex1.RuleCode);

        // NEW -> CLOSED (skip steps)
        var ex2 = await Assert.ThrowsAsync<BusinessRuleException>(() =>
            service.UpdateTicketStatusAsync(seed.TicketAId, new UpdateTicketStatusRequestDto { Status = "CLOSED" }));
        Assert.Equal("FR-31", ex2.RuleCode);

        // Advance to CLOSED (sau 3 ngày) then try to transition again
        await service.UpdateTicketStatusAsync(seed.TicketAId, new UpdateTicketStatusRequestDto { Status = "IN_PROGRESS" });
        await service.UpdateTicketStatusAsync(seed.TicketAId, new UpdateTicketStatusRequestDto { Status = "RESOLVED" });
        clock.Current = clock.Current.AddDays(3);
        await service.UpdateTicketStatusAsync(seed.TicketAId, new UpdateTicketStatusRequestDto { Status = "CLOSED" });

        var ex3 = await Assert.ThrowsAsync<BusinessRuleException>(() =>
            service.UpdateTicketStatusAsync(seed.TicketAId, new UpdateTicketStatusRequestDto { Status = "IN_PROGRESS" }));
        Assert.Equal("FR-31", ex3.RuleCode);
    }

    [Fact]
    public async Task UpdateTicketStatus_StaffCloseBeforeThreeDays_ThrowsBusinessRuleException_FR31_AndSucceedsAfterThreeDays()
    {
        var dbName = Guid.NewGuid().ToString("N");
        var clock = new FakeDateTimeProvider();

        var ownerSeed = new FakeCurrentUserService { UserId = Guid.NewGuid(), Role = UserRole.Owner };
        await using var seedDb = CreateDb(dbName, clock, ownerSeed);
        var seed = await SeedAsync(seedDb, clock);

        var managerA = new FakeCurrentUserService
        {
            UserId = seed.ManagerAId,
            Role = UserRole.Manager,
            AssignedBuildingIds = new[] { seed.BuildingAId }
        };

        await using var dbMgr = CreateDb(dbName, clock, managerA);
        var mgrSvc = CreateService(dbMgr, managerA, clock);

        await mgrSvc.UpdateTicketStatusAsync(seed.TicketAId, new UpdateTicketStatusRequestDto { Status = "IN_PROGRESS" });
        await mgrSvc.UpdateTicketStatusAsync(seed.TicketAId, new UpdateTicketStatusRequestDto { Status = "RESOLVED" });

        // Sau 2 ngày 23 giờ: Quản lý vẫn bị chặn đóng phiếu
        clock.Current = clock.Current.AddDays(2).AddHours(23);
        var exManager = await Assert.ThrowsAsync<BusinessRuleException>(() =>
            mgrSvc.UpdateTicketStatusAsync(seed.TicketAId, new UpdateTicketStatusRequestDto { Status = "CLOSED" }));
        Assert.Equal("FR-31", exManager.RuleCode);

        // Chủ trọ cũng bị chặn khi chưa đủ 3 ngày
        var owner = new FakeCurrentUserService { UserId = seed.OwnerId, Role = UserRole.Owner };
        await using (var dbOwner = CreateDb(dbName, clock, owner))
        {
            var ownerSvc = CreateService(dbOwner, owner, clock);
            var exOwner = await Assert.ThrowsAsync<BusinessRuleException>(() =>
                ownerSvc.UpdateTicketStatusAsync(seed.TicketAId, new UpdateTicketStatusRequestDto { Status = "CLOSED" }));
            Assert.Equal("FR-31", exOwner.RuleCode);
        }

        // Sau đúng 3 ngày kể từ lúc RESOLVED: Quản lý được phép tự đóng phiếu
        clock.Current = clock.Current.AddHours(1);
        var closed = await mgrSvc.UpdateTicketStatusAsync(
            seed.TicketAId,
            new UpdateTicketStatusRequestDto { Status = "CLOSED" });
        Assert.Equal("CLOSED", closed.Status);
    }

    [Fact]
    public async Task UpdateTicketStatus_EnforcesBR14ForManager_AndRestrictsTenantToResolvedClose()
    {
        var dbName = Guid.NewGuid().ToString("N");
        var clock = new FakeDateTimeProvider();

        var ownerSeed = new FakeCurrentUserService { UserId = Guid.NewGuid(), Role = UserRole.Owner };
        await using var seedDb = CreateDb(dbName, clock, ownerSeed);
        var seed = await SeedAsync(seedDb, clock);

        // Manager A blocked on Building B ticket
        var managerA = new FakeCurrentUserService
        {
            UserId = seed.ManagerAId,
            Role = UserRole.Manager,
            AssignedBuildingIds = new[] { seed.BuildingAId }
        };
        await using (var dbMgr = CreateDb(dbName, clock, managerA))
        {
            var mgrSvc = CreateService(dbMgr, managerA, clock);
            await Assert.ThrowsAsync<ForbiddenAccessException>(() =>
                mgrSvc.UpdateTicketStatusAsync(seed.TicketBId, new UpdateTicketStatusRequestDto { Status = "IN_PROGRESS" }));
        }

        // Tenant A cannot move NEW -> IN_PROGRESS or touch Tenant B ticket
        var tenantA = new FakeCurrentUserService { UserId = seed.TenantAUserId, Role = UserRole.Tenant };
        await using var dbTenant = CreateDb(dbName, clock, tenantA);
        var tenantSvc = CreateService(dbTenant, tenantA, clock);

        await Assert.ThrowsAsync<ForbiddenAccessException>(() =>
            tenantSvc.UpdateTicketStatusAsync(seed.TicketAId, new UpdateTicketStatusRequestDto { Status = "IN_PROGRESS" }));

        await Assert.ThrowsAsync<ForbiddenAccessException>(() =>
            tenantSvc.UpdateTicketStatusAsync(seed.TicketBId, new UpdateTicketStatusRequestDto { Status = "CLOSED" }));
    }

    [Fact]
    public async Task UpdateTicketStatus_WhenEmailServiceFails_StillCommitsStatusChange()
    {
        var dbName = Guid.NewGuid().ToString("N");
        var clock = new FakeDateTimeProvider();
        var failingEmail = new FakeEmailService { ShouldThrow = true };

        var ownerSeed = new FakeCurrentUserService { UserId = Guid.NewGuid(), Role = UserRole.Owner };
        await using var seedDb = CreateDb(dbName, clock, ownerSeed);
        var seed = await SeedAsync(seedDb, clock);

        var owner = new FakeCurrentUserService { UserId = seed.OwnerId, Role = UserRole.Owner };
        await using var db = CreateDb(dbName, clock, owner);
        var service = CreateService(db, owner, clock, failingEmail);

        var updated = await service.UpdateTicketStatusAsync(
            seed.TicketAId,
            new UpdateTicketStatusRequestDto { Status = "IN_PROGRESS" });

        Assert.Equal("IN_PROGRESS", updated.Status);
    }

    [Fact]
    public async Task AddComment_ByManager_SavesComment_UpdatesTicket_AndNotifiesTenant()
    {
        var dbName = Guid.NewGuid().ToString("N");
        var clock = new FakeDateTimeProvider();

        var ownerSeed = new FakeCurrentUserService { UserId = Guid.NewGuid(), Role = UserRole.Owner };
        await using var seedDb = CreateDb(dbName, clock, ownerSeed);
        var seed = await SeedAsync(seedDb, clock);

        var managerA = new FakeCurrentUserService
        {
            UserId = seed.ManagerAId,
            Role = UserRole.Manager,
            AssignedBuildingIds = new[] { seed.BuildingAId }
        };
        await using var db = CreateDb(dbName, clock, managerA);
        var service = CreateService(db, managerA, clock);

        var comment = await service.AddCommentAsync(
            seed.TicketAId,
            new CreateTicketCommentRequestDto { Content = "Anh đã hẹn thợ điện nước 18h00 ghé kiểm tra." });

        Assert.Equal(seed.ManagerAId, comment.UserId);
        Assert.Equal("Trần Quốc Bảo", comment.AuthorName);
        Assert.Equal("MANAGER", comment.AuthorRole);

        var notif = await db.Notifications
            .IgnoreQueryFilters()
            .FirstOrDefaultAsync(n => n.UserId == seed.TenantAUserId && n.Type == NotificationType.Ticket);
        Assert.NotNull(notif);
        Assert.Contains("TK-202701-001", notif!.Title);
    }

    [Fact]
    public async Task AddComment_ByTenant_SavesComment_AndNotifiesManagerAndOwner()
    {
        var dbName = Guid.NewGuid().ToString("N");
        var clock = new FakeDateTimeProvider();

        var ownerSeed = new FakeCurrentUserService { UserId = Guid.NewGuid(), Role = UserRole.Owner };
        await using var seedDb = CreateDb(dbName, clock, ownerSeed);
        var seed = await SeedAsync(seedDb, clock);

        var tenantA = new FakeCurrentUserService { UserId = seed.TenantAUserId, Role = UserRole.Tenant };
        await using var db = CreateDb(dbName, clock, tenantA);
        var service = CreateService(db, tenantA, clock);

        var comment = await service.AddCommentAsync(
            seed.TicketAId,
            new CreateTicketCommentRequestDto { Content = "Dạ em có ở phòng từ 17h30 ạ." });

        Assert.Equal("TENANT", comment.AuthorRole);

        var staffNotifs = await db.Notifications
            .IgnoreQueryFilters()
            .Where(n => (n.UserId == seed.ManagerAId || n.UserId == seed.OwnerId) && n.Type == NotificationType.Ticket)
            .ToListAsync();
        Assert.Equal(2, staffNotifs.Count);
        Assert.DoesNotContain(staffNotifs, n => n.UserId == seed.ManagerBId);
    }

    [Fact]
    public async Task AddComment_EmptyOrOnClosedTicket_ThrowsExpectedValidationOrBusinessRuleException()
    {
        var dbName = Guid.NewGuid().ToString("N");
        var clock = new FakeDateTimeProvider();

        var ownerSeed = new FakeCurrentUserService { UserId = Guid.NewGuid(), Role = UserRole.Owner };
        await using var seedDb = CreateDb(dbName, clock, ownerSeed);
        var seed = await SeedAsync(seedDb, clock);

        var owner = new FakeCurrentUserService { UserId = seed.OwnerId, Role = UserRole.Owner };
        await using var db = CreateDb(dbName, clock, owner);
        var service = CreateService(db, owner, clock);

        await Assert.ThrowsAsync<ValidationException>(() =>
            service.AddCommentAsync(seed.TicketAId, new CreateTicketCommentRequestDto { Content = "   " }));

        await service.UpdateTicketStatusAsync(seed.TicketAId, new UpdateTicketStatusRequestDto { Status = "IN_PROGRESS" });
        await service.UpdateTicketStatusAsync(seed.TicketAId, new UpdateTicketStatusRequestDto { Status = "RESOLVED" });
        clock.Current = clock.Current.AddDays(3);
        await service.UpdateTicketStatusAsync(seed.TicketAId, new UpdateTicketStatusRequestDto { Status = "CLOSED" });

        var ex = await Assert.ThrowsAsync<BusinessRuleException>(() =>
            service.AddCommentAsync(seed.TicketAId, new CreateTicketCommentRequestDto { Content = "Bình luận sau khi đóng" }));
        Assert.Equal("FR-33", ex.RuleCode);
    }

    [Fact]
    public async Task AddComment_CrossBuildingManagerOrOtherTenant_ThrowsForbidden()
    {
        var dbName = Guid.NewGuid().ToString("N");
        var clock = new FakeDateTimeProvider();

        var ownerSeed = new FakeCurrentUserService { UserId = Guid.NewGuid(), Role = UserRole.Owner };
        await using var seedDb = CreateDb(dbName, clock, ownerSeed);
        var seed = await SeedAsync(seedDb, clock);

        var managerA = new FakeCurrentUserService
        {
            UserId = seed.ManagerAId,
            Role = UserRole.Manager,
            AssignedBuildingIds = new[] { seed.BuildingAId }
        };
        await using (var dbMgr = CreateDb(dbName, clock, managerA))
        {
            var mgrSvc = CreateService(dbMgr, managerA, clock);
            await Assert.ThrowsAsync<ForbiddenAccessException>(() =>
                mgrSvc.AddCommentAsync(seed.TicketBId, new CreateTicketCommentRequestDto { Content = "Test chéo dãy" }));
        }

        var tenantB = new FakeCurrentUserService { UserId = seed.TenantBUserId, Role = UserRole.Tenant };
        await using var dbTenant = CreateDb(dbName, clock, tenantB);
        var tenantSvc = CreateService(dbTenant, tenantB, clock);

        await Assert.ThrowsAsync<ForbiddenAccessException>(() =>
            tenantSvc.AddCommentAsync(seed.TicketAId, new CreateTicketCommentRequestDto { Content = "Test khác chủ" }));
    }

    [Fact]
    public async Task RateTicket_ByTicketOwnerOnClosedTicket_Succeeds_AndNotifiesStaff()
    {
        var dbName = Guid.NewGuid().ToString("N");
        var clock = new FakeDateTimeProvider();

        var ownerSeed = new FakeCurrentUserService { UserId = Guid.NewGuid(), Role = UserRole.Owner };
        await using var seedDb = CreateDb(dbName, clock, ownerSeed);
        var seed = await SeedAsync(seedDb, clock);

        var owner = new FakeCurrentUserService { UserId = seed.OwnerId, Role = UserRole.Owner };
        await using (var dbOwner = CreateDb(dbName, clock, owner))
        {
            var ownerSvc = CreateService(dbOwner, owner, clock);
            await ownerSvc.UpdateTicketStatusAsync(seed.TicketAId, new UpdateTicketStatusRequestDto { Status = "IN_PROGRESS" });
            await ownerSvc.UpdateTicketStatusAsync(seed.TicketAId, new UpdateTicketStatusRequestDto { Status = "RESOLVED" });
            clock.Current = clock.Current.AddDays(3);
            await ownerSvc.UpdateTicketStatusAsync(seed.TicketAId, new UpdateTicketStatusRequestDto { Status = "CLOSED" });
        }

        var tenantA = new FakeCurrentUserService { UserId = seed.TenantAUserId, Role = UserRole.Tenant };
        await using var dbTenant = CreateDb(dbName, clock, tenantA);
        var tenantSvc = CreateService(dbTenant, tenantA, clock);

        var rated = await tenantSvc.RateTicketAsync(
            seed.TicketAId,
            new RateTicketRequestDto
            {
                Rating = 5,
                RatingComment = "Anh quản lý hỗ trợ sửa rất nhanh và sạch sẽ!"
            });

        Assert.Equal((short)5, rated.Rating);
        Assert.Equal("Anh quản lý hỗ trợ sửa rất nhanh và sạch sẽ!", rated.RatingComment);

        var ratingNotifs = await dbTenant.Notifications
            .IgnoreQueryFilters()
            .Where(n => (n.UserId == seed.ManagerAId || n.UserId == seed.OwnerId) && n.Title.Contains("5/5 sao"))
            .ToListAsync();
        Assert.Equal(2, ratingNotifs.Count);
    }

    [Fact]
    public async Task RateTicket_BeforeTicketIsClosed_ThrowsBusinessRuleException_FR34()
    {
        var dbName = Guid.NewGuid().ToString("N");
        var clock = new FakeDateTimeProvider();

        var ownerSeed = new FakeCurrentUserService { UserId = Guid.NewGuid(), Role = UserRole.Owner };
        await using var seedDb = CreateDb(dbName, clock, ownerSeed);
        var seed = await SeedAsync(seedDb, clock);

        var tenantA = new FakeCurrentUserService { UserId = seed.TenantAUserId, Role = UserRole.Tenant };
        await using var dbTenant = CreateDb(dbName, clock, tenantA);
        var tenantSvc = CreateService(dbTenant, tenantA, clock);

        var ex = await Assert.ThrowsAsync<BusinessRuleException>(() =>
            tenantSvc.RateTicketAsync(seed.TicketAId, new RateTicketRequestDto { Rating = 5 }));

        Assert.Equal("FR-34", ex.RuleCode);
    }

    [Fact]
    public async Task RateTicket_DuplicateRating_ThrowsBusinessRuleException_FR34()
    {
        var dbName = Guid.NewGuid().ToString("N");
        var clock = new FakeDateTimeProvider();

        var ownerSeed = new FakeCurrentUserService { UserId = Guid.NewGuid(), Role = UserRole.Owner };
        await using var seedDb = CreateDb(dbName, clock, ownerSeed);
        var seed = await SeedAsync(seedDb, clock);

        var owner = new FakeCurrentUserService { UserId = seed.OwnerId, Role = UserRole.Owner };
        await using (var dbOwner = CreateDb(dbName, clock, owner))
        {
            var ownerSvc = CreateService(dbOwner, owner, clock);
            await ownerSvc.UpdateTicketStatusAsync(seed.TicketAId, new UpdateTicketStatusRequestDto { Status = "IN_PROGRESS" });
            await ownerSvc.UpdateTicketStatusAsync(seed.TicketAId, new UpdateTicketStatusRequestDto { Status = "RESOLVED" });
            clock.Current = clock.Current.AddDays(3);
            await ownerSvc.UpdateTicketStatusAsync(seed.TicketAId, new UpdateTicketStatusRequestDto { Status = "CLOSED" });
        }

        var tenantA = new FakeCurrentUserService { UserId = seed.TenantAUserId, Role = UserRole.Tenant };
        await using var dbTenant = CreateDb(dbName, clock, tenantA);
        var tenantSvc = CreateService(dbTenant, tenantA, clock);

        await tenantSvc.RateTicketAsync(seed.TicketAId, new RateTicketRequestDto { Rating = 4 });

        var ex = await Assert.ThrowsAsync<BusinessRuleException>(() =>
            tenantSvc.RateTicketAsync(seed.TicketAId, new RateTicketRequestDto { Rating = 5 }));
        Assert.Equal("FR-34", ex.RuleCode);
    }

    [Fact]
    public async Task RateTicket_InvalidRatingRangeOrUnauthorizedActor_ThrowsExpectedExceptions()
    {
        var dbName = Guid.NewGuid().ToString("N");
        var clock = new FakeDateTimeProvider();

        var ownerSeed = new FakeCurrentUserService { UserId = Guid.NewGuid(), Role = UserRole.Owner };
        await using var seedDb = CreateDb(dbName, clock, ownerSeed);
        var seed = await SeedAsync(seedDb, clock);

        var owner = new FakeCurrentUserService { UserId = seed.OwnerId, Role = UserRole.Owner };
        await using (var dbOwner = CreateDb(dbName, clock, owner))
        {
            var ownerSvc = CreateService(dbOwner, owner, clock);
            await ownerSvc.UpdateTicketStatusAsync(seed.TicketAId, new UpdateTicketStatusRequestDto { Status = "IN_PROGRESS" });
            await ownerSvc.UpdateTicketStatusAsync(seed.TicketAId, new UpdateTicketStatusRequestDto { Status = "RESOLVED" });
            clock.Current = clock.Current.AddDays(3);
            await ownerSvc.UpdateTicketStatusAsync(seed.TicketAId, new UpdateTicketStatusRequestDto { Status = "CLOSED" });

            // Owner cannot rate
            await Assert.ThrowsAsync<ForbiddenAccessException>(() =>
                ownerSvc.RateTicketAsync(seed.TicketAId, new RateTicketRequestDto { Rating = 5 }));
        }

        // Other tenant cannot rate
        var tenantB = new FakeCurrentUserService { UserId = seed.TenantBUserId, Role = UserRole.Tenant };
        await using (var dbB = CreateDb(dbName, clock, tenantB))
        {
            var svcB = CreateService(dbB, tenantB, clock);
            await Assert.ThrowsAsync<ForbiddenAccessException>(() =>
                svcB.RateTicketAsync(seed.TicketAId, new RateTicketRequestDto { Rating = 5 }));
        }

        // Invalid range (0 and 6)
        var tenantA = new FakeCurrentUserService { UserId = seed.TenantAUserId, Role = UserRole.Tenant };
        await using var dbA = CreateDb(dbName, clock, tenantA);
        var svcA = CreateService(dbA, tenantA, clock);

        await Assert.ThrowsAsync<ValidationException>(() =>
            svcA.RateTicketAsync(seed.TicketAId, new RateTicketRequestDto { Rating = 0 }));

        await Assert.ThrowsAsync<ValidationException>(() =>
            svcA.RateTicketAsync(seed.TicketAId, new RateTicketRequestDto { Rating = 6 }));
    }
}
