using System.Reflection;
using System.Text;
using MBHMS.Application.Common.Interfaces;
using MBHMS.Application.Features.Buildings.DTOs;
using MBHMS.Application.Features.Buildings.Validators;
using MBHMS.Application.Features.Contracts.DTOs;
using MBHMS.Application.Features.Contracts.Validators;
using MBHMS.Application.Features.Dashboard.DTOs;
using MBHMS.Application.Features.ElectricityReadings.DTOs;
using MBHMS.Application.Features.ElectricityReadings.Validators;
using MBHMS.Application.Features.Invoices.DTOs;
using MBHMS.Application.Features.Invoices.Validators;
using MBHMS.Application.Features.Notifications.DTOs;
using MBHMS.Application.Features.Notifications.Validators;
using MBHMS.Application.Features.Reports.DTOs;
using MBHMS.Application.Features.Rooms.DTOs;
using MBHMS.Application.Features.Rooms.Validators;
using MBHMS.Application.Features.Tenants.DTOs;
using MBHMS.Application.Features.Tenants.Validators;
using MBHMS.Application.Features.Tickets.DTOs;
using MBHMS.Application.Features.Tickets.Validators;
using MBHMS.Application.Features.Users.DTOs;
using MBHMS.Application.Features.Users.Validators;
using MBHMS.Domain.Common;
using MBHMS.Domain.Constants;
using MBHMS.Domain.Entities;
using MBHMS.Domain.Enums;
using MBHMS.Domain.Exceptions;
using MBHMS.Infrastructure.Persistence;
using MBHMS.Infrastructure.Persistence.Interceptors;
using MBHMS.Infrastructure.Security;
using MBHMS.Infrastructure.Services;
using MBHMS.WebApi.Controllers;
using Microsoft.AspNetCore.Authorization;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging.Abstractions;
using Xunit;

namespace MBHMS.UnitTests.Security;

/// <summary>
/// Ma trận Kiểm thử Bảo mật Phân quyền Chéo Dãy BR-14 (TC-SEC-01 .. TC-SEC-10, AC-03)
/// &amp; Kiểm thử Chuyên sâu Đồng bộ Ngoại tuyến Offline-First (TC-ELEC-06, TC-ELEC-07, NFR-09, AC-06) — Ngày 58.
/// </summary>
public class CrossBuildingSecurityAndOfflineAuditTests
{
    private const string ValidSePaySecret = "sp_day58_security_secret_2027_fixedtime";

    private sealed class FakeClock : IDateTimeProvider
    {
        public DateTimeOffset Current { get; set; } = new(2027, 1, 27, 15, 0, 0, TimeSpan.FromHours(7));
        public DateTime Now => Current.DateTime;
        public DateTimeOffset NowOffset => Current;
        public DateTime UtcNow => Current.UtcDateTime;
        public DateOnly Today => DateOnly.FromDateTime(Current.DateTime);
    }

    private sealed class ActorContext : ICurrentUserService
    {
        public Guid? UserId { get; init; }
        public string? Email { get; init; }
        public UserRole? Role { get; init; }
        public IReadOnlyList<Guid> AssignedBuildingIds { get; init; } = Array.Empty<Guid>();
        public bool IsAuthenticated => UserId.HasValue && Role.HasValue;
        public bool IsOwner => IsAuthenticated && Role == UserRole.Owner;
        public bool IsManager => IsAuthenticated && Role == UserRole.Manager;
        public bool IsTenant => IsAuthenticated && Role == UserRole.Tenant;

        public static ActorContext Owner(Guid id) => new() { UserId = id, Email = "owner@mbhms.vn", Role = UserRole.Owner };
        public static ActorContext Manager(Guid id, string email, params Guid[] buildingIds) => new()
        {
            UserId = id,
            Email = email,
            Role = UserRole.Manager,
            AssignedBuildingIds = buildingIds
        };
        public static ActorContext Tenant(Guid id, string email) => new()
        {
            UserId = id,
            Email = email,
            Role = UserRole.Tenant
        };
    }

    private sealed class NoOpEmailService : IEmailService
    {
        public Task SendEmailAsync(string to, string subject, string body, bool isHtml = true, CancellationToken cancellationToken = default)
            => Task.CompletedTask;

        public Task SendEmailWithAttachmentAsync(string to, string subject, string body, byte[] attachmentBytes, string attachmentFileName, CancellationToken cancellationToken = default)
            => Task.CompletedTask;
    }

    private sealed class RecordingStorageService : IStorageService
    {
        public List<(string Bucket, string Key)> PrivateUploads { get; } = new();
        public List<(string Bucket, string Key, int Ttl)> SignedUrlCalls { get; } = new();

        public Task<string> UploadPublicFileAsync(string bucketName, string fileName, Stream content, string contentType, CancellationToken cancellationToken = default)
            => Task.FromResult($"https://demo.supabase.co/storage/v1/object/public/{bucketName}/{fileName}");

        public Task<string> UploadPrivateFileAsync(string bucketName, string fileName, Stream content, string contentType, CancellationToken cancellationToken = default)
        {
            PrivateUploads.Add((bucketName, fileName));
            return Task.FromResult(fileName);
        }

        public Task<string> GetSignedUrlAsync(string bucketName, string fileName, int expirySeconds = 900, CancellationToken cancellationToken = default)
        {
            SignedUrlCalls.Add((bucketName, fileName, expirySeconds));
            return Task.FromResult($"https://demo.supabase.co/storage/v1/object/sign/{bucketName}/{fileName}?ttl={expirySeconds}");
        }

        public Task DeleteFileAsync(string bucketName, string fileName, CancellationToken cancellationToken = default)
            => Task.CompletedTask;
    }

    private sealed class ServiceScope : IAsyncDisposable
    {
        public AppDbContext Db { get; }
        public BuildingService Buildings { get; }
        public RoomService Rooms { get; }
        public TenantService Tenants { get; }
        public ContractService Contracts { get; }
        public ContractExpiryReminderService ExpiryReminders { get; }
        public UtilityPriceService UtilityPrices { get; }
        public ElectricityReadingService Electricity { get; }
        public InvoiceService Invoices { get; }
        public InvoiceOverdueService Overdue { get; }
        public InvoicePdfService InvoicePdf { get; }
        public SePayWebhookService SePayWebhook { get; }
        public TicketService Tickets { get; }
        public NotificationService Notifications { get; }
        public DashboardService Dashboard { get; }
        public ReportService Reports { get; }
        public UserService Users { get; }

