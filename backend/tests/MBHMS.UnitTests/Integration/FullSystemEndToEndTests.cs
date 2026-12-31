using System.Diagnostics;
using System.IO.Compression;
using System.Net;
using System.Text;
using System.Text.RegularExpressions;
using System.Xml.Linq;
using MBHMS.Application.Common.Interfaces;
using MBHMS.Application.Features.Auth.DTOs;
using MBHMS.Application.Features.Auth.Validators;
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
using MBHMS.Application.Features.Payments.DTOs;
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
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging.Abstractions;
using Xunit;

namespace MBHMS.UnitTests.Integration;

/// <summary>
/// Bộ Kiểm thử End-to-End (E2E) Toàn Hệ thống — Giai đoạn 6 / Ngày 57 (TC-E2E-01 .. TC-E2E-05).
/// Kết nối xuyên suốt cả 3 Sprint (17 dịch vụ + Global Query Filters BR-14 + AuditLog Interceptor NFR-11)
/// nhằm kiểm chứng trực tiếp AC-02 (Golden Path SePay VietQR &amp; Webhook), AC-04, AC-05 và AC-06.
/// </summary>
public class FullSystemEndToEndTests
{
    private const string SePayWebhookSecret = "sp_phase6_e2e_secret_2027_valid";

    private sealed class FakeClock : IDateTimeProvider
    {
        public DateTimeOffset Current { get; set; } = new(2027, 1, 15, 9, 0, 0, TimeSpan.FromHours(7));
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

        public static ActorContext SystemJob() => new();
        public static ActorContext Owner(Guid id, string email = "owner@mbhms.vn") => new()
        {
            UserId = id,
            Email = email,
            Role = UserRole.Owner
        };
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

    private sealed class RecordingEmailService : IEmailService
    {
        public List<(string To, string Subject, string Body)> Sent { get; } = new();

        public Task SendEmailAsync(string to, string subject, string body, bool isHtml = true, CancellationToken cancellationToken = default)
        {
            Sent.Add((to, subject, body));
            return Task.CompletedTask;
        }

        public Task SendEmailWithAttachmentAsync(string to, string subject, string body, byte[] attachmentBytes, string attachmentFileName, CancellationToken cancellationToken = default)
            => SendEmailAsync(to, subject, body, true, cancellationToken);
    }

    private sealed class InMemoryStorageService : IStorageService
    {
        public List<(string Bucket, string Key)> PrivateUploads { get; } = new();
        public List<(string Bucket, string Key)> PublicUploads { get; } = new();

        public Task<string> UploadPublicFileAsync(string bucketName, string fileName, Stream content, string contentType, CancellationToken cancellationToken = default)
        {
            PublicUploads.Add((bucketName, fileName));
            return Task.FromResult($"https://demo.supabase.co/storage/v1/object/public/{bucketName}/{fileName}");
        }

        public Task<string> UploadPrivateFileAsync(string bucketName, string fileName, Stream content, string contentType, CancellationToken cancellationToken = default)
        {
            PrivateUploads.Add((bucketName, fileName));
            return Task.FromResult(fileName);
        }

        public Task<string> GetSignedUrlAsync(string bucketName, string fileName, int expirySeconds = 900, CancellationToken cancellationToken = default)
            => Task.FromResult($"https://demo.supabase.co/storage/v1/object/sign/{bucketName}/{fileName}?ttl={expirySeconds}");

        public Task DeleteFileAsync(string bucketName, string fileName, CancellationToken cancellationToken = default)
            => Task.CompletedTask;
    }

    private sealed class RequestScope : IAsyncDisposable
    {
        public AppDbContext Db { get; }
        public AuthService Auth { get; }
        public UserService Users { get; }
        public BuildingService Buildings { get; }
        public RoomService Rooms { get; }
        public TenantService Tenants { get; }
        public ContractService Contracts { get; }
        public ContractExpiryReminderService ExpiryReminders { get; }
        public UtilityPriceService UtilityPrices { get; }
        public ElectricityReadingService Electricity { get; }
        public InvoiceService Invoices { get; }
        public SePayWebhookService SePayWebhook { get; }
        public InvoiceOverdueService Overdue { get; }
        public InvoicePdfService InvoicePdf { get; }
        public TicketService Tickets { get; }
        public NotificationService Notifications { get; }
        public DashboardService Dashboard { get; }
        public ReportService Reports { get; }

        public RequestScope(
            string dbName,
            FakeClock clock,
            ActorContext actor,
            RecordingEmailService email,
            InMemoryStorageService storage,
            BcryptPasswordHasher hasher,
            IConfiguration config)
        {
            var options = new DbContextOptionsBuilder<AppDbContext>()
                .UseInMemoryDatabase(dbName)
                .Options;

            var auditable = new AuditableEntitySaveChangesInterceptor(clock, actor);
            var auditLog = new AuditLogSaveChangesInterceptor(clock, actor);
            Db = new AppDbContext(options, auditable, actor, auditLog);

            var jwt = new JwtTokenService(config, clock);

            Auth = new AuthService(
                Db, hasher, jwt, clock, email, config,
                new LoginRequestValidator(),
                new ActivateAccountRequestValidator(),
                new ForgotPasswordRequestValidator(),
                new ResetPasswordRequestValidator(),
                NullLogger<AuthService>.Instance);

            Users = new UserService(
                Db, actor, hasher, jwt, clock, email, config,
                new CreateManagerRequestValidator(),
                new UpdateManagerRequestValidator(),
                new ProvisionTenantAccountRequestValidator(),
                new UpdateProfileRequestValidator(),
                new ChangePasswordRequestValidator());

            Buildings = new BuildingService(
                Db,
                new CreateBuildingRequestValidator(),
                new UpdateBuildingRequestValidator());

            Rooms = new RoomService(
                Db, actor, storage, clock, config,
                new CreateRoomRequestValidator(),
                new UpdateRoomRequestValidator(),
                new UpdateRoomStatusRequestValidator());

            Tenants = new TenantService(
                Db, actor, storage, config,
                new CreateTenantRequestValidator(clock),
                new UpdateTenantRequestValidator(clock));

            Contracts = new ContractService(
                Db, actor, storage, config,
                new CreateContractRequestValidator(),
                new RenewContractRequestValidator(),
                new TerminateContractRequestValidator());

            ExpiryReminders = new ContractExpiryReminderService(
                Db, actor, clock, email, config,
                NullLogger<ContractExpiryReminderService>.Instance);

            UtilityPrices = new UtilityPriceService(
                Db, actor, new UpdateUtilityPricesRequestValidator());

            Electricity = new ElectricityReadingService(
                Db, actor, clock, storage, config, UtilityPrices,
                new UpsertElectricityReadingRequestValidator(),
                new SyncElectricityReadingsBatchRequestValidator());

            Invoices = new InvoiceService(
                Db, actor, clock, UtilityPrices, email, config,
                NullLogger<InvoiceService>.Instance,
                new GenerateMonthlyInvoicesRequestValidator(),
                new UpsertInvoiceExtraFeeRequestValidator(),
                new SendInvoicesBatchRequestValidator(),
                new MarkCashPaidRequestValidator());

            SePayWebhook = new SePayWebhookService(
                Db, clock, email, config,
                NullLogger<SePayWebhookService>.Instance);

            Overdue = new InvoiceOverdueService(
                Db, actor, clock, email, config,
                NullLogger<InvoiceOverdueService>.Instance);

            InvoicePdf = new InvoicePdfService(Invoices, clock, config);

            Tickets = new TicketService(
                Db, actor, clock, storage, email, config,
                new CreateTicketRequestValidator(),
                new UpdateTicketStatusRequestValidator(),
                new CreateTicketCommentRequestValidator(),
                new RateTicketRequestValidator());

            Notifications = new NotificationService(
                Db, actor, clock, email, config,
                new BroadcastBuildingNotificationRequestValidator());

            Dashboard = new DashboardService(Db, actor, clock);
            Reports = new ReportService(Db, actor, clock);
        }

