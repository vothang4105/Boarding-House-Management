using System.Diagnostics;
using System.IO.Compression;
using System.Xml.Linq;
using MBHMS.Application.Common.Interfaces;
using MBHMS.Application.Features.Dashboard.DTOs;
using MBHMS.Application.Features.Notifications.DTOs;
using MBHMS.Application.Features.Notifications.Validators;
using MBHMS.Application.Features.Reports.DTOs;
using MBHMS.Application.Features.Rooms.DTOs;
using MBHMS.Application.Features.Rooms.Validators;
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

namespace MBHMS.UnitTests.Integration;

/// <summary>
/// Bộ kiểm thử tích hợp xuyên luồng toàn Giai đoạn 5 — Sprint 3 (Ngày 46 – Ngày 55):
/// Tickets 3 ảnh & 4 trạng thái (FR-30..FR-35), Hộp thông báo & Broadcast (FR-36..FR-38),
/// Dashboard < 3s & 3 Báo cáo + Xuất Excel .xlsx (FR-39..FR-43, NFR-01),
/// Ma trận bảo mật BR-14/NFR-05 & Sinh mã phòng tự động + UTC+7 (NFR-13).
/// </summary>
public class Sprint3EndToEndLifecycleTests
{
    private sealed class FakeDateTimeProvider : IDateTimeProvider
    {
        public DateTimeOffset Current { get; set; } = new(2027, 1, 13, 10, 0, 0, TimeSpan.FromHours(7));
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