        public ServiceScope(
            string dbName,
            FakeClock clock,
            ActorContext actor,
            RecordingStorageService storage,
            IConfiguration config)
        {
            var options = new DbContextOptionsBuilder<AppDbContext>()
                .UseInMemoryDatabase(dbName)
                .Options;
            var auditable = new AuditableEntitySaveChangesInterceptor(clock, actor);
            var auditLog = new AuditLogSaveChangesInterceptor(clock, actor);
            Db = new AppDbContext(options, auditable, actor, auditLog);

            var email = new NoOpEmailService();
            var hasher = new BcryptPasswordHasher();
            var jwt = new JwtTokenService(config, clock);

            Buildings = new BuildingService(Db, new CreateBuildingRequestValidator(), new UpdateBuildingRequestValidator());
            Rooms = new RoomService(Db, actor, storage, clock, config, new CreateRoomRequestValidator(), new UpdateRoomRequestValidator(), new UpdateRoomStatusRequestValidator());
            Tenants = new TenantService(Db, actor, storage, config, new CreateTenantRequestValidator(clock), new UpdateTenantRequestValidator(clock));
            Contracts = new ContractService(Db, actor, storage, config, new CreateContractRequestValidator(), new RenewContractRequestValidator(), new TerminateContractRequestValidator());
            ExpiryReminders = new ContractExpiryReminderService(Db, actor, clock, email, config, NullLogger<ContractExpiryReminderService>.Instance);
            UtilityPrices = new UtilityPriceService(Db, actor, new UpdateUtilityPricesRequestValidator());
            Electricity = new ElectricityReadingService(Db, actor, clock, storage, config, UtilityPrices, new UpsertElectricityReadingRequestValidator(), new SyncElectricityReadingsBatchRequestValidator());
            Invoices = new InvoiceService(Db, actor, clock, UtilityPrices, email, config, NullLogger<InvoiceService>.Instance, new GenerateMonthlyInvoicesRequestValidator(), new UpsertInvoiceExtraFeeRequestValidator(), new SendInvoicesBatchRequestValidator(), new MarkCashPaidRequestValidator());
            Overdue = new InvoiceOverdueService(Db, actor, clock, email, config, NullLogger<InvoiceOverdueService>.Instance);
            InvoicePdf = new InvoicePdfService(Invoices, clock, config);
            SePayWebhook = new SePayWebhookService(Db, clock, email, config, NullLogger<SePayWebhookService>.Instance);
            Tickets = new TicketService(Db, actor, clock, storage, email, config, new CreateTicketRequestValidator(), new UpdateTicketStatusRequestValidator(), new CreateTicketCommentRequestValidator(), new RateTicketRequestValidator());
            Notifications = new NotificationService(Db, actor, clock, email, config, new BroadcastBuildingNotificationRequestValidator());
            Dashboard = new DashboardService(Db, actor, clock);
            Reports = new ReportService(Db, actor, clock);
            Users = new UserService(Db, actor, hasher, jwt, clock, email, config, new CreateManagerRequestValidator(), new UpdateManagerRequestValidator(), new ProvisionTenantAccountRequestValidator(), new UpdateProfileRequestValidator(), new ChangePasswordRequestValidator());
        }

        public ValueTask DisposeAsync() => Db.DisposeAsync();
    }

    private sealed record DualBuildingWorld(
        Guid OwnerId,
        Guid ManagerAId,
        Guid ManagerBId,
        Guid TenantAUserId,
        Guid TenantBUserId,
        Guid BuildingAId,
        Guid BuildingBId,
        Guid RoomA101Id,
        Guid RoomA102Id,
        Guid RoomA103Id,
        Guid RoomB101Id,
        Guid TenantAId,
        Guid TenantBId,
        Guid ContractAId,
        Guid ContractBId,
        Guid InvoiceADraftId,
        Guid InvoiceASentId,
        Guid InvoiceBDraftId,
        Guid InvoiceBOverdueId,
        Guid TicketAId,
        Guid TicketBId,
        Guid NotificationBId,
        Guid ReadingBId);

    private static IConfiguration CreateConfig(string? webhookSecret = ValidSePaySecret) => new ConfigurationBuilder()
        .AddInMemoryCollection(new Dictionary<string, string?>
        {
            ["Jwt:Secret"] = "mbhms_day58_security_audit_jwt_secret_at_least_32_characters!!",
            ["Jwt:Issuer"] = "MBHMS.WebApi",
            ["Jwt:Audience"] = "MBHMS.Client",
            ["App:FrontendUrl"] = "https://mbhms.vercel.app",
            ["Frontend:BaseUrl"] = "https://mbhms.vercel.app",
            ["Supabase:Storage:PublicRoomsBucket"] = "public-rooms",
            ["Supabase:Storage:PrivateDocumentsBucket"] = "private-documents",
            ["SePay:BankCode"] = "MBBank",
            ["SePay:BankName"] = "MB Bank",
            ["SePay:AccountNumber"] = "0909123456888",
            ["SePay:AccountHolder"] = "NGUYEN THI LAN",
            ["SePay:QrTemplate"] = "compact",
            ["SePay:WebhookSecret"] = webhookSecret
        })
        .Build();