        public ValueTask DisposeAsync() => Db.DisposeAsync();
    }

    private static IConfiguration CreateConfig() => new ConfigurationBuilder()
        .AddInMemoryCollection(new Dictionary<string, string?>
        {
            ["Jwt:Secret"] = "mbhms_phase6_full_system_e2e_jwt_secret_at_least_32_bytes!",
            ["Jwt:Issuer"] = "MBHMS.WebApi",
            ["Jwt:Audience"] = "MBHMS.Client",
            ["App:FrontendUrl"] = "https://mbhms.vercel.app",
            ["Frontend:BaseUrl"] = "https://mbhms.vercel.app",
            ["Supabase:Storage:PublicRoomsBucket"] = "public-rooms",
            ["Supabase:Storage:PrivateDocumentsBucket"] = "private-documents",
            ["SePay:BankCode"] = "MBBank",
            ["SePay:BankName"] = "Ngân hàng TMCP Quân Đội (MB Bank)",
            ["SePay:AccountNumber"] = "0909123456888",
            ["SePay:AccountHolder"] = "NGUYEN THI LAN",
            ["SePay:QrTemplate"] = "compact",
            ["SePay:WebhookSecret"] = SePayWebhookSecret
        })
        .Build();

    private static async Task<User> SeedOwnerAsync(
        string dbName,
        FakeClock clock,
        RecordingEmailService email,
        InMemoryStorageService storage,
        BcryptPasswordHasher hasher,
        IConfiguration config)
    {
        var owner = new User
        {
            Id = Guid.CreateVersion7(),
            FullName = "Nguyễn Thị Lan",
            Email = "owner@mbhms.vn",
            PasswordHash = hasher.Hash("Owner@2027!"),
            PhoneNumber = "0909000001",
            Role = UserRole.Owner,
            IsActive = true
        };

        await using var scope = new RequestScope(dbName, clock, ActorContext.SystemJob(), email, storage, hasher, config);
        scope.Db.Users.Add(owner);
        await scope.Db.SaveChangesAsync();
        return owner;
    }