        public Task SendEmailAsync(string to, string subject, string body, bool isHtml = true, CancellationToken cancellationToken = default)
        {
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

    private static IConfiguration CreateConfig() => new ConfigurationBuilder()
        .AddInMemoryCollection(new Dictionary<string, string?>
        {
            ["Supabase:Storage:PrivateDocumentsBucket"] = "private-documents",
            ["Frontend:BaseUrl"] = "https://mbhms.demo"
        })
        .Build();

    private static TicketService CreateTicketService(
        AppDbContext db,
        ICurrentUserService user,
        IDateTimeProvider clock,
        FakeEmailService email) => new(
        db,
        user,
        clock,
        new FakeStorageService(),
        email,
        CreateConfig(),
        new CreateTicketRequestValidator(),
        new UpdateTicketStatusRequestValidator(),
        new CreateTicketCommentRequestValidator(),
        new RateTicketRequestValidator());

    private static NotificationService CreateNotificationService(
        AppDbContext db,
        ICurrentUserService user,
        IDateTimeProvider clock,
        FakeEmailService email) => new(
        db,
        user,
        clock,
        email,
        CreateConfig(),
        new BroadcastBuildingNotificationRequestValidator());

    private static RoomService CreateRoomService(
        AppDbContext db,
        ICurrentUserService user,
        IDateTimeProvider clock) => new(
        db,
        user,
        new FakeStorageService(),
        clock,
        CreateConfig(),
        new CreateRoomRequestValidator(),
        new UpdateRoomRequestValidator(),
        new UpdateRoomStatusRequestValidator());

    private sealed record SeedIds(
        Guid OwnerId,
        Guid ManagerAId,
        Guid ManagerBId,
        Guid TenantA1UserId,
        Guid TenantA2UserId,
        Guid TenantB1UserId,
        Guid TenantExpiredUserId,
        Guid BuildingAId,
        Guid BuildingBId,
        Guid RoomA101Id,
        Guid RoomA102Id,
        Guid RoomB101Id,
        Guid ContractA1Id,
        Guid ContractB1Id);

    private static async Task<SeedIds> SeedWorldAsync(string dbName, FakeDateTimeProvider clock)
    {
        var ownerId = Guid.NewGuid();
        var managerAId = Guid.NewGuid();
        var managerBId = Guid.NewGuid();
        var tenantA1UserId = Guid.NewGuid();
        var tenantA2UserId = Guid.NewGuid();
        var tenantB1UserId = Guid.NewGuid();
        var tenantExpiredUserId = Guid.NewGuid();

        var buildingAId = Guid.NewGuid();
        var buildingBId = Guid.NewGuid();
        var roomA101Id = Guid.NewGuid();
        var roomA102Id = Guid.NewGuid();
        var roomA103Id = Guid.NewGuid();
        var roomB101Id = Guid.NewGuid();
        var roomB102Id = Guid.NewGuid();

        var tenantA1Id = Guid.NewGuid();
        var tenantA2Id = Guid.NewGuid();
        var tenantB1Id = Guid.NewGuid();
        var tenantExpiredId = Guid.NewGuid();

        var contractA1Id = Guid.NewGuid();
        var contractA2Id = Guid.NewGuid();
        var contractB1Id = Guid.NewGuid();
        var contractExpiredId = Guid.NewGuid();

        var ownerCtx = new FakeCurrentUserService { UserId = ownerId, Email = "owner@mbhms.vn", Role = UserRole.Owner };
        await using var db = CreateDb(dbName, clock, ownerCtx);

        db.Users.AddRange(
            new User { Id = ownerId, Email = "owner@mbhms.vn", PasswordHash = "h", FullName = "Nguyễn Thị Lan", PhoneNumber = "0909123456", Role = UserRole.Owner, IsActive = true },
            new User { Id = managerAId, Email = "managera@mbhms.vn", PasswordHash = "h", FullName = "Trần Quốc Bảo", PhoneNumber = "0912345678", Role = UserRole.Manager, IsActive = true },
            new User { Id = managerBId, Email = "managerb@mbhms.vn", PasswordHash = "h", FullName = "Lê Hoàng Nam", PhoneNumber = "0912345679", Role = UserRole.Manager, IsActive = true },
            new User { Id = tenantA1UserId, Email = "minh.a101@sv.vn", PasswordHash = "h", FullName = "Nguyễn Văn Minh", PhoneNumber = "0987654321", Role = UserRole.Tenant, IsActive = true },
            new User { Id = tenantA2UserId, Email = "huy.a102@sv.vn", PasswordHash = "h", FullName = "Trần Gia Huy", PhoneNumber = "0987654322", Role = UserRole.Tenant, IsActive = true },
            new User { Id = tenantB1UserId, Email = "linh.b101@sv.vn", PasswordHash = "h", FullName = "Phạm Thùy Linh", PhoneNumber = "0987654323", Role = UserRole.Tenant, IsActive = true },
            new User { Id = tenantExpiredUserId, Email = "old.a103@sv.vn", PasswordHash = "h", FullName = "Khách Cũ", PhoneNumber = "0987654324", Role = UserRole.Tenant, IsActive = true });

        db.Buildings.AddRange(
            new Building { Id = buildingAId, Name = "Dãy A - Khu ĐHQG", Address = "Thủ Đức", TotalRooms = 3, ManagerId = managerAId },
            new Building { Id = buildingBId, Name = "Dãy B - Bình Thạnh", Address = "Bình Thạnh", TotalRooms = 2, ManagerId = managerBId });

        db.Rooms.AddRange(
            new Room { Id = roomA101Id, BuildingId = buildingAId, RoomNumber = "A101", RoomType = RoomType.Double, AreaSquareMeters = 22, BasePrice = 2500000m, MaxOccupants = 2, Status = RoomStatus.Occupied },
            new Room { Id = roomA102Id, BuildingId = buildingAId, RoomNumber = "A102", RoomType = RoomType.Single, AreaSquareMeters = 18, BasePrice = 1800000m, MaxOccupants = 1, Status = RoomStatus.Occupied },
            new Room { Id = roomA103Id, BuildingId = buildingAId, RoomNumber = "A103", RoomType = RoomType.Single, AreaSquareMeters = 18, BasePrice = 1800000m, MaxOccupants = 1, Status = RoomStatus.Empty },
            new Room { Id = roomB101Id, BuildingId = buildingBId, RoomNumber = "B101", RoomType = RoomType.Double, AreaSquareMeters = 24, BasePrice = 2800000m, MaxOccupants = 2, Status = RoomStatus.Occupied },
            new Room { Id = roomB102Id, BuildingId = buildingBId, RoomNumber = "B102", RoomType = RoomType.Single, AreaSquareMeters = 20, BasePrice = 2000000m, MaxOccupants = 1, Status = RoomStatus.Maintenance });

        db.Tenants.AddRange(
            new Tenant { Id = tenantA1Id, UserId = tenantA1UserId, FullName = "Nguyễn Văn Minh", IdentityNumber = "079204000101", PhoneNumber = "0987654321", Email = "minh.a101@sv.vn" },
            new Tenant { Id = tenantA2Id, UserId = tenantA2UserId, FullName = "Trần Gia Huy", IdentityNumber = "079204000102", PhoneNumber = "0987654322", Email = "huy.a102@sv.vn" },
            new Tenant { Id = tenantB1Id, UserId = tenantB1UserId, FullName = "Phạm Thùy Linh", IdentityNumber = "079204000201", PhoneNumber = "0987654323", Email = "linh.b101@sv.vn" },
            new Tenant { Id = tenantExpiredId, UserId = tenantExpiredUserId, FullName = "Khách Cũ", IdentityNumber = "079204000999", PhoneNumber = "0987654324", Email = "old.a103@sv.vn" });

        db.Contracts.AddRange(
            new Contract { Id = contractA1Id, ContractCode = "HD-A101-202609", RoomId = roomA101Id, RepresentativeTenantId = tenantA1Id, StartDate = new DateOnly(2026, 9, 1), EndDate = new DateOnly(2027, 8, 31), MonthlyRent = 2500000m, DepositAmount = 2500000m, Status = ContractStatus.Active },
            new Contract { Id = contractA2Id, ContractCode = "HD-A102-202610", RoomId = roomA102Id, RepresentativeTenantId = tenantA2Id, StartDate = new DateOnly(2026, 10, 1), EndDate = new DateOnly(2027, 9, 30), MonthlyRent = 1800000m, DepositAmount = 1800000m, Status = ContractStatus.Active },
            new Contract { Id = contractB1Id, ContractCode = "HD-B101-202609", RoomId = roomB101Id, RepresentativeTenantId = tenantB1Id, StartDate = new DateOnly(2026, 9, 1), EndDate = new DateOnly(2027, 8, 31), MonthlyRent = 2800000m, DepositAmount = 2800000m, Status = ContractStatus.Active },
            new Contract { Id = contractExpiredId, ContractCode = "HD-A103-202509", RoomId = roomA103Id, RepresentativeTenantId = tenantExpiredId, StartDate = new DateOnly(2025, 9, 1), EndDate = new DateOnly(2026, 8, 31), MonthlyRent = 1800000m, DepositAmount = 1800000m, Status = ContractStatus.Expired });

        db.Invoices.AddRange(
            new Invoice
            {
                Id = Guid.NewGuid(),
                InvoiceCode = "HD202701A101",
                ContractId = contractA1Id,
                RoomId = roomA101Id,
                BillingMonth = "2027-01",
                RoomPriceSnapshot = 2500000m,
                ElectricityAmount = 350000m,
                WaterAmount = 100000m,
                InternetAmount = 100000m,
                WasteAmount = 30000m,
                ParkingAmount = 100000m,
                TotalAmount = 3180000m,
                Status = InvoiceStatus.Paid,
                DueDate = new DateOnly(2027, 1, 5),
                PaidAt = new DateTimeOffset(2027, 1, 3, 14, 0, 0, TimeSpan.FromHours(7))
            },
            new Invoice
            {
                Id = Guid.NewGuid(),
                InvoiceCode = "HD202701A102",
                ContractId = contractA2Id,
                RoomId = roomA102Id,
                BillingMonth = "2027-01",
                RoomPriceSnapshot = 1800000m,
                ElectricityAmount = 210000m,
                WaterAmount = 50000m,
                InternetAmount = 100000m,
                WasteAmount = 30000m,
                TotalAmount = 2190000m,
                Status = InvoiceStatus.Overdue,
                DueDate = new DateOnly(2027, 1, 5)
            },
            new Invoice
            {
                Id = Guid.NewGuid(),
                InvoiceCode = "HD202612B101",
                ContractId = contractB1Id,
                RoomId = roomB101Id,
                BillingMonth = "2026-12",
                RoomPriceSnapshot = 2800000m,
                ElectricityAmount = 420000m,
                WaterAmount = 100000m,
                InternetAmount = 100000m,
                WasteAmount = 30000m,
                TotalAmount = 3450000m,
                Status = InvoiceStatus.Overdue,
                DueDate = new DateOnly(2026, 12, 5)
            });

        await db.SaveChangesAsync();

        return new SeedIds(
            ownerId,
            managerAId,
            managerBId,
            tenantA1UserId,
            tenantA2UserId,
            tenantB1UserId,
            tenantExpiredUserId,
            buildingAId,
            buildingBId,
            roomA101Id,
            roomA102Id,
            roomB101Id,
            contractA1Id,
            contractB1Id);
    }

    [Fact]
    public async Task Scenario1_TicketFullLifecycle_3Images_Notifications_Comments_3DayWaitAndTenantClose_5StarRating_FR30ToFR36()
    {
        var dbName = Guid.NewGuid().ToString();
        var clock = new FakeDateTimeProvider();
        var ids = await SeedWorldAsync(dbName, clock);
        var email = new FakeEmailService();

        var tenantCtx = new FakeCurrentUserService { UserId = ids.TenantA1UserId, Email = "minh.a101@sv.vn", Role = UserRole.Tenant };
        var managerACtx = new FakeCurrentUserService { UserId = ids.ManagerAId, Email = "managera@mbhms.vn", Role = UserRole.Manager, AssignedBuildingIds = new[] { ids.BuildingAId } };

        // 1. Tenant tạo Ticket sự cố kèm tối đa 3 ảnh hợp lệ (FR-30, NOTE-06)
        Guid ticketId;
        await using (var tenantDb = CreateDb(dbName, clock, tenantCtx))
        {
            var ticketSvc = CreateTicketService(tenantDb, tenantCtx, clock, email);
            var images = Enumerable.Range(1, 3).Select(i => new TicketImageUploadItem
            {
                FileName = $"pipe-{i}.jpg",
                ContentType = "image/jpeg",
                Length = 1024,
                Content = new MemoryStream(new byte[] { 0xFF, 0xD8, 0xFF, (byte)i })
            }).ToList();

            var created = await ticketSvc.CreateTicketAsync(new CreateTicketRequestDto
            {
                Title = "Vòi nước bồn rửa bị rỉ liên tục",
                Description = "Nước nhỏ giọt mạnh từ tối qua ở phòng A101.",
                Severity = "URGENT"
            }, images);

            ticketId = created.Id;
            Assert.Equal("NEW", created.Status);
            Assert.Equal("URGENT", created.Severity);
            Assert.Equal(3, created.Images.Count);
            Assert.All(created.Images, img => Assert.Contains("private-documents", img.SignedUrl));
        }

        // 2. Manager Dãy A nhận thông báo In-app chưa đọc & bắt đầu xử lý + bình luận (FR-31, FR-33, FR-35, FR-36)
        await using (var managerDb = CreateDb(dbName, clock, managerACtx))
        {
            var notifSvc = CreateNotificationService(managerDb, managerACtx, clock, email);
            var inbox = await notifSvc.GetMyNotificationsAsync(new NotificationListQueryDto { UnreadOnly = true });
            Assert.True(inbox.UnreadCount >= 1);
            Assert.Contains(inbox.Page.Items, n => n.Type == "TICKET");

            var ticketSvc = CreateTicketService(managerDb, managerACtx, clock, email);
            var inProgress = await ticketSvc.UpdateTicketStatusAsync(ticketId, new UpdateTicketStatusRequestDto { Status = "IN_PROGRESS" });
            Assert.Equal("IN_PROGRESS", inProgress.Status);

            var comment = await ticketSvc.AddCommentAsync(ticketId, new CreateTicketCommentRequestDto
            {
                Content = "Thợ điện nước đang lên thay van khóa trong 30 phút."
            });
            Assert.Equal("MANAGER", comment.AuthorRole);

            var resolved = await ticketSvc.UpdateTicketStatusAsync(ticketId, new UpdateTicketStatusRequestDto { Status = "RESOLVED" });
            Assert.Equal("RESOLVED", resolved.Status);
            Assert.NotNull(resolved.ResolvedAt);

            // Nhân viên không được tự đóng phiếu ngay lập tức trước 3 ngày nếu khách chưa xác nhận
            await Assert.ThrowsAsync<BusinessRuleException>(() =>
                ticketSvc.UpdateTicketStatusAsync(ticketId, new UpdateTicketStatusRequestDto { Status = "CLOSED" }));
        }

        // 3. Khách thuê xác nhận đóng phiếu & đánh giá 5 sao + đánh dấu đã đọc toàn bộ thông báo (FR-31, FR-34, FR-36)
        await using (var tenantDb = CreateDb(dbName, clock, tenantCtx))
        {
            var ticketSvc = CreateTicketService(tenantDb, tenantCtx, clock, email);
            var closed = await ticketSvc.UpdateTicketStatusAsync(ticketId, new UpdateTicketStatusRequestDto { Status = "CLOSED" });
            Assert.Equal("CLOSED", closed.Status);

            var rated = await ticketSvc.RateTicketAsync(ticketId, new RateTicketRequestDto
            {
                Rating = 5,
                RatingComment = "Xử lý rất nhanh và sạch sẽ."
            });
            Assert.Equal((short)5, rated.Rating);

            var notifSvc = CreateNotificationService(tenantDb, tenantCtx, clock, email);
            var tenantInbox = await notifSvc.GetMyNotificationsAsync(new NotificationListQueryDto());
            Assert.True(tenantInbox.UnreadCount >= 1);

            var readAll = await notifSvc.MarkAllAsReadAsync();
            Assert.Equal(0, readAll.UnreadCount);
        }

        Assert.NotEmpty(email.SentEmails);
    }

    [Fact]
    public async Task Scenario2_OwnerBuildingBroadcast_ReachesOnlyActiveBuildingTenants_AndInboxReadFlow_FR36ToFR38()
    {
        var dbName = Guid.NewGuid().ToString();
        var clock = new FakeDateTimeProvider();
        var ids = await SeedWorldAsync(dbName, clock);
        var email = new FakeEmailService();

        var ownerCtx = new FakeCurrentUserService { UserId = ids.OwnerId, Email = "owner@mbhms.vn", Role = UserRole.Owner };
        await using (var ownerDb = CreateDb(dbName, clock, ownerCtx))
        {
            var notifSvc = CreateNotificationService(ownerDb, ownerCtx, clock, email);
            var result = await notifSvc.BroadcastToBuildingAsync(new BroadcastBuildingNotificationRequestDto
            {
                BuildingId = ids.BuildingAId,
                Title = "Lịch vệ sinh bể nước định kỳ Dãy A",
                Content = "Sáng Chủ nhật 08:00–10:00 sẽ tạm ngưng cấp nước để vệ sinh bể.",
                SendEmail = true
            });

            Assert.Equal(2, result.RecipientCount);
            Assert.Equal(2, result.InAppSentCount);
            Assert.Equal(2, result.EmailSentCount);
            Assert.Equal(0, result.EmailFailedCount);
        }

        // Tenant A1 nhận đúng thông báo SYSTEM & đánh dấu đã đọc
        var tenantA1Ctx = new FakeCurrentUserService { UserId = ids.TenantA1UserId, Email = "minh.a101@sv.vn", Role = UserRole.Tenant };
        await using (var dbA1 = CreateDb(dbName, clock, tenantA1Ctx))
        {
            var svc = CreateNotificationService(dbA1, tenantA1Ctx, clock, email);
            var inbox = await svc.GetMyNotificationsAsync(new NotificationListQueryDto { Type = "SYSTEM", UnreadOnly = true });
            Assert.Single(inbox.Page.Items);
            var firstItem = inbox.Page.Items.First();
            Assert.Equal("Lịch vệ sinh bể nước định kỳ Dãy A", firstItem.Title);

            var marked = await svc.MarkAsReadAsync(firstItem.Id);
            Assert.Equal(0, marked.UnreadCount);
        }

        // Tenant Dãy B & Tenant hợp đồng EXPIRED tuyệt đối không nhận thông báo Dãy A
        var tenantB1Ctx = new FakeCurrentUserService { UserId = ids.TenantB1UserId, Email = "linh.b101@sv.vn", Role = UserRole.Tenant };
        await using (var dbB1 = CreateDb(dbName, clock, tenantB1Ctx))
        {
            var svc = CreateNotificationService(dbB1, tenantB1Ctx, clock, email);
            var inbox = await svc.GetMyNotificationsAsync(new NotificationListQueryDto());
            Assert.Empty(inbox.Page.Items);
        }

        var expiredCtx = new FakeCurrentUserService { UserId = ids.TenantExpiredUserId, Email = "old.a103@sv.vn", Role = UserRole.Tenant };
        await using (var dbExp = CreateDb(dbName, clock, expiredCtx))
        {
            var svc = CreateNotificationService(dbExp, expiredCtx, clock, email);
            var inbox = await svc.GetMyNotificationsAsync(new NotificationListQueryDto());
            Assert.Empty(inbox.Page.Items);
        }
    }

    [Fact]
    public async Task Scenario3_Dashboard4KpisUnder3s_AndAll3ReportsPlusValidOpenXmlExcelExports_FR39ToFR43_NFR01()
    {
        var dbName = Guid.NewGuid().ToString();
        var clock = new FakeDateTimeProvider();
        var ids = await SeedWorldAsync(dbName, clock);

        // Thêm 1 ticket mở ở Dãy A để phản ánh lên Dashboard
        var ownerCtx = new FakeCurrentUserService { UserId = ids.OwnerId, Email = "owner@mbhms.vn", Role = UserRole.Owner };
        await using var db = CreateDb(dbName, clock, ownerCtx);
        var tenantA1 = await db.Tenants.FirstAsync(t => t.UserId == ids.TenantA1UserId);
        db.Tickets.Add(new Ticket
        {
            Id = Guid.NewGuid(),
            TicketCode = "TK-202701-001",
            RoomId = ids.RoomA101Id,
            TenantId = tenantA1.Id,
            Title = "Bóng đèn hành lang cháy",
            Description = "Hành lang tầng 1 bị tối.",
            Severity = TicketSeverity.High,
            Status = TicketStatus.New
        });
        await db.SaveChangesAsync();

        var dashboardSvc = new DashboardService(db, ownerCtx, clock);
        var reportSvc = new ReportService(db, ownerCtx, clock);

        // 1. Dashboard 4 KPI thật dưới 3 giây (FR-39, NFR-01)
        var sw = Stopwatch.StartNew();
        var summary = await dashboardSvc.GetSummaryAsync(new DashboardSummaryQueryDto { BillingMonth = "2027-01" });
        sw.Stop();

        Assert.True(sw.ElapsedMilliseconds < 3000, $"Dashboard took {sw.ElapsedMilliseconds}ms");
        Assert.Equal(5, summary.Kpis.TotalRooms);
        Assert.Equal(3, summary.Kpis.OccupiedRooms);
        Assert.Equal(60.0m, summary.Kpis.OccupancyRatePercent);
        Assert.Equal(3180000m, summary.Kpis.MonthlyCollectedRevenue);
        Assert.Equal(2, summary.Kpis.OverdueInvoicesCount);
        Assert.Equal(1, summary.Kpis.OpenTicketsCount);

        // 2. Báo cáo Doanh thu 12 tháng liên tục zero-fill (FR-40)
        var revenue = await reportSvc.GetRevenueReportAsync(new RevenueReportQueryDto { Months = 12 });
        Assert.Equal(12, revenue.Series.Count);
        Assert.Equal(3180000m, revenue.TotalCollected12Months);

        // 3. Báo cáo Công nợ quá hạn sắp xếp OverdueDays DESC (FR-41)
        var overdue = await reportSvc.GetOverdueDebtsReportAsync(null);
        Assert.Equal(2, overdue.TotalOverdueCount);
        Assert.Equal("HD202612B101", overdue.Items[0].InvoiceCode);
        Assert.True(overdue.Items[0].OverdueDays > overdue.Items[1].OverdueDays);

        // 4. Báo cáo Tỷ lệ lấp đầy (FR-42)
        var occupancy = await reportSvc.GetOccupancyReportAsync(new OccupancyReportQueryDto { Months = 6 });
        Assert.Equal(5, occupancy.TotalRooms);
        Assert.Equal(3, occupancy.OccupiedRooms);
        Assert.Equal(2, occupancy.Buildings.Count);
        Assert.Equal(6, occupancy.MonthlySeries.Count);

        // 5. Xuất 3 tệp Excel OpenXML .xlsx hợp lệ (FR-43)
        foreach (var type in new[] { "revenue", "overdue-debts", "occupancy" })
        {
            var file = await reportSvc.ExportReportExcelAsync(new ExportReportExcelQueryDto { ReportType = type, Months = 12 });
            Assert.EndsWith(".xlsx", file.FileName);
            Assert.Equal("application/vnd.openxmlformats-officedocument.spreadsheetml.sheet", file.ContentType);
            Assert.NotEmpty(file.Content);

            using var zip = new ZipArchive(new MemoryStream(file.Content), ZipArchiveMode.Read);
            Assert.NotNull(zip.GetEntry("[Content_Types].xml"));
            Assert.NotNull(zip.GetEntry("xl/workbook.xml"));
            var sheetEntry = zip.GetEntry("xl/worksheets/sheet1.xml");
            Assert.NotNull(sheetEntry);
            using var reader = new StreamReader(sheetEntry!.Open());
            var doc = XDocument.Parse(await reader.ReadToEndAsync());
            Assert.NotNull(doc.Root);
        }
    }

    [Fact]
    public async Task Scenario4_Sprint3SecurityMatrix_EnforcesBr14AndRolePoliciesAcrossAllServices_NFR05()
    {
        var dbName = Guid.NewGuid().ToString();
        var clock = new FakeDateTimeProvider();
        var ids = await SeedWorldAsync(dbName, clock);
        var email = new FakeEmailService();

        var managerACtx = new FakeCurrentUserService
        {
            UserId = ids.ManagerAId,
            Email = "managera@mbhms.vn",
            Role = UserRole.Manager,
            AssignedBuildingIds = new[] { ids.BuildingAId }
        };

        await using var db = CreateDb(dbName, clock, managerACtx);
        var dashboardSvc = new DashboardService(db, managerACtx, clock);
        var reportSvc = new ReportService(db, managerACtx, clock);
        var notifSvc = CreateNotificationService(db, managerACtx, clock, email);
        var ticketSvc = CreateTicketService(db, managerACtx, clock, email);

        // Manager không được truy cập các API OwnerOnly
        await Assert.ThrowsAsync<ForbiddenAccessException>(() => dashboardSvc.GetSummaryAsync(new DashboardSummaryQueryDto()));
        await Assert.ThrowsAsync<ForbiddenAccessException>(() => reportSvc.GetRevenueReportAsync(new RevenueReportQueryDto()));
        await Assert.ThrowsAsync<ForbiddenAccessException>(() => reportSvc.GetOccupancyReportAsync(new OccupancyReportQueryDto()));
        await Assert.ThrowsAsync<ForbiddenAccessException>(() => reportSvc.ExportReportExcelAsync(new ExportReportExcelQueryDto { ReportType = "revenue" }));
        await Assert.ThrowsAsync<ForbiddenAccessException>(() => notifSvc.BroadcastToBuildingAsync(new BroadcastBuildingNotificationRequestDto
        {
            BuildingId = ids.BuildingAId,
            Title = "Test",
            Content = "Test"
        }));

        // Manager Dãy A bị chặn 403 khi cố xem Công nợ hoặc Ticket của Dãy B (BR-14)
        await Assert.ThrowsAsync<ForbiddenAccessException>(() => reportSvc.GetOverdueDebtsReportAsync(ids.BuildingBId));
        await Assert.ThrowsAsync<ForbiddenAccessException>(() => ticketSvc.GetTicketsAsync(new TicketListQueryDto { BuildingId = ids.BuildingBId }));

        // Manager Dãy A xem Công nợ không truyền buildingId -> chỉ trả về hóa đơn Dãy A (BR-14)
        var scopedOverdue = await reportSvc.GetOverdueDebtsReportAsync(null);
        Assert.Single(scopedOverdue.Items);
        Assert.Equal("HD202701A102", scopedOverdue.Items[0].InvoiceCode);

        // Manager không được tạo Ticket (TenantOnly)
        await Assert.ThrowsAsync<ForbiddenAccessException>(() => ticketSvc.CreateTicketAsync(new CreateTicketRequestDto
        {
            Title = "Manager test",
            Description = "Không hợp lệ",
            Severity = "LOW"
        }));
    }

    [Fact]
    public async Task Scenario5_AutoGeneratedRoomCodes_FeedIntoDashboardAndOccupancy_WithVietnamUtcPlus7_NFR13()
    {
        var dbName = Guid.NewGuid().ToString();
        var clock = new FakeDateTimeProvider();
        var ids = await SeedWorldAsync(dbName, clock);

        var ownerCtx = new FakeCurrentUserService { UserId = ids.OwnerId, Email = "owner@mbhms.vn", Role = UserRole.Owner };
        await using var db = CreateDb(dbName, clock, ownerCtx);
        var roomSvc = CreateRoomService(db, ownerCtx, clock);
        var dashboardSvc = new DashboardService(db, ownerCtx, clock);

        // Dãy A đã có A101, A102, A103 -> tầng 1 tự sinh A104, tầng 2 tự sinh A201
        var createdA104 = await roomSvc.CreateRoomAsync(new CreateRoomRequestDto
        {
            BuildingId = ids.BuildingAId,
            Floor = 1,
            RoomType = "SINGLE",
            AreaSquareMeters = 19,
            BasePrice = 2000000m,
            MaxOccupants = 1,
            Status = "EMPTY"
        });
        Assert.Equal("A104", createdA104.RoomNumber);

        var createdA201 = await roomSvc.CreateRoomAsync(new CreateRoomRequestDto
        {
            BuildingId = ids.BuildingAId,
            Floor = 2,
            RoomType = "DOUBLE",
            AreaSquareMeters = 24,
            BasePrice = 2700000m,
            MaxOccupants = 2,
            Status = "EMPTY"
        });
        Assert.Equal("A201", createdA201.RoomNumber);

        // Dashboard phản ánh ngay 7 phòng (5 cũ + 2 mới) & mốc thời gian chuẩn UTC+7 (NFR-13)
        var summary = await dashboardSvc.GetSummaryAsync(new DashboardSummaryQueryDto { BillingMonth = "2027-01" });
        Assert.Equal(7, summary.Kpis.TotalRooms);
        Assert.Equal(TimeSpan.FromHours(7), summary.GeneratedAt.Offset);
    }
}