    private static async Task<DualBuildingWorld> SeedDualBuildingWorldAsync(string dbName, FakeClock clock, RecordingStorageService storage, IConfiguration config)
    {
        var ownerId = Guid.CreateVersion7();
        var managerAId = Guid.CreateVersion7();
        var managerBId = Guid.CreateVersion7();
        var tenantAUserId = Guid.CreateVersion7();
        var tenantBUserId = Guid.CreateVersion7();

        var buildingAId = Guid.CreateVersion7();
        var buildingBId = Guid.CreateVersion7();
        var roomA101Id = Guid.CreateVersion7();
        var roomA102Id = Guid.CreateVersion7();
        var roomA103Id = Guid.CreateVersion7();
        var roomB101Id = Guid.CreateVersion7();

        var tenantAId = Guid.CreateVersion7();
        var tenantBId = Guid.CreateVersion7();
        var contractAId = Guid.CreateVersion7();
        var contractBId = Guid.CreateVersion7();
        var invADraftId = Guid.CreateVersion7();
        var invASentId = Guid.CreateVersion7();
        var invBDraftId = Guid.CreateVersion7();
        var invBOverdueId = Guid.CreateVersion7();
        var ticketAId = Guid.CreateVersion7();
        var ticketBId = Guid.CreateVersion7();
        var notifBId = Guid.CreateVersion7();
        var readingBId = Guid.CreateVersion7();

        await using var s = new ServiceScope(dbName, clock, ActorContext.Owner(ownerId), storage, config);

        s.Db.Users.AddRange(
            new User { Id = ownerId, Email = "owner@mbhms.vn", PasswordHash = "$2a$11$h", FullName = "Chị Lan", PhoneNumber = "0909000001", Role = UserRole.Owner, IsActive = true },
            new User { Id = managerAId, Email = "managera@mbhms.vn", PasswordHash = "$2a$11$h", FullName = "Quản lý Dãy A", PhoneNumber = "0909000002", Role = UserRole.Manager, IsActive = true },
            new User { Id = managerBId, Email = "managerb@mbhms.vn", PasswordHash = "$2a$11$h", FullName = "Quản lý Dãy B", PhoneNumber = "0909000003", Role = UserRole.Manager, IsActive = true },
            new User { Id = tenantAUserId, Email = "tenanta@sv.vn", PasswordHash = "$2a$11$h", FullName = "Khách Dãy A", PhoneNumber = "0988000001", Role = UserRole.Tenant, IsActive = true },
            new User { Id = tenantBUserId, Email = "tenantb@sv.vn", PasswordHash = "$2a$11$h", FullName = "Khách Dãy B", PhoneNumber = "0988000002", Role = UserRole.Tenant, IsActive = true });

        s.Db.Buildings.AddRange(
            new Building { Id = buildingAId, Name = "Dãy A", Address = "Thủ Đức", TotalRooms = 10, ManagerId = managerAId },
            new Building { Id = buildingBId, Name = "Dãy B", Address = "Thủ Đức", TotalRooms = 10, ManagerId = managerBId });

        s.Db.Rooms.AddRange(
            new Room { Id = roomA101Id, BuildingId = buildingAId, RoomNumber = "A101", RoomType = RoomType.Single, AreaSquareMeters = 20, BasePrice = 2500000m, MaxOccupants = 1, Status = RoomStatus.Occupied },
            new Room { Id = roomA102Id, BuildingId = buildingAId, RoomNumber = "A102", RoomType = RoomType.Single, AreaSquareMeters = 20, BasePrice = 2400000m, MaxOccupants = 1, Status = RoomStatus.Occupied },
            new Room { Id = roomA103Id, BuildingId = buildingAId, RoomNumber = "A103", RoomType = RoomType.Single, AreaSquareMeters = 20, BasePrice = 2300000m, MaxOccupants = 1, Status = RoomStatus.Occupied },
            new Room { Id = roomB101Id, BuildingId = buildingBId, RoomNumber = "B101", RoomType = RoomType.Double, AreaSquareMeters = 24, BasePrice = 2800000m, MaxOccupants = 2, Status = RoomStatus.Occupied });

        s.Db.Tenants.AddRange(
            new Tenant { Id = tenantAId, UserId = tenantAUserId, FullName = "Khách Dãy A", IdentityNumber = "079204008801", PhoneNumber = "0988000001", Email = "tenanta@sv.vn", IdentityCardFrontKey = "id-cards/a-front.jpg" },
            new Tenant { Id = tenantBId, UserId = tenantBUserId, FullName = "Khách Dãy B", IdentityNumber = "079204008802", PhoneNumber = "0988000002", Email = "tenantb@sv.vn", IdentityCardFrontKey = "id-cards/b-front.jpg" });

        s.Db.Contracts.AddRange(
            new Contract { Id = contractAId, ContractCode = "HD-A101-202610", RoomId = roomA101Id, RepresentativeTenantId = tenantAId, StartDate = new DateOnly(2026, 10, 1), EndDate = new DateOnly(2027, 2, 15), MonthlyRent = 2500000m, DepositAmount = 2500000m, VehicleCount = 1, Status = ContractStatus.Active, SignedPdfKey = "contracts/a101.pdf" },
            new Contract { Id = contractBId, ContractCode = "HD-B101-202610", RoomId = roomB101Id, RepresentativeTenantId = tenantBId, StartDate = new DateOnly(2026, 10, 1), EndDate = new DateOnly(2027, 2, 10), MonthlyRent = 2800000m, DepositAmount = 2800000m, VehicleCount = 1, Status = ContractStatus.Active, SignedPdfKey = "contracts/b101.pdf" });

        s.Db.ElectricityReadings.AddRange(
            new ElectricityReading { Id = Guid.CreateVersion7(), RoomId = roomA101Id, BillingMonth = "2026-11", OldIndex = 100, NewIndex = 150, UsageKwh = 50, RecordedByUserId = managerAId, ClientSyncId = Guid.CreateVersion7() },
            new ElectricityReading { Id = Guid.CreateVersion7(), RoomId = roomA101Id, BillingMonth = "2026-12", OldIndex = 150, NewIndex = 200, UsageKwh = 50, RecordedByUserId = managerAId, ClientSyncId = Guid.CreateVersion7() },
            new ElectricityReading { Id = Guid.CreateVersion7(), RoomId = roomA102Id, BillingMonth = "2026-11", OldIndex = 300, NewIndex = 340, UsageKwh = 40, RecordedByUserId = managerAId, ClientSyncId = Guid.CreateVersion7() },
            new ElectricityReading { Id = Guid.CreateVersion7(), RoomId = roomA102Id, BillingMonth = "2026-12", OldIndex = 340, NewIndex = 380, UsageKwh = 40, RecordedByUserId = managerAId, ClientSyncId = Guid.CreateVersion7() },
            new ElectricityReading { Id = Guid.CreateVersion7(), RoomId = roomA103Id, BillingMonth = "2026-12", OldIndex = 500, NewIndex = 550, UsageKwh = 50, RecordedByUserId = managerAId, ClientSyncId = Guid.CreateVersion7() },
            new ElectricityReading { Id = readingBId, RoomId = roomB101Id, BillingMonth = "2026-12", OldIndex = 400, NewIndex = 460, UsageKwh = 60, MeterPhotoKey = "meters/b101-202612.jpg", RecordedByUserId = managerBId, ClientSyncId = Guid.CreateVersion7() });

        s.Db.Invoices.AddRange(
            new Invoice { Id = invADraftId, InvoiceCode = "HD202701A101", ContractId = contractAId, RoomId = roomA101Id, BillingMonth = "2027-01", DueDate = new DateOnly(2027, 2, 5), RoomPriceSnapshot = 2500000m, TotalAmount = 2950000m, Status = InvoiceStatus.Draft },
            new Invoice { Id = invASentId, InvoiceCode = "HD202612A101", ContractId = contractAId, RoomId = roomA101Id, BillingMonth = "2026-12", DueDate = new DateOnly(2027, 1, 5), RoomPriceSnapshot = 2500000m, TotalAmount = 2950000m, Status = InvoiceStatus.Sent },
            new Invoice { Id = invBDraftId, InvoiceCode = "HD202701B101", ContractId = contractBId, RoomId = roomB101Id, BillingMonth = "2027-01", DueDate = new DateOnly(2027, 2, 5), RoomPriceSnapshot = 2800000m, TotalAmount = 3300000m, Status = InvoiceStatus.Draft },
            new Invoice { Id = invBOverdueId, InvoiceCode = "HD202612B101", ContractId = contractBId, RoomId = roomB101Id, BillingMonth = "2026-12", DueDate = new DateOnly(2027, 1, 5), RoomPriceSnapshot = 2800000m, TotalAmount = 3300000m, Status = InvoiceStatus.Overdue });

        s.Db.Tickets.AddRange(
            new Ticket { Id = ticketAId, TicketCode = "TK-202701-001", RoomId = roomA101Id, TenantId = tenantAId, Title = "Hỏng bóng đèn A101", Description = "Đèn nhấp nháy.", Severity = TicketSeverity.Medium, Status = TicketStatus.New, ImageKey1 = "tickets/a1.jpg" },
            new Ticket { Id = ticketBId, TicketCode = "TK-202701-002", RoomId = roomB101Id, TenantId = tenantBId, Title = "Rò nước B101", Description = "Ống xả bị rỉ.", Severity = TicketSeverity.High, Status = TicketStatus.Closed, ImageKey1 = "tickets/b1.jpg" });

        s.Db.Notifications.Add(
            new Notification { Id = notifBId, UserId = tenantBUserId, Title = "Thông báo riêng Tenant B", Content = "Hóa đơn B101.", Type = NotificationType.Invoice, IsRead = false });

        await s.Db.SaveChangesAsync();

        return new DualBuildingWorld(
            ownerId, managerAId, managerBId, tenantAUserId, tenantBUserId,
            buildingAId, buildingBId, roomA101Id, roomA102Id, roomA103Id, roomB101Id,
            tenantAId, tenantBId, contractAId, contractBId,
            invADraftId, invASentId, invBDraftId, invBOverdueId,
            ticketAId, ticketBId, notifBId, readingBId);
    }

    private static async Task AssertForbiddenOrNotFoundAsync(Func<Task> action)
    {
        var ex = await Assert.ThrowsAnyAsync<Exception>(action);
        Assert.True(
            ex is ForbiddenAccessException or NotFoundException,
            $"Expected ForbiddenAccessException or NotFoundException, but got {ex.GetType().Name}: {ex.Message}");
    }