    // =========================================================================
    // TC-E2E-01 (AC-02 Golden Path + CR-01):
    // Owner đăng nhập -> Tạo Dãy A & Manager -> Tạo phòng A101 -> Tạo Khách thuê & kích hoạt TK
    // -> Lập Hợp đồng ACTIVE (OCCUPIED + PDF) -> Manager nhập điện -> Owner sinh hóa đơn + phụ thu + phát hành
    // -> Tenant đọc HĐ/Hóa đơn & lấy SePay VietQR -> SePay Webhook tự động gạch nợ PAID + AuditLogs + Biên lai
    // =========================================================================
    [Fact]
    public async Task TC_E2E_01_GoldenPath_OwnerToRoomContractElectricityInvoiceSePayWebhookPaid()
    {
        var dbName = nameof(TC_E2E_01_GoldenPath_OwnerToRoomContractElectricityInvoiceSePayWebhookPaid);
        var clock = new FakeClock { Current = new DateTimeOffset(2027, 1, 15, 9, 0, 0, TimeSpan.FromHours(7)) };
        var email = new RecordingEmailService();
        var storage = new InMemoryStorageService();
        var hasher = new BcryptPasswordHasher();
        var config = CreateConfig();

        var owner = await SeedOwnerAsync(dbName, clock, email, storage, hasher, config);

        // 1. Owner đăng nhập xác thực BCrypt + JWT (FR-45, NFR-04)
        Guid buildingAId;
        Guid managerId;
        Guid roomA101Id;
        await using (var s = new RequestScope(dbName, clock, ActorContext.Owner(owner.Id), email, storage, hasher, config))
        {
            var login = await s.Auth.LoginAsync(new LoginRequestDto
            {
                Email = owner.Email,
                Password = "Owner@2027!",
                RememberMe = true
            });
            Assert.Equal("OWNER", login.Response.User.Role);
            Assert.False(string.IsNullOrWhiteSpace(login.Response.AccessToken));

            // 2. Tạo Dãy A (FR-01)
            var building = await s.Buildings.CreateBuildingAsync(owner.Id, new CreateBuildingRequestDto
            {
                Name = "Dãy A - Lan Anh",
                Address = "12 Đường 6, Làng ĐHQG Thủ Đức",
                TotalRooms = 20
            });
            buildingAId = building.Id;

            // 3. Tạo Manager & phân công Dãy A (FR-47, BR-14)
            var manager = await s.Users.CreateManagerAsync(owner.Id, new CreateManagerRequestDto
            {
                FullName = "Trần Quốc Bảo",
                Email = "managerA@mbhms.vn",
                PhoneNumber = "0912345678",
                InitialPassword = "Manager@2027!",
                BuildingIds = new[] { buildingAId }
            });
            managerId = manager.Id;

            // 4. Tạo phòng Đơn tự sinh mã A101, giá 2.500.000đ (FR-02, FR-03, BR-10)
            var room = await s.Rooms.CreateRoomAsync(new CreateRoomRequestDto
            {
                BuildingId = buildingAId,
                Floor = 1,
                RoomType = "SINGLE",
                AreaSquareMeters = 20,
                BasePrice = 2500000m,
                MaxOccupants = 1,
                Status = "EMPTY"
            });
            Assert.Equal("A101", room.RoomNumber);
            Assert.Equal("EMPTY", room.Status);
            roomA101Id = room.Id;
        }

        // 5. Manager A đăng nhập, tạo hồ sơ Khách thuê (BR-13), lập HĐ ACTIVE (FR-08, FR-12), tải PDF & cấp TK kích hoạt
        Guid tenantUserId;
        Guid contractId;
        await using (var s = new RequestScope(dbName, clock, ActorContext.Manager(managerId, "managerA@mbhms.vn", buildingAId), email, storage, hasher, config))
        {
            var mgrLogin = await s.Auth.LoginAsync(new LoginRequestDto
            {
                Email = "managerA@mbhms.vn",
                Password = "Manager@2027!",
                RememberMe = false
            });
            Assert.Contains(buildingAId, mgrLogin.Response.User.BuildingIds);

            var tenant = await s.Tenants.CreateTenantAsync(new CreateTenantRequestDto
            {
                FullName = "Nguyễn Văn Minh",
                IdentityNumber = "079204001122",
                PhoneNumber = "0988112233",
                Email = "minh.a101@sv.vn"
            });

            var contract = await s.Contracts.CreateContractAsync(new CreateContractRequestDto
            {
                RoomId = roomA101Id,
                RepresentativeTenantId = tenant.Id,
                StartDate = new DateOnly(2027, 1, 1),
                EndDate = new DateOnly(2027, 12, 31),
                MonthlyRent = 2500000m,
                DepositAmount = 2500000m,
                VehicleCount = 1,
                ActivateImmediately = true
            });
            contractId = contract.Id;
            Assert.Equal("ACTIVE", contract.Status);
            Assert.Equal("OCCUPIED", contract.Room.RoomStatus);

            await s.Contracts.UploadContractPdfAsync(contractId, new ContractPdfUploadItem
            {
                FileName = "hd-a101.pdf",
                ContentType = "application/pdf",
                Length = 20480,
                Content = new MemoryStream(Encoding.ASCII.GetBytes("%PDF-1.4 sample contract"))
            });

            var provisioned = await s.Users.ProvisionTenantAccountAsync(new ProvisionTenantAccountRequestDto
            {
                TenantId = tenant.Id,
                Email = "minh.a101@sv.vn"
            });
            Assert.True(provisioned.ActivationEmailSent);
            tenantUserId = provisioned.UserId;

            // Kích hoạt tài khoản khách thuê từ email gửi ra (FR-44)
            var actEmail = Assert.Single(email.Sent, e => e.To == "minh.a101@sv.vn");
            var match = Regex.Match(actEmail.Body, @"token=([^""&<\s]+)");
            Assert.True(match.Success);
            var rawToken = Uri.UnescapeDataString(WebUtility.HtmlDecode(match.Groups[1].Value));

            await s.Auth.ActivateAccountAsync(new ActivateAccountRequestDto
            {
                ActivationToken = rawToken,
                NewPassword = "Tenant@2027!",
                ConfirmPassword = "Tenant@2027!"
            });

            // 6. Ngày 27/01 Manager A nhập chỉ số điện 0 -> 100 kWh (FR-15, FR-16, BR-01)
            clock.Current = new DateTimeOffset(2027, 1, 27, 15, 30, 0, TimeSpan.FromHours(7));
            var reading = await s.Electricity.UpsertReadingAsync(new UpsertElectricityReadingRequestDto
            {
                RoomId = roomA101Id,
                BillingMonth = "2027-01",
                NewIndex = 100
            });
            Assert.Equal(100, reading.UsageKwh);
            Assert.Equal(350000m, reading.EstimatedAmount);
        }

        // 7. Ngày 28/01 Owner sinh hóa đơn tháng, thêm phụ thu +50.000đ, phát hành (FR-21..FR-24)
        clock.Current = new DateTimeOffset(2027, 1, 28, 0, 5, 0, TimeSpan.FromHours(7));
        Guid invoiceId;
        string invoiceCode;
        await using (var s = new RequestScope(dbName, clock, ActorContext.Owner(owner.Id), email, storage, hasher, config))
        {
            var gen = await s.Invoices.GenerateMonthlyInvoicesAsync(new GenerateMonthlyInvoicesRequestDto
            {
                BillingMonth = "2027-01",
                BuildingId = buildingAId
            });
            Assert.Equal(1, gen.GeneratedCount);

            var inv = await s.Db.Invoices.IgnoreQueryFilters().SingleAsync();
            invoiceId = inv.Id;
            invoiceCode = inv.InvoiceCode;
            // 2.500.000 + 350.000 + 100.000 + 50.000 + 20.000 + 100.000 = 3.120.000đ
            Assert.Equal(3120000m, inv.TotalAmount);
            Assert.Equal(InvoiceStatus.Draft, inv.Status);
            Assert.Equal(new DateOnly(2027, 2, 5), inv.DueDate);

            var withFee = await s.Invoices.AddExtraFeeAsync(invoiceId, new UpsertInvoiceExtraFeeRequestDto
            {
                FeeName = "Làm thêm chìa khóa cổng",
                Amount = 50000m
            });
            Assert.Equal(3170000m, withFee.TotalAmount);

            var sent = await s.Invoices.SendInvoiceAsync(invoiceId);
            Assert.Equal("SENT", sent.Status);
            Assert.True(sent.EmailSent);
        }

        // 8. Khách thuê đăng nhập, xem HĐ & PDF Signed URL 900s, lấy mã SePay VietQR động (FR-14, FR-25, CR-01)
        await using (var s = new RequestScope(dbName, clock, ActorContext.Tenant(tenantUserId, "minh.a101@sv.vn"), email, storage, hasher, config))
        {
            var tenantLogin = await s.Auth.LoginAsync(new LoginRequestDto
            {
                Email = "minh.a101@sv.vn",
                Password = "Tenant@2027!",
                RememberMe = false
            });
            Assert.Equal("TENANT", tenantLogin.Response.User.Role);

            var signedPdf = await s.Contracts.GetContractPdfSignedUrlAsync(contractId);
            Assert.Equal(BusinessRulesConstants.DefaultSignedUrlExpirySeconds, signedPdf.ExpiresInSeconds);
            Assert.Contains("private-documents", signedPdf.SignedPdfUrl);

            var qr = await s.Invoices.GetInvoiceQrAsync(invoiceId);
            Assert.Equal(3170000m, qr.TotalAmount);
            Assert.Equal(invoiceCode, qr.TransferContent);
            Assert.Contains($"des={invoiceCode}", qr.QrImageUrl);
            Assert.Contains("amount=3170000", qr.QrImageUrl);
        }

        // 9. SePay Webhook đối soát tự động (FR-26, CR-01) -> Hóa đơn PAID + PaymentTransaction + AuditLog + Biên lai
        clock.Current = new DateTimeOffset(2027, 2, 2, 19, 45, 0, TimeSpan.FromHours(7));
        await using (var s = new RequestScope(dbName, clock, ActorContext.SystemJob(), email, storage, hasher, config))
        {
            Assert.False(s.SePayWebhook.VerifyWebhookApiKey("Apikey wrong_secret"));
            Assert.True(s.SePayWebhook.VerifyWebhookApiKey($"Apikey {SePayWebhookSecret}"));

            var whResult = await s.SePayWebhook.ProcessWebhookAsync(
                new SePayWebhookPayloadDto
                {
                    Id = 99000123,
                    Gateway = "MBBank",
                    TransactionDate = "2027-02-02 19:45:00",
                    AccountNumber = "0909123456888",
                    Content = $"NGUYEN VAN MINH chuyen tien {invoiceCode}",
                    TransferType = "in",
                    TransferAmount = 3170000m
                },
                $$"""{"id":99000123,"transferType":"in","transferAmount":3170000,"content":"{{invoiceCode}}"}""");

            Assert.True(whResult.Matched);
            Assert.Equal(invoiceCode, whResult.InvoiceCode);

            // Chống trùng Webhook Idempotency
            var dupResult = await s.SePayWebhook.ProcessWebhookAsync(
                new SePayWebhookPayloadDto
                {
                    Id = 99000123,
                    Gateway = "MBBank",
                    TransactionDate = "2027-02-02 19:45:00",
                    AccountNumber = "0909123456888",
                    Content = invoiceCode,
                    TransferType = "in",
                    TransferAmount = 3170000m
                },
                """{"id":99000123}""");
            Assert.True(dupResult.Duplicate);
            Assert.Equal("DUPLICATE_TRANSACTION", dupResult.Reason);
        }

        // 10. Xác minh trạng thái cuối cùng trên tài khoản Tenant & Owner (AuditLogs NFR-11, Notifications, Dashboard)
        await using (var s = new RequestScope(dbName, clock, ActorContext.Tenant(tenantUserId, "minh.a101@sv.vn"), email, storage, hasher, config))
        {
            var detail = await s.Invoices.GetInvoiceByIdAsync(invoiceId);
            Assert.Equal("PAID", detail.Status);
            Assert.Equal("SEPAY_VIETQR", detail.PaymentMethod);
            Assert.Single(detail.PaymentTransactions);

            var inbox = await s.Notifications.GetMyNotificationsAsync(new NotificationListQueryDto());
            Assert.True(inbox.UnreadCount >= 2); // Phát hành hóa đơn + Biên lai thanh toán
        }

        await using (var s = new RequestScope(dbName, clock, ActorContext.Owner(owner.Id), email, storage, hasher, config))
        {
            var contractAudits = await s.Db.AuditLogs
                .Where(a => a.EntityName == nameof(Contract) && a.EntityId == contractId)
                .ToListAsync();
            Assert.Contains(contractAudits, a => a.Action == AuditAction.Insert);
            Assert.Contains(contractAudits, a => a.Action == AuditAction.Update);

            var invoiceAudits = await s.Db.AuditLogs
                .Where(a => a.EntityName == nameof(Invoice) && a.EntityId == invoiceId)
                .ToListAsync();
            Assert.Contains(invoiceAudits, a => a.Action == AuditAction.Insert);
            Assert.Contains(invoiceAudits, a => a.Action == AuditAction.Update && a.PerformedByUserId == null);

            var summary = await s.Dashboard.GetSummaryAsync(new DashboardSummaryQueryDto { BillingMonth = "2027-01" });
            Assert.Equal(1, summary.Kpis.TotalRooms);
            Assert.Equal(1, summary.Kpis.OccupiedRooms);
            Assert.Equal(100.0m, summary.Kpis.OccupancyRatePercent);
            Assert.Equal(3170000m, summary.Kpis.MonthlyCollectedRevenue);
            Assert.Equal(0, summary.Kpis.OverdueInvoicesCount);
        }
    }