    // =========================================================================
    // TC-SEC-01 (AC-03, BR-14): Manager A bị cô lập hoàn toàn khỏi Dãy B & Phòng B
    // =========================================================================
    [Fact]
    public async Task TC_SEC_01_ManagerA_BlockedFromBuildingB_AndRoomB_AcrossAllOperations_BR14()
    {
        var dbName = nameof(TC_SEC_01_ManagerA_BlockedFromBuildingB_AndRoomB_AcrossAllOperations_BR14);
        var clock = new FakeClock();
        var storage = new RecordingStorageService();
        var config = CreateConfig();
        var w = await SeedDualBuildingWorldAsync(dbName, clock, storage, config);

        var mgrA = ActorContext.Manager(w.ManagerAId, "managera@mbhms.vn", w.BuildingAId);
        await using var s = new ServiceScope(dbName, clock, mgrA, storage, config);

        // Global Query Filter chỉ trả Dãy A & phòng Dãy A
        var buildings = await s.Buildings.GetBuildingsAsync();
        Assert.Single(buildings);
        Assert.Equal(w.BuildingAId, buildings[0].Id);

        var rooms = await s.Rooms.GetRoomsAsync(new RoomFilterQueryDto());
        Assert.All(rooms.Items, r => Assert.Equal(w.BuildingAId, r.BuildingId));

        // Mọi truy vấn / ghi chỉ định Dãy B hoặc Phòng B bị chặn 403/404
        await AssertForbiddenOrNotFoundAsync(() => s.Buildings.GetBuildingByIdAsync(w.BuildingBId));
        await Assert.ThrowsAsync<ForbiddenAccessException>(() => s.Rooms.GetRoomsAsync(new RoomFilterQueryDto { BuildingId = w.BuildingBId }));
        await Assert.ThrowsAsync<ForbiddenAccessException>(() => s.Rooms.GetRoomGridAsync(new RoomGridQueryDto { BuildingId = w.BuildingBId }));
        await AssertForbiddenOrNotFoundAsync(() => s.Rooms.GetRoomByIdAsync(w.RoomB101Id));
        await Assert.ThrowsAsync<ForbiddenAccessException>(() => s.Rooms.CreateRoomAsync(new CreateRoomRequestDto
        {
            BuildingId = w.BuildingBId,
            RoomNumber = "B199",
            RoomType = "SINGLE",
            AreaSquareMeters = 18,
            BasePrice = 2000000m,
            MaxOccupants = 1,
            Status = "EMPTY"
        }));
        await AssertForbiddenOrNotFoundAsync(() => s.Rooms.UpdateRoomStatusAsync(w.RoomB101Id, new UpdateRoomStatusRequestDto { Status = "MAINTENANCE" }));
        await AssertForbiddenOrNotFoundAsync(() => s.Rooms.UploadRoomImagesAsync(w.RoomB101Id, new[]
        {
            new RoomImageUploadItem { FileName = "x.jpg", ContentType = "image/jpeg", Length = 100, Content = new MemoryStream(new byte[10]) }
        }));
    }

    // =========================================================================
    // TC-SEC-02 (AC-03, BR-14, NFR-06): Manager A bị chặn đọc/sửa/Signed URL CCCD của khách Dãy B
    // =========================================================================
    [Fact]
    public async Task TC_SEC_02_ManagerA_BlockedFromBuildingB_TenantsAndIdCardSignedUrls_BR14_NFR06()
    {
        var dbName = nameof(TC_SEC_02_ManagerA_BlockedFromBuildingB_TenantsAndIdCardSignedUrls_BR14_NFR06);
        var clock = new FakeClock();
        var storage = new RecordingStorageService();
        var config = CreateConfig();
        var w = await SeedDualBuildingWorldAsync(dbName, clock, storage, config);

        var mgrA = ActorContext.Manager(w.ManagerAId, "managera@mbhms.vn", w.BuildingAId);
        await using var s = new ServiceScope(dbName, clock, mgrA, storage, config);

        await AssertForbiddenOrNotFoundAsync(() => s.Tenants.GetTenantByIdAsync(w.TenantBId));
        await AssertForbiddenOrNotFoundAsync(() => s.Tenants.UpdateTenantAsync(w.TenantBId, new UpdateTenantRequestDto
        {
            FullName = "Đổi tên trái phép",
            IdentityNumber = "079204008802",
            PhoneNumber = "0988000002"
        }));
        await AssertForbiddenOrNotFoundAsync(() => s.Tenants.UploadIdCardAsync(
            w.TenantBId,
            new TenantIdCardUploadItem { FileName = "cccd.jpg", ContentType = "image/jpeg", Length = 100, Content = new MemoryStream(new byte[10]) },
            null));
        await AssertForbiddenOrNotFoundAsync(() => s.Tenants.GetIdCardSignedUrlsAsync(w.TenantBId));
        Assert.Empty(storage.SignedUrlCalls);
    }

    // =========================================================================
    // TC-SEC-03 (AC-03, BR-14, NFR-06): Manager A bị chặn thao tác Hợp đồng & PDF Dãy B
    // =========================================================================
    [Fact]
    public async Task TC_SEC_03_ManagerA_BlockedFromBuildingB_ContractsPdfRenewTerminateAndExpiring_BR14_NFR06()
    {
        var dbName = nameof(TC_SEC_03_ManagerA_BlockedFromBuildingB_ContractsPdfRenewTerminateAndExpiring_BR14_NFR06);
        var clock = new FakeClock();
        var storage = new RecordingStorageService();
        var config = CreateConfig();
        var w = await SeedDualBuildingWorldAsync(dbName, clock, storage, config);

        var mgrA = ActorContext.Manager(w.ManagerAId, "managera@mbhms.vn", w.BuildingAId);
        await using var s = new ServiceScope(dbName, clock, mgrA, storage, config);

        var list = await s.Contracts.GetContractsAsync(new ContractListQueryDto());
        Assert.Single(list.Items);
        Assert.Equal(w.ContractAId, list.Items.First().Id);

        var expiring = await s.ExpiryReminders.GetExpiringContractsAsync(30);
        Assert.Single(expiring);
        Assert.Equal(w.ContractAId, expiring[0].ContractId);

        await AssertForbiddenOrNotFoundAsync(() => s.Contracts.GetContractByIdAsync(w.ContractBId));
        await AssertForbiddenOrNotFoundAsync(() => s.Contracts.GetContractPdfSignedUrlAsync(w.ContractBId));
        await AssertForbiddenOrNotFoundAsync(() => s.Contracts.UploadContractPdfAsync(w.ContractBId, new ContractPdfUploadItem
        {
            FileName = "x.pdf",
            ContentType = "application/pdf",
            Length = 100,
            Content = new MemoryStream(Encoding.ASCII.GetBytes("%PDF-1.4"))
        }));
        await AssertForbiddenOrNotFoundAsync(() => s.Contracts.RenewContractAsync(w.ContractBId, new RenewContractRequestDto
        {
            NewStartDate = new DateOnly(2027, 2, 11),
            NewEndDate = new DateOnly(2028, 2, 10),
            NewMonthlyRent = 2800000m,
            NewDepositAmount = 2800000m
        }));
        await AssertForbiddenOrNotFoundAsync(() => s.Contracts.TerminateContractAsync(w.ContractBId, new TerminateContractRequestDto
        {
            NoticeDate = new DateOnly(2027, 1, 20),
            ActualEndDate = new DateOnly(2027, 2, 1),
            TerminationReason = "Trái quyền",
            NextRoomStatus = "EMPTY"
        }));
    }

    // =========================================================================
    // TC-SEC-04 (AC-03, BR-14, NFR-09): Manager A bị chặn Điện Phòng B & Lô Sync trộn lẫn Dãy A + B chặn 403 nguyên tử
    // =========================================================================
    [Fact]
    public async Task TC_SEC_04_ManagerA_BlockedFromBuildingB_ElectricityAndMixedOfflineSyncBatch_BR14_NFR09()
    {
        var dbName = nameof(TC_SEC_04_ManagerA_BlockedFromBuildingB_ElectricityAndMixedOfflineSyncBatch_BR14_NFR09);
        var clock = new FakeClock();
        var storage = new RecordingStorageService();
        var config = CreateConfig();
        var w = await SeedDualBuildingWorldAsync(dbName, clock, storage, config);

        var mgrA = ActorContext.Manager(w.ManagerAId, "managera@mbhms.vn", w.BuildingAId);
        await using var s = new ServiceScope(dbName, clock, mgrA, storage, config);

        await Assert.ThrowsAsync<ForbiddenAccessException>(() =>
            s.Electricity.GetBuildingReadingsAsync(new ElectricityReadingsQueryDto { BuildingId = w.BuildingBId, BillingMonth = "2027-01" }));
        await AssertForbiddenOrNotFoundAsync(() =>
            s.Electricity.UpsertReadingAsync(new UpsertElectricityReadingRequestDto { RoomId = w.RoomB101Id, BillingMonth = "2027-01", NewIndex = 500 }));
        await AssertForbiddenOrNotFoundAsync(() =>
            s.Electricity.GetRoomElectricityHistoryAsync(w.RoomB101Id, 12));
        await AssertForbiddenOrNotFoundAsync(() =>
            s.Electricity.GetMeterPhotoSignedUrlAsync(w.ReadingBId));

        // Lô Offline trộn lẫn 1 phòng Dãy A + 1 phòng Dãy B phải chặn 403 toàn lô, không ghi sót bản ghi nào
        await Assert.ThrowsAsync<ForbiddenAccessException>(() =>
            s.Electricity.SyncBatchAsync(new SyncElectricityReadingsBatchRequestDto
            {
                Readings =
                [
                    new SyncElectricityReadingItemDto { ClientSyncId = Guid.CreateVersion7(), RoomId = w.RoomA101Id, BillingMonth = "2027-01", NewIndex = 250, RecordedAt = clock.NowOffset },
                    new SyncElectricityReadingItemDto { ClientSyncId = Guid.CreateVersion7(), RoomId = w.RoomB101Id, BillingMonth = "2027-01", NewIndex = 510, RecordedAt = clock.NowOffset }
                ]
            }));

        var janCount = await s.Db.ElectricityReadings.IgnoreQueryFilters().CountAsync(r => r.BillingMonth == "2027-01");
        Assert.Equal(0, janCount);
    }

    // =========================================================================
    // TC-SEC-05 (AC-03, BR-14): Manager A bị chặn Hóa đơn Dãy B; send-batch không buildingId chỉ gửi Dãy A
    // =========================================================================
    [Fact]
    public async Task TC_SEC_05_ManagerA_BlockedFromBuildingB_InvoicesExtraFeesSendQrCashPdf_BR14()
    {
        var dbName = nameof(TC_SEC_05_ManagerA_BlockedFromBuildingB_InvoicesExtraFeesSendQrCashPdf_BR14);
        var clock = new FakeClock();
        var storage = new RecordingStorageService();
        var config = CreateConfig();
        var w = await SeedDualBuildingWorldAsync(dbName, clock, storage, config);

        var mgrA = ActorContext.Manager(w.ManagerAId, "managera@mbhms.vn", w.BuildingAId);
        await using var s = new ServiceScope(dbName, clock, mgrA, storage, config);

        // DEF-001 Verified: GetInvoicesAsync với BuildingBId ném tường minh 403 Forbidden (đồng nhất toàn hệ thống BR-14)
        await Assert.ThrowsAsync<ForbiddenAccessException>(() =>
            s.Invoices.GetInvoicesAsync(new InvoiceListFilterDto { BuildingId = w.BuildingBId }));

        // Không truyền BuildingId -> chỉ trả các hóa đơn thuộc Dãy A (0 rò rỉ Dãy B)
        var scopedInvoices = await s.Invoices.GetInvoicesAsync(new InvoiceListFilterDto());
        Assert.NotEmpty(scopedInvoices.Invoices.Items);
        Assert.All(scopedInvoices.Invoices.Items, inv => Assert.Equal(w.BuildingAId, inv.BuildingId));
        await AssertForbiddenOrNotFoundAsync(() => s.Invoices.GetInvoiceByIdAsync(w.InvoiceBDraftId));
        await AssertForbiddenOrNotFoundAsync(() => s.Invoices.AddExtraFeeAsync(w.InvoiceBDraftId, new UpsertInvoiceExtraFeeRequestDto { FeeName = "Phí lạ", Amount = 10000m }));
        await AssertForbiddenOrNotFoundAsync(() => s.Invoices.SendInvoiceAsync(w.InvoiceBDraftId));
        await Assert.ThrowsAsync<ForbiddenAccessException>(() => s.Invoices.SendInvoicesBatchAsync(new SendInvoicesBatchRequestDto { BillingMonth = "2027-01", BuildingId = w.BuildingBId }));
        await AssertForbiddenOrNotFoundAsync(() => s.Invoices.GetInvoiceQrAsync(w.InvoiceBOverdueId));
        await AssertForbiddenOrNotFoundAsync(() => s.Invoices.MarkCashPaidAsync(w.InvoiceBOverdueId, new MarkCashPaidRequestDto { Note = "Thu trái quyền" }));
        await AssertForbiddenOrNotFoundAsync(() => s.InvoicePdf.GenerateInvoicePdfAsync(w.InvoiceBOverdueId));
        await Assert.ThrowsAsync<ForbiddenAccessException>(() => s.Overdue.GetOverdueInvoicesAsync(w.BuildingBId));

        // SendBatch bỏ trống buildingId -> chỉ phát hành hóa đơn Dãy A, Dãy B giữ nguyên DRAFT
        var batch = await s.Invoices.SendInvoicesBatchAsync(new SendInvoicesBatchRequestDto { BillingMonth = "2027-01" });
        Assert.Equal(1, batch.SentCount);

        var invBInDb = await s.Db.Invoices.IgnoreQueryFilters().FirstAsync(i => i.Id == w.InvoiceBDraftId);
        Assert.Equal(InvoiceStatus.Draft, invBInDb.Status);
    }

    // =========================================================================
    // TC-SEC-06 (AC-03, BR-14): Manager A bị chặn Ticket & Báo cáo Công nợ Dãy B
    // =========================================================================
    [Fact]
    public async Task TC_SEC_06_ManagerA_BlockedFromBuildingB_TicketsAndOverdueDebtsReport_BR14()
    {
        var dbName = nameof(TC_SEC_06_ManagerA_BlockedFromBuildingB_TicketsAndOverdueDebtsReport_BR14);
        var clock = new FakeClock();
        var storage = new RecordingStorageService();
        var config = CreateConfig();
        var w = await SeedDualBuildingWorldAsync(dbName, clock, storage, config);

        var mgrA = ActorContext.Manager(w.ManagerAId, "managera@mbhms.vn", w.BuildingAId);
        await using var s = new ServiceScope(dbName, clock, mgrA, storage, config);

        var tickets = await s.Tickets.GetTicketsAsync(new TicketListQueryDto());
        Assert.Single(tickets.Items);
        Assert.Equal(w.TicketAId, tickets.Items.First().Id);

        await Assert.ThrowsAsync<ForbiddenAccessException>(() => s.Tickets.GetTicketsAsync(new TicketListQueryDto { BuildingId = w.BuildingBId }));
        await AssertForbiddenOrNotFoundAsync(() => s.Tickets.GetTicketByIdAsync(w.TicketBId));
        await AssertForbiddenOrNotFoundAsync(() => s.Tickets.UpdateTicketStatusAsync(w.TicketBId, new UpdateTicketStatusRequestDto { Status = "IN_PROGRESS" }));
        await AssertForbiddenOrNotFoundAsync(() => s.Tickets.AddCommentAsync(w.TicketBId, new CreateTicketCommentRequestDto { Content = "Bình luận trái quyền" }));

        await Assert.ThrowsAsync<ForbiddenAccessException>(() => s.Reports.GetOverdueDebtsReportAsync(w.BuildingBId));
        var scopedDebts = await s.Reports.GetOverdueDebtsReportAsync(null);
        Assert.Empty(scopedDebts.Items); // Dãy A chưa có hóa đơn OVERDUE, Dãy B bị ẩn hoàn toàn
    }