    // =========================================================================
    // TC-E2E-02:
    // Nhắc HĐ sắp hết hạn <= 30 ngày (Idempotent) -> Gia hạn nối tiếp (FR-10)
    // -> Hóa đơn quá hạn sau ngày 05 (BR-08, không cộng lãi BR-09, nhắc 3 ngày FR-37)
    // -> Thu tiền mặt (FR-25) -> Chấm dứt HĐ báo < 30 ngày phạt 50% cọc (BR-11) + AuditLogs
    // =========================================================================
    [Fact]
    public async Task TC_E2E_02_ContractExpiryRenewal_OverdueCashPayment_AndEarlyTerminationPenalty50()
    {
        var dbName = nameof(TC_E2E_02_ContractExpiryRenewal_OverdueCashPayment_AndEarlyTerminationPenalty50);
        var clock = new FakeClock { Current = new DateTimeOffset(2027, 1, 10, 8, 0, 0, TimeSpan.FromHours(7)) };
        var email = new RecordingEmailService();
        var storage = new InMemoryStorageService();
        var hasher = new BcryptPasswordHasher();
        var config = CreateConfig();

        var owner = await SeedOwnerAsync(dbName, clock, email, storage, hasher, config);

        Guid buildingId;
        Guid roomId;
        Guid oldContractId;
        await using (var s = new RequestScope(dbName, clock, ActorContext.Owner(owner.Id), email, storage, hasher, config))
        {
            var b = await s.Buildings.CreateBuildingAsync(owner.Id, new CreateBuildingRequestDto { Name = "Dãy B", Address = "Thủ Đức", TotalRooms = 10 });
            buildingId = b.Id;

            var r = await s.Rooms.CreateRoomAsync(new CreateRoomRequestDto
            {
                BuildingId = buildingId,
                Floor = 1,
                RoomType = "DOUBLE",
                AreaSquareMeters = 24,
                BasePrice = 3000000m,
                MaxOccupants = 2,
                Status = "EMPTY"
            });
            roomId = r.Id;

            var t = await s.Tenants.CreateTenantAsync(new CreateTenantRequestDto
            {
                FullName = "Lê Minh Hoàng",
                IdentityNumber = "079204002233",
                PhoneNumber = "0977665544",
                Email = "hoang.b101@sv.vn"
            });

            // Hợp đồng sắp hết hạn sau 21 ngày (2027-01-31)
            var c = await s.Contracts.CreateContractAsync(new CreateContractRequestDto
            {
                RoomId = roomId,
                RepresentativeTenantId = t.Id,
                StartDate = new DateOnly(2026, 2, 1),
                EndDate = new DateOnly(2027, 1, 31),
                MonthlyRent = 3000000m,
                DepositAmount = 3000000m,
                VehicleCount = 1,
                ActivateImmediately = true
            });
            oldContractId = c.Id;

            // 1. Nhắc hết hạn HĐ <= 30 ngày & kiểm chứng Idempotency (FR-13)
            var scan1 = await s.ExpiryReminders.ProcessExpiringContractsAsync();
            Assert.Equal(1, scan1.ScannedContracts);
            Assert.Equal(1, scan1.NotificationsCreated);
            var scan2 = await s.ExpiryReminders.ProcessExpiringContractsAsync();
            Assert.Equal(0, scan2.NotificationsCreated);
            Assert.Equal(1, scan2.SkippedDuplicates);
        }

        // 2. Nhập điện tháng 01/2027 -> Sinh & phát hành hóa đơn (DueDate = 2027-02-05) -> Gia hạn HĐ nối tiếp
        clock.Current = new DateTimeOffset(2027, 1, 28, 8, 0, 0, TimeSpan.FromHours(7));
        Guid invoiceId;
        decimal originalInvoiceTotal;
        Guid renewedContractId;
        await using (var s = new RequestScope(dbName, clock, ActorContext.Owner(owner.Id), email, storage, hasher, config))
        {
            await s.Electricity.UpsertReadingAsync(new UpsertElectricityReadingRequestDto
            {
                RoomId = roomId,
                BillingMonth = "2027-01",
                NewIndex = 80
            });
            await s.Invoices.GenerateMonthlyInvoicesAsync(new GenerateMonthlyInvoicesRequestDto
            {
                BillingMonth = "2027-01",
                BuildingId = buildingId
            });
            var inv = await s.Db.Invoices.IgnoreQueryFilters().SingleAsync();
            invoiceId = inv.Id;
            originalInvoiceTotal = inv.TotalAmount;
            await s.Invoices.SendInvoiceAsync(invoiceId);

            // Gia hạn nối tiếp sang năm mới (FR-10)
            var renewed = await s.Contracts.RenewContractAsync(oldContractId, new RenewContractRequestDto
            {
                NewStartDate = new DateOnly(2027, 2, 1),
                NewEndDate = new DateOnly(2028, 1, 31),
                NewMonthlyRent = 3000000m,
                NewDepositAmount = 3000000m,
                VehicleCount = 1,
                CopyMembers = true
            });
            renewedContractId = renewed.Id;
            Assert.Equal(oldContractId, renewed.PreviousContractId);
            Assert.Equal("ACTIVE", renewed.Status);

            var oldInDb = await s.Db.Contracts.IgnoreQueryFilters().FirstAsync(x => x.Id == oldContractId);
            Assert.Equal(ContractStatus.Expired, oldInDb.Status);
        }

        // 3. Mốc 23:59 ngày 05/02 chưa quá hạn -> Mốc 00:05 ngày 06/02 chuyển OVERDUE không lãi phạt (BR-08, BR-09)
        clock.Current = new DateTimeOffset(2027, 2, 5, 23, 59, 0, TimeSpan.FromHours(7));
        await using (var s = new RequestScope(dbName, clock, ActorContext.SystemJob(), email, storage, hasher, config))
        {
            var preCheck = await s.Overdue.ProcessOverdueInvoicesAsync();
            Assert.Equal(0, preCheck.TransitionedToOverdueCount);
        }

        clock.Current = new DateTimeOffset(2027, 2, 6, 0, 5, 0, TimeSpan.FromHours(7));
        await using (var s = new RequestScope(dbName, clock, ActorContext.SystemJob(), email, storage, hasher, config))
        {
            var overdueRun = await s.Overdue.ProcessOverdueInvoicesAsync();
            Assert.Equal(1, overdueRun.TransitionedToOverdueCount);

            var invAfter = await s.Db.Invoices.IgnoreQueryFilters().FirstAsync(x => x.Id == invoiceId);
            Assert.Equal(InvoiceStatus.Overdue, invAfter.Status);
            Assert.Equal(originalInvoiceTotal, invAfter.TotalAmount); // BR-09: không cộng lãi phạt
        }

        // 4. Trễ 3 ngày (08/02) -> Nhắc nợ mốc 3 ngày Idempotent (FR-37) -> Thu tiền mặt (FR-25) -> Chấm dứt HĐ phạt 50% cọc (BR-11)
        clock.Current = new DateTimeOffset(2027, 2, 8, 8, 0, 0, TimeSpan.FromHours(7));
        await using (var s = new RequestScope(dbName, clock, ActorContext.SystemJob(), email, storage, hasher, config))
        {
            var r1 = await s.Overdue.ProcessOverdueInvoicesAsync();
            Assert.Equal(1, r1.Overdue3DayRemindersSentCount);
            var r2 = await s.Overdue.ProcessOverdueInvoicesAsync();
            Assert.Equal(0, r2.Overdue3DayRemindersSentCount);
        }

        await using (var s = new RequestScope(dbName, clock, ActorContext.Owner(owner.Id), email, storage, hasher, config))
        {
            var cashPaid = await s.Invoices.MarkCashPaidAsync(invoiceId, new MarkCashPaidRequestDto { Note = "Khách đóng tiền mặt tại văn phòng" });
            Assert.Equal("PAID", cashPaid.Status);
            Assert.Equal("CASH", cashPaid.PaymentMethod);

            // Chấm dứt HĐ mới báo trước 10 ngày (< 30 ngày) -> BR-11 khấu trừ 50% cọc (1.500.000đ) & trả phòng EMPTY
            var terminated = await s.Contracts.TerminateContractAsync(renewedContractId, new TerminateContractRequestDto
            {
                NoticeDate = new DateOnly(2027, 2, 8),
                ActualEndDate = new DateOnly(2027, 2, 18),
                TerminationReason = "Chuyển công tác đột xuất",
                NextRoomStatus = "EMPTY"
            });
            Assert.True(terminated.PenaltyApplied);
            Assert.Equal(1500000m, terminated.ForfeitedAmount);
            Assert.Equal(1500000m, terminated.RefundedDepositAmount);
            Assert.Equal("EMPTY", terminated.RoomNewStatus);

            var auditCount = await s.Db.AuditLogs.CountAsync();
            Assert.True(auditCount >= 6);
        }
    }