    // =========================================================================
    // TC-SEC-07 (NFR-05, NOTE-07): Khóa cứng toàn bộ OwnerOnly / TenantOnly ở Service & WebApi Controller Reflection
    // =========================================================================
    [Fact]
    public async Task TC_SEC_07_OwnerOnlyAndTenantOnlyPolicies_EnforcedAtServiceAndWebApiControllerReflection_NFR05()
    {
        var dbName = nameof(TC_SEC_07_OwnerOnlyAndTenantOnlyPolicies_EnforcedAtServiceAndWebApiControllerReflection_NFR05);
        var clock = new FakeClock();
        var storage = new RecordingStorageService();
        var config = CreateConfig();
        var w = await SeedDualBuildingWorldAsync(dbName, clock, storage, config);

        // 1. Kiểm chứng Reflection trên WebApi Controllers đảm bảo Policy khóa cứng tại tầng HTTP
        var ownerOnlyEndpoints = new (Type Controller, string Action)[]
        {
            (typeof(BuildingsController), nameof(BuildingsController.CreateBuilding)),
            (typeof(BuildingsController), nameof(BuildingsController.UpdateBuilding)),
            (typeof(BuildingsController), nameof(BuildingsController.DeleteBuilding)),
            (typeof(UsersController), nameof(UsersController.GetManagers)),
            (typeof(UsersController), nameof(UsersController.CreateManager)),
            (typeof(UsersController), nameof(UsersController.UpdateManager)),
            (typeof(UsersController), nameof(UsersController.UpdateManagerBuildings)),
            (typeof(UtilityPricesController), nameof(UtilityPricesController.UpdatePrices)),
            (typeof(ContractsController), nameof(ContractsController.RunExpiryReminders)),
            (typeof(InvoicesController), nameof(InvoicesController.GenerateMonthlyInvoices)),
            (typeof(InvoicesController), nameof(InvoicesController.RunOverdueCheck)),
            (typeof(NotificationsController), nameof(NotificationsController.BroadcastToBuilding)),
            (typeof(DashboardController), nameof(DashboardController.GetSummary)),
            (typeof(ReportsController), nameof(ReportsController.GetRevenueReport)),
            (typeof(ReportsController), nameof(ReportsController.GetOccupancyReport)),
            (typeof(ReportsController), nameof(ReportsController.ExportReportExcel))
        };

        foreach (var (controller, actionName) in ownerOnlyEndpoints)
        {
            var method = controller.GetMethod(actionName);
            Assert.NotNull(method);
            var attrs = method!.GetCustomAttributes<AuthorizeAttribute>(true)
                .Concat(controller.GetCustomAttributes<AuthorizeAttribute>(true));
            Assert.Contains(attrs, a => string.Equals(a.Policy, "OwnerOnly", StringComparison.Ordinal));
        }

        foreach (var actionName in new[] { nameof(TicketsController.CreateTicket), nameof(TicketsController.RateTicket) })
        {
            var method = typeof(TicketsController).GetMethod(actionName);
            Assert.NotNull(method);
            var attrs = method!.GetCustomAttributes<AuthorizeAttribute>(true);
            Assert.Contains(attrs, a => string.Equals(a.Policy, "TenantOnly", StringComparison.Ordinal));
        }

        // 2. Kiểm chứng Runtime Service Layer chặn 403 cả Manager lẫn Tenant trên dịch vụ OwnerOnly
        foreach (var actor in new[]
        {
            ActorContext.Manager(w.ManagerAId, "managera@mbhms.vn", w.BuildingAId),
            ActorContext.Tenant(w.TenantAUserId, "tenanta@sv.vn")
        })
        {
            await using var s = new ServiceScope(dbName, clock, actor, storage, config);
            await Assert.ThrowsAsync<ForbiddenAccessException>(() => s.UtilityPrices.UpdatePricesAsync(new UpdateUtilityPricesRequestDto
            {
                ElectricityUnitPrice = 5000m,
                WaterUnitPricePerPerson = 100000m,
                InternetUnitPricePerPerson = 50000m,
                WasteUnitPricePerRoom = 20000m,
                ParkingUnitPricePerVehicle = 100000m
            }));
            await Assert.ThrowsAsync<ForbiddenAccessException>(() => s.Invoices.GenerateMonthlyInvoicesAsync(new GenerateMonthlyInvoicesRequestDto { BillingMonth = "2027-01" }));
            await Assert.ThrowsAsync<ForbiddenAccessException>(() => s.Dashboard.GetSummaryAsync(new DashboardSummaryQueryDto()));
            await Assert.ThrowsAsync<ForbiddenAccessException>(() => s.Reports.GetRevenueReportAsync(new RevenueReportQueryDto()));
            await Assert.ThrowsAsync<ForbiddenAccessException>(() => s.Reports.GetOccupancyReportAsync(new OccupancyReportQueryDto()));
            await Assert.ThrowsAsync<ForbiddenAccessException>(() => s.Reports.ExportReportExcelAsync(new ExportReportExcelQueryDto { ReportType = "revenue" }));
            await Assert.ThrowsAsync<ForbiddenAccessException>(() => s.Notifications.BroadcastToBuildingAsync(new BroadcastBuildingNotificationRequestDto
            {
                BuildingId = w.BuildingAId,
                Title = "Thử leo thang",
                Content = "Không hợp lệ"
            }));
        }
    }

    // =========================================================================
    // TC-SEC-08 (FR-14, FR-20, FR-27, FR-30, FR-36, NFR-05): Chống IDOR chéo giữa Tenant A & Tenant B + ẩn DRAFT
    // =========================================================================
    [Fact]
    public async Task TC_SEC_08_TenantCrossAccountIdor_AndDraftInvoiceIsolation_EnforcedAcrossAllModules_NFR05()
    {
        var dbName = nameof(TC_SEC_08_TenantCrossAccountIdor_AndDraftInvoiceIsolation_EnforcedAcrossAllModules_NFR05);
        var clock = new FakeClock();
        var storage = new RecordingStorageService();
        var config = CreateConfig();
        var w = await SeedDualBuildingWorldAsync(dbName, clock, storage, config);

        var tenantA = ActorContext.Tenant(w.TenantAUserId, "tenanta@sv.vn");
        await using var s = new ServiceScope(dbName, clock, tenantA, storage, config);

        // Tenant A không thấy hóa đơn DRAFT của chính mình (FR-27)
        var myInvoices = await s.Invoices.GetInvoicesAsync(new InvoiceListFilterDto());
        Assert.Single(myInvoices.Invoices.Items);
        Assert.Equal(w.InvoiceASentId, myInvoices.Invoices.Items.First().Id);
        await AssertForbiddenOrNotFoundAsync(() => s.Invoices.GetInvoiceByIdAsync(w.InvoiceADraftId));
        await AssertForbiddenOrNotFoundAsync(() => s.Invoices.GetInvoiceQrAsync(w.InvoiceADraftId));
        await AssertForbiddenOrNotFoundAsync(() => s.InvoicePdf.GenerateInvoicePdfAsync(w.InvoiceADraftId));

        // Tenant A bị chặn hoàn toàn mọi ID thuộc Tenant B (IDOR)
        await AssertForbiddenOrNotFoundAsync(() => s.Contracts.GetContractByIdAsync(w.ContractBId));
        await AssertForbiddenOrNotFoundAsync(() => s.Contracts.GetContractPdfSignedUrlAsync(w.ContractBId));
        await AssertForbiddenOrNotFoundAsync(() => s.Invoices.GetInvoiceByIdAsync(w.InvoiceBOverdueId));
        await AssertForbiddenOrNotFoundAsync(() => s.Invoices.GetInvoiceQrAsync(w.InvoiceBOverdueId));
        await AssertForbiddenOrNotFoundAsync(() => s.InvoicePdf.GenerateInvoicePdfAsync(w.InvoiceBOverdueId));
        await AssertForbiddenOrNotFoundAsync(() => s.Tickets.GetTicketByIdAsync(w.TicketBId));
        await AssertForbiddenOrNotFoundAsync(() => s.Tickets.AddCommentAsync(w.TicketBId, new CreateTicketCommentRequestDto { Content = "IDOR comment" }));
        await AssertForbiddenOrNotFoundAsync(() => s.Tickets.RateTicketAsync(w.TicketBId, new RateTicketRequestDto { Rating = 1 }));
        await AssertForbiddenOrNotFoundAsync(() => s.Electricity.GetRoomElectricityHistoryAsync(w.RoomB101Id, 12));
        await AssertForbiddenOrNotFoundAsync(() => s.Notifications.MarkAsReadAsync(w.NotificationBId));
    }