    // =========================================================================
    // TC-E2E-03 (AC-04):
    // Tenant tạo Ticket kèm 3 ảnh -> Manager nhận In-app, xử lý 4 trạng thái & bình luận 2 chiều
    // -> Chặn đóng sớm trước 3 ngày -> Tenant xác nhận đóng & chấm 5 sao -> Owner Broadcast toàn Dãy A (cô lập Dãy B)
    // =========================================================================
    [Fact]
    public async Task TC_E2E_03_Ticket3Images4StatusesCommentsRating5Stars_AndBuildingBroadcast()
    {
        var dbName = nameof(TC_E2E_03_Ticket3Images4StatusesCommentsRating5Stars_AndBuildingBroadcast);
        var clock = new FakeClock { Current = new DateTimeOffset(2027, 1, 20, 10, 0, 0, TimeSpan.FromHours(7)) };
        var email = new RecordingEmailService();
        var storage = new InMemoryStorageService();
        var hasher = new BcryptPasswordHasher();
        var config = CreateConfig();

        var owner = await SeedOwnerAsync(dbName, clock, email, storage, hasher, config);

        Guid buildingAId, buildingBId, managerAId, tenantAUserId, tenantBUserId;
        await using (var s = new RequestScope(dbName, clock, ActorContext.Owner(owner.Id), email, storage, hasher, config))
        {
            var bA = await s.Buildings.CreateBuildingAsync(owner.Id, new CreateBuildingRequestDto { Name = "Dãy A", Address = "Thủ Đức", TotalRooms = 10 });
            var bB = await s.Buildings.CreateBuildingAsync(owner.Id, new CreateBuildingRequestDto { Name = "Dãy B", Address = "Thủ Đức", TotalRooms = 10 });
            buildingAId = bA.Id;
            buildingBId = bB.Id;

            var mgrA = await s.Users.CreateManagerAsync(owner.Id, new CreateManagerRequestDto
            {
                FullName = "Quản lý A",
                Email = "mgra@mbhms.vn",
                PhoneNumber = "0911000001",
                InitialPassword = "Manager@2027!",
                BuildingIds = new[] { buildingAId }
            });
            managerAId = mgrA.Id;

            var rA = await s.Rooms.CreateRoomAsync(new CreateRoomRequestDto { BuildingId = buildingAId, Floor = 1, RoomType = "SINGLE", AreaSquareMeters = 20, BasePrice = 2500000m, MaxOccupants = 1, Status = "EMPTY" });
            var rB = await s.Rooms.CreateRoomAsync(new CreateRoomRequestDto { BuildingId = buildingBId, Floor = 1, RoomType = "SINGLE", AreaSquareMeters = 20, BasePrice = 2500000m, MaxOccupants = 1, Status = "EMPTY" });

            var tA = await s.Tenants.CreateTenantAsync(new CreateTenantRequestDto { FullName = "Khách Dãy A", IdentityNumber = "079204003301", PhoneNumber = "0981000001", Email = "tenanta@sv.vn" });
            var tB = await s.Tenants.CreateTenantAsync(new CreateTenantRequestDto { FullName = "Khách Dãy B", IdentityNumber = "079204003302", PhoneNumber = "0981000002", Email = "tenantb@sv.vn" });

            await s.Contracts.CreateContractAsync(new CreateContractRequestDto { RoomId = rA.Id, RepresentativeTenantId = tA.Id, StartDate = new DateOnly(2027, 1, 1), EndDate = new DateOnly(2027, 12, 31), MonthlyRent = 2500000m, DepositAmount = 2500000m, ActivateImmediately = true });
            await s.Contracts.CreateContractAsync(new CreateContractRequestDto { RoomId = rB.Id, RepresentativeTenantId = tB.Id, StartDate = new DateOnly(2027, 1, 1), EndDate = new DateOnly(2027, 12, 31), MonthlyRent = 2500000m, DepositAmount = 2500000m, ActivateImmediately = true });

            var pA = await s.Users.ProvisionTenantAccountAsync(new ProvisionTenantAccountRequestDto { TenantId = tA.Id, Email = "tenanta@sv.vn" });
            var pB = await s.Users.ProvisionTenantAccountAsync(new ProvisionTenantAccountRequestDto { TenantId = tB.Id, Email = "tenantb@sv.vn" });
            tenantAUserId = pA.UserId;
            tenantBUserId = pB.UserId;

            // Kích hoạt tài khoản khách thuê A & B để nhận đầy đủ thông báo In-app (FR-44, FR-38)
            foreach (var tenantEmail in new[] { "tenanta@sv.vn", "tenantb@sv.vn" })
            {
                var actMail = Assert.Single(email.Sent, e => e.To == tenantEmail);
                var m = Regex.Match(actMail.Body, @"token=([^""&<\s]+)");
                Assert.True(m.Success);
                await s.Auth.ActivateAccountAsync(new ActivateAccountRequestDto
                {
                    ActivationToken = Uri.UnescapeDataString(WebUtility.HtmlDecode(m.Groups[1].Value)),
                    NewPassword = "Tenant@2027!",
                    ConfirmPassword = "Tenant@2027!"
                });
            }
        }

        // 1. Tenant A tạo Ticket kèm 3 ảnh sự cố (FR-30, NOTE-06)
        Guid ticketId;
        await using (var s = new RequestScope(dbName, clock, ActorContext.Tenant(tenantAUserId, "tenanta@sv.vn"), email, storage, hasher, config))
        {
            var images = Enumerable.Range(1, 3).Select(i => new TicketImageUploadItem
            {
                FileName = $"leak-{i}.jpg",
                ContentType = "image/jpeg",
                Length = 2048,
                Content = new MemoryStream(new byte[] { 0xFF, 0xD8, 0xFF, (byte)i })
            }).ToList();

            var created = await s.Tickets.CreateTicketAsync(new CreateTicketRequestDto
            {
                Title = "Máy lạnh chảy nước trong phòng",
                Description = "Nước nhỏ xuống bàn học từ tối hôm qua.",
                Severity = "URGENT"
            }, images);

            ticketId = created.Id;
            Assert.Equal("NEW", created.Status);
            Assert.Equal(3, created.Images.Count);
            Assert.All(created.Images, img => Assert.Contains("ttl=900", img.SignedUrl));
        }

        // 2. Manager A nhận thông báo In-app -> Đổi IN_PROGRESS -> Bình luận -> Đổi RESOLVED -> Bị chặn đóng sớm trước 3 ngày
        await using (var s = new RequestScope(dbName, clock, ActorContext.Manager(managerAId, "mgra@mbhms.vn", buildingAId), email, storage, hasher, config))
        {
            var mgrInbox = await s.Notifications.GetMyNotificationsAsync(new NotificationListQueryDto { UnreadOnly = true });
            Assert.Contains(mgrInbox.Page.Items, n => n.Type == "TICKET");

            await s.Tickets.UpdateTicketStatusAsync(ticketId, new UpdateTicketStatusRequestDto { Status = "IN_PROGRESS" });
            var mgrComment = await s.Tickets.AddCommentAsync(ticketId, new CreateTicketCommentRequestDto { Content = "Thợ vệ sinh ống thoát nước đang tới." });
            Assert.Equal("MANAGER", mgrComment.AuthorRole);

            var resolved = await s.Tickets.UpdateTicketStatusAsync(ticketId, new UpdateTicketStatusRequestDto { Status = "RESOLVED" });
            Assert.Equal("RESOLVED", resolved.Status);
            Assert.NotNull(resolved.ResolvedAt);

            await Assert.ThrowsAsync<BusinessRuleException>(() =>
                s.Tickets.UpdateTicketStatusAsync(ticketId, new UpdateTicketStatusRequestDto { Status = "CLOSED" }));
        }

        // 3. Tenant A nhận Email + In-app cập nhật, bình luận xác nhận, đóng CLOSED & chấm 5 sao (FR-31, FR-33, FR-34, FR-35)
        await using (var s = new RequestScope(dbName, clock, ActorContext.Tenant(tenantAUserId, "tenanta@sv.vn"), email, storage, hasher, config))
        {
            Assert.Contains(email.Sent, e => e.To == "tenanta@sv.vn" && e.Subject.Contains("sự cố", StringComparison.OrdinalIgnoreCase));

            var reply = await s.Tickets.AddCommentAsync(ticketId, new CreateTicketCommentRequestDto { Content = "Đã hết chảy nước, cảm ơn anh." });
            Assert.Equal("TENANT", reply.AuthorRole);

            var closed = await s.Tickets.UpdateTicketStatusAsync(ticketId, new UpdateTicketStatusRequestDto { Status = "CLOSED" });
            Assert.Equal("CLOSED", closed.Status);

            var rated = await s.Tickets.RateTicketAsync(ticketId, new RateTicketRequestDto { Rating = 5, RatingComment = "Xử lý nhanh, nhiệt tình." });
            Assert.Equal((short)5, rated.Rating);
        }

        // 4. Owner gửi Broadcast toàn Dãy A (FR-38) -> Chỉ Tenant A nhận, Tenant B không rò rỉ
        await using (var s = new RequestScope(dbName, clock, ActorContext.Owner(owner.Id), email, storage, hasher, config))
        {
            var bc = await s.Notifications.BroadcastToBuildingAsync(new BroadcastBuildingNotificationRequestDto
            {
                BuildingId = buildingAId,
                Title = "Thông báo bảo trì điện Dãy A",
                Content = "Tạm ngắt điện 30 phút vào 14:00 ngày mai.",
                SendEmail = true
            });
            Assert.Equal(1, bc.RecipientCount);
            Assert.Equal(1, bc.InAppSentCount);
            Assert.Equal(1, bc.EmailSentCount);
        }

        await using (var sA = new RequestScope(dbName, clock, ActorContext.Tenant(tenantAUserId, "tenanta@sv.vn"), email, storage, hasher, config))
        {
            var inboxA = await sA.Notifications.GetMyNotificationsAsync(new NotificationListQueryDto { Type = "SYSTEM" });
            Assert.Single(inboxA.Page.Items);
        }

        await using (var sB = new RequestScope(dbName, clock, ActorContext.Tenant(tenantBUserId, "tenantb@sv.vn"), email, storage, hasher, config))
        {
            var inboxB = await sB.Notifications.GetMyNotificationsAsync(new NotificationListQueryDto());
            Assert.Empty(inboxB.Page.Items);
        }
    }