    // =========================================================================
    // TC-SEC-09 (NFR-06, CR-01): Private Bucket Signed URL TTL 900s & SePay Webhook Apikey hằng thời gian
    // =========================================================================
    [Fact]
    public async Task TC_SEC_09_PrivateBucketSignedUrls900s_AndSePayWebhookApiKeyAuth_NFR06_CR01()
    {
        var dbName = nameof(TC_SEC_09_PrivateBucketSignedUrls900s_AndSePayWebhookApiKeyAuth_NFR06_CR01);
        var clock = new FakeClock();
        var storage = new RecordingStorageService();
        var config = CreateConfig();
        var w = await SeedDualBuildingWorldAsync(dbName, clock, storage, config);

        // 1. Toàn bộ tài liệu nhạy cảm cấp Signed URL từ private-documents với TTL đúng 900s (15 phút)
        await using (var s = new ServiceScope(dbName, clock, ActorContext.Owner(w.OwnerId), storage, config))
        {
            var cccd = await s.Tenants.GetIdCardSignedUrlsAsync(w.TenantAId);
            Assert.Equal(900, cccd.ExpiresInSeconds);
            Assert.Contains("private-documents", cccd.FrontSignedUrl);

            var pdf = await s.Contracts.GetContractPdfSignedUrlAsync(w.ContractAId);
            Assert.Equal(900, pdf.ExpiresInSeconds);
            Assert.Contains("private-documents", pdf.SignedPdfUrl);

            var meter = await s.Electricity.GetMeterPhotoSignedUrlAsync(w.ReadingBId);
            Assert.Equal(900, meter.ExpiresInSeconds);
            Assert.Contains("private-documents", meter.SignedPhotoUrl);

            var ticket = await s.Tickets.GetTicketByIdAsync(w.TicketAId);
            var img = Assert.Single(ticket.Images);
            Assert.Contains("private-documents", img.SignedUrl);
            Assert.Contains("ttl=900", img.SignedUrl);
        }

        Assert.All(storage.SignedUrlCalls, call =>
        {
            Assert.Equal("private-documents", call.Bucket);
            Assert.Equal(BusinessRulesConstants.DefaultSignedUrlExpirySeconds, call.Ttl);
        });

        // 2. SePay Webhook từ chối mọi Apikey rỗng, sai tiền tố, sai khóa hoặc cấu hình placeholder
        await using (var s = new ServiceScope(dbName, clock, ActorContext.Owner(w.OwnerId), storage, config))
        {
            Assert.False(s.SePayWebhook.VerifyWebhookApiKey(null));
            Assert.False(s.SePayWebhook.VerifyWebhookApiKey(""));
            Assert.False(s.SePayWebhook.VerifyWebhookApiKey($"Bearer {ValidSePaySecret}"));
            Assert.False(s.SePayWebhook.VerifyWebhookApiKey("Apikey wrong_key"));
            Assert.True(s.SePayWebhook.VerifyWebhookApiKey($"Apikey {ValidSePaySecret}"));
        }

        var placeholderConfig = CreateConfig("YOUR_SEPAY_WEBHOOK_SECRET");
        await using (var sPlaceholder = new ServiceScope(dbName, clock, ActorContext.Owner(w.OwnerId), storage, placeholderConfig))
        {
            Assert.False(sPlaceholder.SePayWebhook.VerifyWebhookApiKey("Apikey YOUR_SEPAY_WEBHOOK_SECRET"));
        }
    }