    // =========================================================================
    // TC-E2E-04 (AC-05 + NOTE-07):
    // Sinh hóa đơn kỳ 1 giá gốc -> Owner đổi đơn giá dịch vụ -> Kỳ 1 giữ nguyên 17 cột Snapshot,
    // kỳ 2 áp giá mới -> Thanh toán kỳ 1 & để kỳ 2 quá hạn -> Dashboard 4 KPI (< 3s) & 3 Báo cáo + 3 Excel .xlsx
    // =========================================================================
    [Fact]
    public async Task TC_E2E_04_CustomUtilityPrices_SnapshotImmutability_Dashboard4Kpis_AndExcelExports()
    {
        var dbName = nameof(TC_E2E_04_CustomUtilityPrices_SnapshotImmutability_Dashboard4Kpis_AndExcelExports);
        var clock = new FakeClock { Current = new DateTimeOffset(2026, 12, 28, 9, 0, 0, TimeSpan.FromHours(7)) };
        var email = new RecordingEmailService();
        var storage = new InMemoryStorageService();
        var hasher = new BcryptPasswordHasher();
        var config = CreateConfig();

        var owner = await SeedOwnerAsync(dbName, clock, email, storage, hasher, config);

        Guid buildingId, roomId, decInvoiceId, janInvoiceId;
        await using (var s = new RequestScope(dbName, clock, ActorContext.Owner(owner.Id), email, storage, hasher, config))
        {
            var b = await s.Buildings.CreateBuildingAsync(owner.Id, new CreateBuildingRequestDto { Name = "Dãy C", Address = "Thủ Đức", TotalRooms = 10 });
            buildingId = b.Id;

            var r1 = await s.Rooms.CreateRoomAsync(new CreateRoomRequestDto { BuildingId = buildingId, Floor = 1, RoomType = "DOUBLE", AreaSquareMeters = 25, BasePrice = 2600000m, MaxOccupants = 2, Status = "EMPTY" });
            await s.Rooms.CreateRoomAsync(new CreateRoomRequestDto { BuildingId = buildingId, Floor = 1, RoomType = "SINGLE", AreaSquareMeters = 18, BasePrice = 2000000m, MaxOccupants = 1, Status = "EMPTY" });
            roomId = r1.Id;

            var t = await s.Tenants.CreateTenantAsync(new CreateTenantRequestDto { FullName = "Phạm Gia Bảo", IdentityNumber = "079204004401", PhoneNumber = "0984000001", Email = "bao.c101@sv.vn" });
            await s.Contracts.CreateContractAsync(new CreateContractRequestDto
            {
                RoomId = roomId,
                RepresentativeTenantId = t.Id,
                StartDate = new DateOnly(2026, 12, 1),
                EndDate = new DateOnly(2027, 11, 30),
                MonthlyRent = 2600000m,
                DepositAmount = 2600000m,
                VehicleCount = 1,
                ActivateImmediately = true,
                Members = new List<CreateContractMemberInputDto> { new() { FullName = "Nguyễn Hữu Tài", Relationship = "Bạn cùng phòng" } }
            });

            // Kỳ 1 (2026-12) dùng đơn giá mặc định: Điện 3.500 * 100 = 350k, Nước 2*100k = 200k, Net 2*50k = 100k, Rác 20k, Xe 100k => 3.370.000đ
            await s.Electricity.UpsertReadingAsync(new UpsertElectricityReadingRequestDto { RoomId = roomId, BillingMonth = "2026-12", NewIndex = 100 });
            await s.Invoices.GenerateMonthlyInvoicesAsync(new GenerateMonthlyInvoicesRequestDto { BillingMonth = "2026-12", BuildingId = buildingId });
            var decInv = await s.Db.Invoices.IgnoreQueryFilters().SingleAsync();
            decInvoiceId = decInv.Id;
            Assert.Equal(3370000m, decInv.TotalAmount);
            await s.Invoices.SendInvoiceAsync(decInvoiceId);
            await s.Invoices.MarkCashPaidAsync(decInvoiceId, new MarkCashPaidRequestDto { Note = "Đã thu kỳ 12/2026" });

            // Owner cập nhật đơn giá mới (NOTE-07): Điện 4.000đ, Nước 120.000đ/người
            await s.UtilityPrices.UpdatePricesAsync(new UpdateUtilityPricesRequestDto
            {
                ElectricityUnitPrice = 4000m,
                WaterUnitPricePerPerson = 120000m,
                InternetUnitPricePerPerson = 50000m,
                WasteUnitPricePerRoom = 20000m,
                ParkingUnitPricePerVehicle = 100000m
            });

            // Kỳ 2 (2027-01) tự kế thừa OldIndex = 100 -> NewIndex = 200 (100 kWh) -> Điện 400k, Nước 240k => 3.460.000đ
            clock.Current = new DateTimeOffset(2027, 1, 28, 9, 0, 0, TimeSpan.FromHours(7));
            await s.Electricity.UpsertReadingAsync(new UpsertElectricityReadingRequestDto { RoomId = roomId, BillingMonth = "2027-01", NewIndex = 200 });
            await s.Invoices.GenerateMonthlyInvoicesAsync(new GenerateMonthlyInvoicesRequestDto { BillingMonth = "2027-01", BuildingId = buildingId });
            var janInv = await s.Db.Invoices.IgnoreQueryFilters().FirstAsync(i => i.BillingMonth == "2027-01");
            janInvoiceId = janInv.Id;
            Assert.Equal(3460000m, janInv.TotalAmount);
            await s.Invoices.SendInvoiceAsync(janInvoiceId);

            // Kiểm chứng Snapshot kỳ 12/2026 bất biến tuyệt đối (FR-22)
            var decReloaded = await s.Invoices.GetInvoiceByIdAsync(decInvoiceId);
            Assert.Equal(3500m, decReloaded.LineItems.ElectricityPriceSnapshot);
            Assert.Equal(100000m, decReloaded.LineItems.WaterPriceSnapshot);
            Assert.Equal(3370000m, decReloaded.TotalAmount);
        }

        // Chuyển kỳ 01/2027 sang quá hạn (07/02/2027) -> Kiểm tra Dashboard 4 KPI (< 3s) & 3 Báo cáo + Xuất 3 Excel .xlsx
        clock.Current = new DateTimeOffset(2027, 2, 7, 9, 0, 0, TimeSpan.FromHours(7));
        await using (var s = new RequestScope(dbName, clock, ActorContext.SystemJob(), email, storage, hasher, config))
        {
            var ov = await s.Overdue.ProcessOverdueInvoicesAsync();
            Assert.Equal(1, ov.TransitionedToOverdueCount);
        }

        await using (var s = new RequestScope(dbName, clock, ActorContext.Owner(owner.Id), email, storage, hasher, config))
        {
            var sw = Stopwatch.StartNew();
            var summary = await s.Dashboard.GetSummaryAsync(new DashboardSummaryQueryDto { BillingMonth = "2026-12" });
            sw.Stop();

            Assert.True(sw.ElapsedMilliseconds < 3000, $"Dashboard exceeded 3s: {sw.ElapsedMilliseconds}ms");
            Assert.Equal(2, summary.Kpis.TotalRooms);
            Assert.Equal(1, summary.Kpis.OccupiedRooms);
            Assert.Equal(50.0m, summary.Kpis.OccupancyRatePercent);
            Assert.Equal(3370000m, summary.Kpis.MonthlyCollectedRevenue);
            Assert.Equal(1, summary.Kpis.OverdueInvoicesCount);

            var revenue = await s.Reports.GetRevenueReportAsync(new RevenueReportQueryDto { Months = 12 });
            Assert.Equal(12, revenue.Series.Count);
            Assert.Equal(3370000m, revenue.TotalCollected12Months);

            var debts = await s.Reports.GetOverdueDebtsReportAsync(null);
            Assert.Equal(1, debts.TotalOverdueCount);
            Assert.Equal(3460000m, debts.TotalOverdueAmount);

            var occ = await s.Reports.GetOccupancyReportAsync(new OccupancyReportQueryDto { Months = 6 });
            Assert.Equal(2, occ.TotalRooms);
            Assert.Equal(1, occ.OccupiedRooms);

            foreach (var reportType in new[] { "revenue", "overdue-debts", "occupancy" })
            {
                var excel = await s.Reports.ExportReportExcelAsync(new ExportReportExcelQueryDto { ReportType = reportType, Months = 12 });
                Assert.EndsWith(".xlsx", excel.FileName);
                using var zip = new ZipArchive(new MemoryStream(excel.Content), ZipArchiveMode.Read);
                Assert.NotNull(zip.GetEntry("xl/workbook.xml"));
                var sheet = zip.GetEntry("xl/worksheets/sheet1.xml");
                Assert.NotNull(sheet);
                using var sr = new StreamReader(sheet!.Open());
                Assert.NotNull(XDocument.Parse(await sr.ReadToEndAsync()).Root);
            }
        }
    }