    // =========================================================================
    // TC-SEC-10 (NFR-04, NFR-05): Chống XSS trên Email Templates & BCrypt WorkFactor >= 11
    // =========================================================================
    [Fact]
    public void TC_SEC_10_EmailTemplatesHtmlEncodeXssPayloads_AndBcryptWorkFactorAtLeast11_NFR04_NFR05()
    {
        const string xssPayload = "<script>alert('xss')</script><img src=x onerror=alert(1)>";

        var (_, ticketHtml) = EmailTemplateBuilder.BuildTicketUpdatedEmail(
            recipientName: "Nguyễn Văn A",
            ticketCode: "TK-202701-009",
            title: xssPayload,
            roomNumber: "A101",
            buildingName: "Dãy A",
            statusLabel: "Đang xử lý",
            actionUrl: "https://mbhms.vercel.app/my-tickets");

        Assert.DoesNotContain("<script>", ticketHtml, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("onerror=alert(1)>", ticketHtml, StringComparison.OrdinalIgnoreCase);
        Assert.Contains("&lt;script&gt;", ticketHtml);

        var (_, broadcastHtml) = EmailTemplateBuilder.BuildBuildingBroadcastEmail(
            recipientName: "Nguyễn Văn A",
            buildingName: "Dãy A",
            title: xssPayload,
            content: $"Nội dung {xssPayload}",
            senderName: "Chị Lan",
            sentAt: new DateTimeOffset(2027, 1, 27, 10, 0, 0, TimeSpan.FromHours(7)),
            actionUrl: "https://mbhms.vercel.app/portal");

        Assert.DoesNotContain("<script>", broadcastHtml, StringComparison.OrdinalIgnoreCase);
        Assert.Contains("&lt;script&gt;", broadcastHtml);

        // Xác minh BCrypt WorkFactor >= 11 & muối ngẫu nhiên khác nhau (NFR-04, NOTE-04)
        var hasher = new BcryptPasswordHasher();
        var hash1 = hasher.Hash("StrongPass@2027!");
        var hash2 = hasher.Hash("StrongPass@2027!");
        Assert.NotEqual(hash1, hash2);
        Assert.StartsWith("$2a$11$", hash1);
        Assert.True(hasher.Verify("StrongPass@2027!", hash1));
        Assert.False(hasher.Verify("WrongPass", hash1));
    }

    // =========================================================================
    // TC-ELEC-06 (FR-18, NFR-09, AC-06): Đồng bộ nhiều tháng nối tiếp trong 1 lô Offline + Idempotency
    // =========================================================================
    [Fact]
    public async Task TC_ELEC_06_OfflineSync_MultiMonthSequentialQueue_InheritsOldIndexAndEnforcesIdempotency_NFR09()
    {
        var dbName = nameof(TC_ELEC_06_OfflineSync_MultiMonthSequentialQueue_InheritsOldIndexAndEnforcesIdempotency_NFR09);
        var clock = new FakeClock { Current = new DateTimeOffset(2027, 2, 27, 16, 0, 0, TimeSpan.FromHours(7)) };
        var storage = new RecordingStorageService();
        var config = CreateConfig();
        var w = await SeedDualBuildingWorldAsync(dbName, clock, storage, config);

        var mgrA = ActorContext.Manager(w.ManagerAId, "managera@mbhms.vn", w.BuildingAId);
        await using var s = new ServiceScope(dbName, clock, mgrA, storage, config);

        // Phòng A103 đã có 2026-12 (NewIndex = 550); đồng bộ 1 lô Offline chứa 2 tháng nối tiếp 2027-01 và 2027-02
        var syncJan = Guid.CreateVersion7();
        var syncFeb = Guid.CreateVersion7();
        var batch = new SyncElectricityReadingsBatchRequestDto
        {
            Readings =
            [
                new SyncElectricityReadingItemDto { ClientSyncId = syncFeb, RoomId = w.RoomA103Id, BillingMonth = "2027-02", NewIndex = 670, RecordedAt = clock.NowOffset },
                new SyncElectricityReadingItemDto { ClientSyncId = syncJan, RoomId = w.RoomA103Id, BillingMonth = "2027-01", NewIndex = 610, RecordedAt = clock.NowOffset.AddMonths(-1) }
            ]
        };

        var res1 = await s.Electricity.SyncBatchAsync(batch);
        Assert.Equal(2, res1.SyncedCount);
        Assert.Empty(res1.FailedItems);

        var jan = await s.Db.ElectricityReadings.FirstAsync(r => r.RoomId == w.RoomA103Id && r.BillingMonth == "2027-01");
        var feb = await s.Db.ElectricityReadings.FirstAsync(r => r.RoomId == w.RoomA103Id && r.BillingMonth == "2027-02");
        Assert.Equal(550, jan.OldIndex);
        Assert.Equal(60, jan.UsageKwh);
        Assert.Equal(610, feb.OldIndex);
        Assert.Equal(60, feb.UsageKwh);

        // Gửi lặp lại chính lô cũ -> Idempotent tuyệt đối
        var res2 = await s.Electricity.SyncBatchAsync(batch);
        Assert.Equal(0, res2.SyncedCount);
        Assert.Contains(syncJan, res2.AlreadySyncedIds);
        Assert.Contains(syncFeb, res2.AlreadySyncedIds);
    }

    // =========================================================================
    // TC-ELEC-07 (FR-17, FR-18, NFR-09, AC-06): Cô lập lỗi từng dòng trong lô Offline & gom cảnh báo > 200%
    // =========================================================================
    [Fact]
    public async Task TC_ELEC_07_OfflineSync_PartialFailureIsolation_SavesValidAndReportsInvalidWithAbnormalAlerts_NFR09()
    {
        var dbName = nameof(TC_ELEC_07_OfflineSync_PartialFailureIsolation_SavesValidAndReportsInvalidWithAbnormalAlerts_NFR09);
        var clock = new FakeClock();
        var storage = new RecordingStorageService();
        var config = CreateConfig();
        var w = await SeedDualBuildingWorldAsync(dbName, clock, storage, config);

        var mgrA = ActorContext.Manager(w.ManagerAId, "managera@mbhms.vn", w.BuildingAId);
        await using var s = new ServiceScope(dbName, clock, mgrA, storage, config);

        // A101 (TB=50, Old=200): nhập 260 (60 kWh -> bình thường)
        // A102 (TB=40, Old=380): nhập 470 (90 kWh > 200% TB 40 -> bất thường FR-17)
        // A103 (Old=550): nhập 500 (< OldIndex -> lỗi BR-01)
        var idNormal = Guid.CreateVersion7();
        var idAbnormal = Guid.CreateVersion7();
        var idInvalid = Guid.CreateVersion7();

        var res = await s.Electricity.SyncBatchAsync(new SyncElectricityReadingsBatchRequestDto
        {
            Readings =
            [
                new SyncElectricityReadingItemDto { ClientSyncId = idNormal, RoomId = w.RoomA101Id, BillingMonth = "2027-01", NewIndex = 260, RecordedAt = clock.NowOffset },
                new SyncElectricityReadingItemDto { ClientSyncId = idAbnormal, RoomId = w.RoomA102Id, BillingMonth = "2027-01", NewIndex = 470, RecordedAt = clock.NowOffset },
                new SyncElectricityReadingItemDto { ClientSyncId = idInvalid, RoomId = w.RoomA103Id, BillingMonth = "2027-01", NewIndex = 500, RecordedAt = clock.NowOffset }
            ]
        });

        Assert.Equal(2, res.SyncedCount);
        Assert.Contains(idNormal, res.SyncedIds);
        Assert.Contains(idAbnormal, res.SyncedIds);
        var alert = Assert.Single(res.AbnormalAlerts);
        Assert.Equal("A102", alert.RoomNumber);
        var failed = Assert.Single(res.FailedItems);
        Assert.Equal(idInvalid, failed.ClientSyncId);
    }

    // =========================================================================
    // Offline Guard 1: Chặn lô vượt quá 100 bản ghi/lần đồng bộ
    // =========================================================================
    [Fact]
    public async Task OfflineSync_ExceedingMaxBatchSize100_RejectedWithValidationError_NFR09()
    {
        var dbName = nameof(OfflineSync_ExceedingMaxBatchSize100_RejectedWithValidationError_NFR09);
        var clock = new FakeClock();
        var storage = new RecordingStorageService();
        var config = CreateConfig();
        var w = await SeedDualBuildingWorldAsync(dbName, clock, storage, config);

        var mgrA = ActorContext.Manager(w.ManagerAId, "managera@mbhms.vn", w.BuildingAId);
        await using var s = new ServiceScope(dbName, clock, mgrA, storage, config);

        var oversized = Enumerable.Range(0, 101).Select(_ => new SyncElectricityReadingItemDto
        {
            ClientSyncId = Guid.CreateVersion7(),
            RoomId = w.RoomA101Id,
            BillingMonth = "2027-01",
            NewIndex = 250,
            RecordedAt = clock.NowOffset
        }).ToList();

        await Assert.ThrowsAsync<ValidationException>(() =>
            s.Electricity.SyncBatchAsync(new SyncElectricityReadingsBatchRequestDto { Readings = oversized }));
    }

    // =========================================================================
    // Offline Guard 2: Phòng đã phát hành hóa đơn (SENT) bị từ chối trong FailedItems, không ảnh hưởng phòng khác
    // =========================================================================
    [Fact]
    public async Task OfflineSync_RoomWithPublishedInvoice_ReportedInFailedItemsWithoutCorruptingOtherRooms_NFR09()
    {
        var dbName = nameof(OfflineSync_RoomWithPublishedInvoice_ReportedInFailedItemsWithoutCorruptingOtherRooms_NFR09);
        var clock = new FakeClock();
        var storage = new RecordingStorageService();
        var config = CreateConfig();
        var w = await SeedDualBuildingWorldAsync(dbName, clock, storage, config);

        var mgrA = ActorContext.Manager(w.ManagerAId, "managera@mbhms.vn", w.BuildingAId);
        await using var s = new ServiceScope(dbName, clock, mgrA, storage, config);

        // A101 đã có hóa đơn 2026-12 trạng thái SENT (khóa sửa chỉ số điện kỳ 2026-12); A102 nhập 2027-01 hợp lệ
        var idLocked = Guid.CreateVersion7();
        var idValid = Guid.CreateVersion7();

        var res = await s.Electricity.SyncBatchAsync(new SyncElectricityReadingsBatchRequestDto
        {
            Readings =
            [
                new SyncElectricityReadingItemDto { ClientSyncId = idLocked, RoomId = w.RoomA101Id, BillingMonth = "2026-12", NewIndex = 220, RecordedAt = clock.NowOffset },
                new SyncElectricityReadingItemDto { ClientSyncId = idValid, RoomId = w.RoomA102Id, BillingMonth = "2027-01", NewIndex = 430, RecordedAt = clock.NowOffset }
            ]
        });

        Assert.Equal(1, res.SyncedCount);
        Assert.Contains(idValid, res.SyncedIds);
        var failed = Assert.Single(res.FailedItems);
        Assert.Equal(idLocked, failed.ClientSyncId);
    }
}