    // =========================================================================
    // TC-E2E-05 (AC-06 + FR-29 + NOTE-06):
    // Offline-First đồng bộ lô chỉ số điện (ClientSyncId Idempotent + cảnh báo > 200% FR-17)
    // -> Sinh hóa đơn hàng loạt từ dữ liệu vừa sync -> Xuất PDF A4 VNĐ hợp lệ cho Owner, Manager & Tenant
    // =========================================================================
    [Fact]
    public async Task TC_E2E_05_OfflineElectricityBatchSyncIdempotent_ToInvoiceGeneration_AndInlinePdf()
    {
        var dbName = nameof(TC_E2E_05_OfflineElectricityBatchSyncIdempotent_ToInvoiceGeneration_AndInlinePdf);
        var clock = new FakeClock { Current = new DateTimeOffset(2027, 1, 27, 16, 0, 0, TimeSpan.FromHours(7)) };
        var email = new RecordingEmailService();
        var storage = new InMemoryStorageService();
        var hasher = new BcryptPasswordHasher();
        var config = CreateConfig();

        var owner = await SeedOwnerAsync(dbName, clock, email, storage, hasher, config);

        Guid buildingId, managerId, room1Id, room2Id, tenant1UserId;
        await using (var s = new RequestScope(dbName, clock, ActorContext.Owner(owner.Id), email, storage, hasher, config))
        {
            var b = await s.Buildings.CreateBuildingAsync(owner.Id, new CreateBuildingRequestDto { Name = "Dãy A", Address = "Thủ Đức", TotalRooms = 10 });
            buildingId = b.Id;

            var mgr = await s.Users.CreateManagerAsync(owner.Id, new CreateManagerRequestDto
            {
                FullName = "Quản lý Offline",
                Email = "mgroffline@mbhms.vn",
                PhoneNumber = "0911555555",
                InitialPassword = "Manager@2027!",
                BuildingIds = new[] { buildingId }
            });
            managerId = mgr.Id;

            var r1 = await s.Rooms.CreateRoomAsync(new CreateRoomRequestDto { BuildingId = buildingId, Floor = 1, RoomType = "SINGLE", AreaSquareMeters = 20, BasePrice = 2400000m, MaxOccupants = 1, Status = "EMPTY" });
            var r2 = await s.Rooms.CreateRoomAsync(new CreateRoomRequestDto { BuildingId = buildingId, Floor = 1, RoomType = "SINGLE", AreaSquareMeters = 20, BasePrice = 2400000m, MaxOccupants = 1, Status = "EMPTY" });
            room1Id = r1.Id;
            room2Id = r2.Id;

            var t1 = await s.Tenants.CreateTenantAsync(new CreateTenantRequestDto { FullName = "Nguyễn An", IdentityNumber = "079204005501", PhoneNumber = "0985000001", Email = "an@sv.vn" });
            var t2 = await s.Tenants.CreateTenantAsync(new CreateTenantRequestDto { FullName = "Trần Bình", IdentityNumber = "079204005502", PhoneNumber = "0985000002", Email = "binh@sv.vn" });

            await s.Contracts.CreateContractAsync(new CreateContractRequestDto { RoomId = room1Id, RepresentativeTenantId = t1.Id, StartDate = new DateOnly(2026, 10, 1), EndDate = new DateOnly(2027, 9, 30), MonthlyRent = 2400000m, DepositAmount = 2400000m, ActivateImmediately = true });
            await s.Contracts.CreateContractAsync(new CreateContractRequestDto { RoomId = room2Id, RepresentativeTenantId = t2.Id, StartDate = new DateOnly(2026, 10, 1), EndDate = new DateOnly(2027, 9, 30), MonthlyRent = 2400000m, DepositAmount = 2400000m, ActivateImmediately = true });

            var p1 = await s.Users.ProvisionTenantAccountAsync(new ProvisionTenantAccountRequestDto { TenantId = t1.Id, Email = "an@sv.vn" });
            tenant1UserId = p1.UserId;

            // Lịch sử 2 tháng cho A101 (TB = 50 kWh) để kiểm chứng cảnh báo > 200% (FR-17) khi đồng bộ Offline
            s.Db.ElectricityReadings.AddRange(
                new ElectricityReading { Id = Guid.CreateVersion7(), RoomId = room1Id, BillingMonth = "2026-11", OldIndex = 500, NewIndex = 550, UsageKwh = 50, RecordedByUserId = managerId, ClientSyncId = Guid.CreateVersion7() },
                new ElectricityReading { Id = Guid.CreateVersion7(), RoomId = room1Id, BillingMonth = "2026-12", OldIndex = 550, NewIndex = 600, UsageKwh = 50, RecordedByUserId = managerId, ClientSyncId = Guid.CreateVersion7() },
                new ElectricityReading { Id = Guid.CreateVersion7(), RoomId = room2Id, BillingMonth = "2026-12", OldIndex = 100, NewIndex = 160, UsageKwh = 60, RecordedByUserId = managerId, ClientSyncId = Guid.CreateVersion7() });
            await s.Db.SaveChangesAsync();
        }

        // 1. Manager đồng bộ lô ghi Offline (2 phòng: A101 tăng 110 kWh > 200% TB 50 kWh; A102 bình thường 70 kWh) + Retry trùng ClientSyncId
        var syncId1 = Guid.CreateVersion7();
        var syncId2 = Guid.CreateVersion7();
        await using (var s = new RequestScope(dbName, clock, ActorContext.Manager(managerId, "mgroffline@mbhms.vn", buildingId), email, storage, hasher, config))
        {
            var payload = new SyncElectricityReadingsBatchRequestDto
            {
                Readings =
                [
                    new SyncElectricityReadingItemDto { ClientSyncId = syncId1, RoomId = room1Id, BillingMonth = "2027-01", NewIndex = 710, RecordedAt = clock.NowOffset },
                    new SyncElectricityReadingItemDto { ClientSyncId = syncId2, RoomId = room2Id, BillingMonth = "2027-01", NewIndex = 230, RecordedAt = clock.NowOffset }
                ]
            };

            var firstSync = await s.Electricity.SyncBatchAsync(payload);
            Assert.Equal(2, firstSync.SyncedCount);
            Assert.Empty(firstSync.FailedItems);
            var alert = Assert.Single(firstSync.AbnormalAlerts);
            Assert.Equal("A101", alert.RoomNumber);

            // Gửi lại đúng payload cũ -> Idempotent tuyệt đối (NFR-09)
            var secondSync = await s.Electricity.SyncBatchAsync(payload);
            Assert.Equal(0, secondSync.SyncedCount);
            Assert.Contains(syncId1, secondSync.AlreadySyncedIds);
            Assert.Contains(syncId2, secondSync.AlreadySyncedIds);

            var readingCountJan = await s.Db.ElectricityReadings.CountAsync(x => x.BillingMonth == "2027-01");
            Assert.Equal(2, readingCountJan);
        }

        // 2. Ngày 28/01 Owner sinh hóa đơn tháng từ chỉ số điện vừa đồng bộ, phát hành & xuất PDF (FR-21, FR-29, NOTE-06)
        clock.Current = new DateTimeOffset(2027, 1, 28, 0, 10, 0, TimeSpan.FromHours(7));
        Guid room1InvoiceId;
        await using (var s = new RequestScope(dbName, clock, ActorContext.Owner(owner.Id), email, storage, hasher, config))
        {
            var gen = await s.Invoices.GenerateMonthlyInvoicesAsync(new GenerateMonthlyInvoicesRequestDto
            {
                BillingMonth = "2027-01",
                BuildingId = buildingId
            });
            Assert.Equal(2, gen.GeneratedCount);

            var inv1 = await s.Db.Invoices.IgnoreQueryFilters().FirstAsync(i => i.RoomId == room1Id && i.BillingMonth == "2027-01");
            room1InvoiceId = inv1.Id;
            // A101: 2.400.000 + (110*3.500 = 385.000) + 100.000 + 50.000 + 20.000 + 0 = 2.955.000đ
            Assert.Equal(2955000m, inv1.TotalAmount);

            await s.Invoices.SendInvoiceAsync(room1InvoiceId);

            var ownerPdf = await s.InvoicePdf.GenerateInvoicePdfAsync(room1InvoiceId);
            Assert.Equal("%PDF-", Encoding.ASCII.GetString(ownerPdf.Content, 0, 5));
        }

        // 3. Manager đúng dãy & Tenant chính chủ đều xuất/xem PDF thành công
        await using (var s = new RequestScope(dbName, clock, ActorContext.Manager(managerId, "mgroffline@mbhms.vn", buildingId), email, storage, hasher, config))
        {
            var mgrPdf = await s.InvoicePdf.GenerateInvoicePdfAsync(room1InvoiceId);
            Assert.Equal("%PDF-", Encoding.ASCII.GetString(mgrPdf.Content, 0, 5));
        }

        await using (var s = new RequestScope(dbName, clock, ActorContext.Tenant(tenant1UserId, "an@sv.vn"), email, storage, hasher, config))
        {
            var tenantPdf = await s.InvoicePdf.GenerateInvoicePdfAsync(room1InvoiceId);
            Assert.Equal("%PDF-", Encoding.ASCII.GetString(tenantPdf.Content, 0, 5));
        }
    }
}
