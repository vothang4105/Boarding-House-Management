using System.Text.Json;
using MBHMS.Application.Common.Interfaces;
using MBHMS.Application.Features.ElectricityReadings.Validators;
using MBHMS.Application.Features.Invoices.Validators;
using MBHMS.Application.Features.Payments.DTOs;
using MBHMS.Domain.Common;
using MBHMS.Domain.Entities;
using MBHMS.Domain.Enums;
using MBHMS.Infrastructure.Persistence;
using MBHMS.Infrastructure.Persistence.Interceptors;
using MBHMS.Infrastructure.Services;
using MBHMS.WebApi.Controllers;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging.Abstractions;
using Xunit;

namespace MBHMS.UnitTests.Payments;

public class SePayWebhookTests
{
    private const string TestWebhookSecret = "sp_live_secret_mbhms_2027_01";

    private sealed class FakeClock : IDateTimeProvider
    {
        public DateTimeOffset Current { get; set; } = new(2026, 12, 2, 20, 20, 0, TimeSpan.FromHours(7));
        public DateTime Now => Current.DateTime;
        public DateTimeOffset NowOffset => Current;
        public DateTime UtcNow => Current.UtcDateTime;
        public DateOnly Today => DateOnly.FromDateTime(Current.DateTime);
    }

    private sealed class AnonymousUserService : ICurrentUserService
    {
        public Guid? UserId => null;
        public string? Email => null;
        public UserRole? Role => null;
        public IReadOnlyList<Guid> AssignedBuildingIds => Array.Empty<Guid>();
        public bool IsAuthenticated => false;
        public bool IsOwner => false;
        public bool IsManager => false;
        public bool IsTenant => false;
    }

    private sealed class OwnerUserService(Guid ownerId) : ICurrentUserService
    {
        public Guid? UserId => ownerId;
        public string? Email => "owner@mbhms.vn";
        public UserRole? Role => UserRole.Owner;
        public IReadOnlyList<Guid> AssignedBuildingIds => Array.Empty<Guid>();
        public bool IsAuthenticated => true;
        public bool IsOwner => true;
        public bool IsManager => false;
        public bool IsTenant => false;
    }

    private sealed class RecordingEmailService : IEmailService
    {
        public List<(string To, string Subject, string Body)> Sent { get; } = new();
        public bool ShouldFail { get; set; }

        public Task SendEmailAsync(string to, string subject, string body, bool isHtml = true, CancellationToken cancellationToken = default)
        {
            if (ShouldFail)
            {
                throw new InvalidOperationException("Simulated Resend failure");
            }
            Sent.Add((to, subject, body));
            return Task.CompletedTask;
        }

        public Task SendEmailWithAttachmentAsync(string to, string subject, string body, byte[] attachmentBytes, string attachmentFileName, CancellationToken cancellationToken = default)
            => SendEmailAsync(to, subject, body, true, cancellationToken);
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

    private static SePayWebhookService CreateWebhookService(
        AppDbContext db,
        IDateTimeProvider clock,
        IEmailService emailService,
        string? configuredSecret = TestWebhookSecret)
    {
        var config = new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["SePay:WebhookSecret"] = configuredSecret,
                ["Frontend:BaseUrl"] = "https://mbhms.vercel.app"
            })
            .Build();

        return new SePayWebhookService(
            db,
            clock,
            emailService,
            config,
            NullLogger<SePayWebhookService>.Instance);
    }

    private sealed record SeedInfo(
        Guid OwnerId,
        Guid TenantUserId,
        Guid SentInvoiceId,
        Guid OverdueInvoiceId,
        Guid PaidInvoiceId);

    private static async Task<SeedInfo> SeedAsync(AppDbContext db)
    {
        var ownerId = Guid.NewGuid();
        var tenantUserId = Guid.NewGuid();

        db.Users.AddRange(
            new User { Id = ownerId, Email = "owner@mbhms.vn", FullName = "Chủ Nhà", PhoneNumber = "0901000001", PasswordHash = "h", Role = UserRole.Owner, IsActive = true },
            new User { Id = tenantUserId, Email = "minh@tenant.vn", FullName = "Nguyễn Văn Minh", PhoneNumber = "0987654321", PasswordHash = "h", Role = UserRole.Tenant, IsActive = true });

        var buildingId = Guid.NewGuid();
        db.Buildings.Add(new Building { Id = buildingId, Name = "Dãy A", Address = "HN", TotalRooms = 10, ManagerId = ownerId });

        var roomId = Guid.NewGuid();
        db.Rooms.Add(new Room { Id = roomId, BuildingId = buildingId, RoomNumber = "A102", RoomType = RoomType.Double, MaxOccupants = 2, BasePrice = 3_000_000m, Status = RoomStatus.Occupied });

        var tenantId = Guid.NewGuid();
        db.Tenants.Add(new Tenant { Id = tenantId, UserId = tenantUserId, FullName = "Nguyễn Văn Minh", PhoneNumber = "0987654321", Email = "minh@tenant.vn", IdentityNumber = "001200000301" });

        var contractId = Guid.NewGuid();
        db.Contracts.Add(new Contract
        {
            Id = contractId,
            ContractCode = "HD-A102-202609",
            RoomId = roomId,
            RepresentativeTenantId = tenantId,
            StartDate = new DateOnly(2026, 9, 1),
            EndDate = new DateOnly(2027, 8, 31),
            MonthlyRent = 3_000_000m,
            DepositAmount = 3_000_000m,
            VehicleCount = 2,
            Status = ContractStatus.Active
        });

        var sentId = Guid.NewGuid();
        var overdueId = Guid.NewGuid();
        var paidId = Guid.NewGuid();

        db.Invoices.AddRange(
            new Invoice
            {
                Id = sentId,
                InvoiceCode = "HD202611A102",
                ContractId = contractId,
                RoomId = roomId,
                BillingMonth = "2026-11",
                RoomPriceSnapshot = 3_000_000m,
                ElectricityAmount = 350_000m,
                TotalAmount = 3_350_000m,
                Status = InvoiceStatus.Sent,
                DueDate = new DateOnly(2026, 12, 5)
            },
            new Invoice
            {
                Id = overdueId,
                InvoiceCode = "HD202610A102",
                ContractId = contractId,
                RoomId = roomId,
                BillingMonth = "2026-10",
                RoomPriceSnapshot = 3_000_000m,
                TotalAmount = 3_200_000m,
                Status = InvoiceStatus.Overdue,
                DueDate = new DateOnly(2026, 11, 5)
            },
            new Invoice
            {
                Id = paidId,
                InvoiceCode = "HD202609A102",
                ContractId = contractId,
                RoomId = roomId,
                BillingMonth = "2026-09",
                RoomPriceSnapshot = 3_000_000m,
                TotalAmount = 3_100_000m,
                Status = InvoiceStatus.Paid,
                PaymentMethod = PaymentMethod.Cash,
                PaidAt = new DateTimeOffset(2026, 10, 3, 10, 0, 0, TimeSpan.FromHours(7)),
                DueDate = new DateOnly(2026, 10, 5)
            });

        await db.SaveChangesAsync();

        return new SeedInfo(ownerId, tenantUserId, sentId, overdueId, paidId);
    }

    [Fact]
    public void VerifyWebhookApiKey_EnforcesExactConstantTimeMatch_AndRejectsPlaceholderOrMalformed()
    {
        var clock = new FakeClock();
        using var db = CreateDb(Guid.NewGuid().ToString(), clock, new AnonymousUserService());
        var svc = CreateWebhookService(db, clock, new RecordingEmailService(), TestWebhookSecret);

        Assert.True(svc.VerifyWebhookApiKey($"Apikey {TestWebhookSecret}"));
        Assert.True(svc.VerifyWebhookApiKey($"apikey {TestWebhookSecret}"));
        Assert.False(svc.VerifyWebhookApiKey($"Bearer {TestWebhookSecret}"));
        Assert.False(svc.VerifyWebhookApiKey("Apikey wrong_secret"));
        Assert.False(svc.VerifyWebhookApiKey(null));
        Assert.False(svc.VerifyWebhookApiKey(string.Empty));

        // Cấu hình placeholder bị từ chối tuyệt đối
        var unconfiguredSvc = CreateWebhookService(db, clock, new RecordingEmailService(), "YOUR_SEPAY_WEBHOOK_SECRET");
        Assert.False(unconfiguredSvc.VerifyWebhookApiKey("Apikey YOUR_SEPAY_WEBHOOK_SECRET"));
    }

    [Fact]
    public async Task WebhooksController_Returns401OnInvalidApiKey_And200OnValidApiKey()
    {
        var dbName = Guid.NewGuid().ToString();
        var clock = new FakeClock();
        await using var db = CreateDb(dbName, clock, new AnonymousUserService());
        await SeedAsync(db);

        var svc = CreateWebhookService(db, clock, new RecordingEmailService());
        var controller = new WebhooksController(svc)
        {
            ControllerContext = new ControllerContext
            {
                HttpContext = new DefaultHttpContext()
            }
        };

        var payloadJson = """
        {
          "id": 9274815,
          "gateway": "MBBank",
          "transactionDate": "2026-12-02 20:15:30",
          "accountNumber": "0909123456888",
          "code": "HD202611A102",
          "content": "NGUYEN VAN MINH chuyen khoan HD202611A102",
          "transferType": "in",
          "transferAmount": 3350000
        }
        """;
        using var doc = JsonDocument.Parse(payloadJson);

        // 1. Sai Apikey -> 401 Unauthorized
        controller.HttpContext.Request.Headers.Authorization = "Apikey invalid_key";
        var unauthorizedResult = await controller.HandleSePayWebhook(doc.RootElement);
        Assert.IsType<UnauthorizedObjectResult>(unauthorizedResult);

        // 2. Đúng Apikey -> 200 OK
        controller.HttpContext.Request.Headers.Authorization = $"Apikey {TestWebhookSecret}";
        var okResult = await controller.HandleSePayWebhook(doc.RootElement);
        var okObject = Assert.IsType<OkObjectResult>(okResult);
        var dto = Assert.IsType<SePayWebhookResultDto>(okObject.Value);
        Assert.True(dto.Success);
        Assert.True(dto.Matched);
        Assert.Equal("HD202611A102", dto.InvoiceCode);
    }

    [Fact]
    public async Task ProcessWebhook_MatchingSentInvoice_MarksPaid_SavesJsonbTx_AuditLogNullUser_NotificationsAndEmail()
    {
        var dbName = Guid.NewGuid().ToString();
        var clock = new FakeClock();
        await using var db = CreateDb(dbName, clock, new AnonymousUserService());
        var seed = await SeedAsync(db);
        var emailSpy = new RecordingEmailService();

        var payload = new SePayWebhookPayloadDto
        {
            Id = 9274815,
            Gateway = "MBBank",
            TransactionDate = "2026-12-02 20:15:30",
            AccountNumber = "0909123456888",
            Code = "HD202611A102",
            Content = "NGUYEN VAN MINH chuyen khoan HD202611A102",
            TransferType = "in",
            TransferAmount = 3_350_000m,
            ReferenceCode = "FT263368912345"
        };
        var rawJson = JsonSerializer.Serialize(payload);

        var svc = CreateWebhookService(db, clock, emailSpy);
        var res = await svc.ProcessWebhookAsync(payload, rawJson);

        Assert.True(res.Success);
        Assert.True(res.Matched);
        Assert.Equal("HD202611A102", res.InvoiceCode);
        Assert.NotNull(res.TransactionId);

        // Hóa đơn chuyển PAID & SEPAY_VIETQR
        var inv = await db.Invoices.IgnoreQueryFilters().SingleAsync(i => i.Id == seed.SentInvoiceId);
        Assert.Equal(InvoiceStatus.Paid, inv.Status);
        Assert.Equal(PaymentMethod.SePayVietQR, inv.PaymentMethod);
        Assert.Equal(new DateTimeOffset(2026, 12, 2, 20, 15, 30, TimeSpan.FromHours(7)), inv.PaidAt);

        // PaymentTransaction lưu nguyên bản raw JSON
        var tx = await db.PaymentTransactions.IgnoreQueryFilters().SingleAsync();
        Assert.Equal("9274815", tx.ExternalTransactionId);
        Assert.Equal(PaymentMethod.SePayVietQR, tx.PaymentMethod);
        Assert.Equal(3_350_000m, tx.Amount);
        Assert.Equal(rawJson, tx.GatewayResponsePayload);

        // AuditLogs UPDATE với PerformedByUserId = null (NFR-11 hệ thống tự động)
        var audit = await db.AuditLogs
            .IgnoreQueryFilters()
            .SingleAsync(a => a.EntityName == nameof(Invoice)
                && a.EntityId == seed.SentInvoiceId
                && a.Action == AuditAction.Update);
        Assert.Null(audit.PerformedByUserId);

        // Thông báo gửi cho cả Tenant và Owner
        var notifs = await db.Notifications.IgnoreQueryFilters().ToListAsync();
        Assert.Equal(2, notifs.Count);
        Assert.Contains(notifs, n => n.UserId == seed.TenantUserId && n.Type == NotificationType.Invoice);
        Assert.Contains(notifs, n => n.UserId == seed.OwnerId && n.Type == NotificationType.Invoice);

        // Email biên lai gửi cho Tenant
        Assert.Single(emailSpy.Sent);
        Assert.Equal("minh@tenant.vn", emailSpy.Sent[0].To);
        Assert.Contains("3.350.000₫", emailSpy.Sent[0].Body);
        Assert.Contains("9274815", emailSpy.Sent[0].Body);
    }

    [Fact]
    public async Task ProcessWebhook_ExtractsLowercaseCodeFromContent_AndReconcilesOverdueInvoice()
    {
        var dbName = Guid.NewGuid().ToString();
        var clock = new FakeClock();
        await using var db = CreateDb(dbName, clock, new AnonymousUserService());
        var seed = await SeedAsync(db);

        var payload = new SePayWebhookPayloadDto
        {
            Id = 9274816,
            Gateway = "MBBank",
            TransactionDate = "2026-12-02 21:00:00",
            Code = null,
            Content = "MBVCB thanh toan tien tro hd202610a102 thang 10",
            TransferType = "in",
            TransferAmount = 3_200_000m
        };

        var svc = CreateWebhookService(db, clock, new RecordingEmailService());
        var res = await svc.ProcessWebhookAsync(payload, JsonSerializer.Serialize(payload));

        Assert.True(res.Matched);
        Assert.Equal("HD202610A102", res.InvoiceCode);

        var inv = await db.Invoices.IgnoreQueryFilters().SingleAsync(i => i.Id == seed.OverdueInvoiceId);
        Assert.Equal(InvoiceStatus.Paid, inv.Status);
        Assert.Equal(PaymentMethod.SePayVietQR, inv.PaymentMethod);
    }

    [Fact]
    public async Task ProcessWebhook_DuplicateExternalTransactionId_IsIdempotentAndDoesNotDuplicateRecords()
    {
        var dbName = Guid.NewGuid().ToString();
        var clock = new FakeClock();
        await using var db = CreateDb(dbName, clock, new AnonymousUserService());
        await SeedAsync(db);
        var emailSpy = new RecordingEmailService();

        var payload = new SePayWebhookPayloadDto
        {
            Id = 9274999,
            Gateway = "MBBank",
            Code = "HD202611A102",
            TransferType = "in",
            TransferAmount = 3_350_000m
        };
        var raw = JsonSerializer.Serialize(payload);
        var svc = CreateWebhookService(db, clock, emailSpy);

        var first = await svc.ProcessWebhookAsync(payload, raw);
        var second = await svc.ProcessWebhookAsync(payload, raw);

        Assert.True(first.Matched);
        Assert.False(first.Duplicate);

        Assert.True(second.Success);
        Assert.True(second.Duplicate);
        Assert.False(second.Matched);

        Assert.Equal(1, await db.PaymentTransactions.IgnoreQueryFilters().CountAsync());
        Assert.Equal(2, await db.Notifications.IgnoreQueryFilters().CountAsync());
        Assert.Single(emailSpy.Sent);
    }

    [Fact]
    public async Task ProcessWebhook_OutgoingTransfer_IsIgnoredWithoutDbMutation()
    {
        var dbName = Guid.NewGuid().ToString();
        var clock = new FakeClock();
        await using var db = CreateDb(dbName, clock, new AnonymousUserService());
        var seed = await SeedAsync(db);

        var payload = new SePayWebhookPayloadDto
        {
            Id = 9275001,
            Code = "HD202611A102",
            TransferType = "out",
            TransferAmount = 3_350_000m
        };

        var svc = CreateWebhookService(db, clock, new RecordingEmailService());
        var res = await svc.ProcessWebhookAsync(payload, JsonSerializer.Serialize(payload));

        Assert.True(res.Success);
        Assert.True(res.Ignored);
        Assert.False(res.Matched);

        var inv = await db.Invoices.IgnoreQueryFilters().SingleAsync(i => i.Id == seed.SentInvoiceId);
        Assert.Equal(InvoiceStatus.Sent, inv.Status);
        Assert.Equal(0, await db.PaymentTransactions.IgnoreQueryFilters().CountAsync());
    }

    [Fact]
    public async Task ProcessWebhook_Underpayment_KeepsInvoiceSent_AndAlertsOwner()
    {
        var dbName = Guid.NewGuid().ToString();
        var clock = new FakeClock();
        await using var db = CreateDb(dbName, clock, new AnonymousUserService());
        var seed = await SeedAsync(db);

        var payload = new SePayWebhookPayloadDto
        {
            Id = 9275002,
            Code = "HD202611A102",
            TransferType = "in",
            TransferAmount = 3_000_000m // Thiếu 350.000đ
        };

        var svc = CreateWebhookService(db, clock, new RecordingEmailService());
        var res = await svc.ProcessWebhookAsync(payload, JsonSerializer.Serialize(payload));

        Assert.True(res.Success);
        Assert.False(res.Matched);
        Assert.Equal("UNDERPAID", res.Reason);

        var inv = await db.Invoices.IgnoreQueryFilters().SingleAsync(i => i.Id == seed.SentInvoiceId);
        Assert.Equal(InvoiceStatus.Sent, inv.Status);
        Assert.Equal(0, await db.PaymentTransactions.IgnoreQueryFilters().CountAsync());

        var ownerAlert = await db.Notifications.IgnoreQueryFilters().SingleAsync(n => n.UserId == seed.OwnerId);
        Assert.Contains("thiếu", ownerAlert.Title, StringComparison.OrdinalIgnoreCase);
        Assert.Contains("350.000₫", ownerAlert.Content);
    }

    [Fact]
    public async Task ProcessWebhook_UnmatchedInvoiceCode_Returns200AndAlertsOwner()
    {
        var dbName = Guid.NewGuid().ToString();
        var clock = new FakeClock();
        await using var db = CreateDb(dbName, clock, new AnonymousUserService());
        var seed = await SeedAsync(db);

        var payload = new SePayWebhookPayloadDto
        {
            Id = 9275003,
            Content = "Chuyen tien phong khong ghi ma",
            TransferType = "in",
            TransferAmount = 2_500_000m
        };

        var svc = CreateWebhookService(db, clock, new RecordingEmailService());
        var res = await svc.ProcessWebhookAsync(payload, JsonSerializer.Serialize(payload));

        Assert.True(res.Success);
        Assert.False(res.Matched);
        Assert.Equal("INVOICE_NOT_FOUND", res.Reason);

        var ownerAlert = await db.Notifications.IgnoreQueryFilters().SingleAsync(n => n.UserId == seed.OwnerId);
        Assert.Contains("không khớp", ownerAlert.Title, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public async Task ProcessWebhook_AlreadyPaidInvoice_DoesNotOverwritePaidAt_AndAlertsOwner()
    {
        var dbName = Guid.NewGuid().ToString();
        var clock = new FakeClock();
        await using var db = CreateDb(dbName, clock, new AnonymousUserService());
        var seed = await SeedAsync(db);
        var originalPaidAt = (await db.Invoices.IgnoreQueryFilters().SingleAsync(i => i.Id == seed.PaidInvoiceId)).PaidAt;

        var payload = new SePayWebhookPayloadDto
        {
            Id = 9275004,
            Code = "HD202609A102",
            TransferType = "in",
            TransferAmount = 3_100_000m
        };

        var svc = CreateWebhookService(db, clock, new RecordingEmailService());
        var res = await svc.ProcessWebhookAsync(payload, JsonSerializer.Serialize(payload));

        Assert.True(res.Success);
        Assert.False(res.Matched);
        Assert.Equal("INVOICE_NOT_PAYABLE", res.Reason);

        var inv = await db.Invoices.IgnoreQueryFilters().SingleAsync(i => i.Id == seed.PaidInvoiceId);
        Assert.Equal(originalPaidAt, inv.PaidAt);
        Assert.Equal(PaymentMethod.Cash, inv.PaymentMethod);
        Assert.Equal(1, await db.Notifications.IgnoreQueryFilters().CountAsync(n => n.UserId == seed.OwnerId));
    }

    [Fact]
    public async Task ProcessWebhook_Overpayment_MarksPaidAndRecordsActualReceivedAmount()
    {
        var dbName = Guid.NewGuid().ToString();
        var clock = new FakeClock();
        await using var db = CreateDb(dbName, clock, new AnonymousUserService());
        var seed = await SeedAsync(db);

        var payload = new SePayWebhookPayloadDto
        {
            Id = 9275005,
            Code = "HD202611A102",
            TransferType = "in",
            TransferAmount = 3_400_000m // Dư 50.000đ
        };

        var svc = CreateWebhookService(db, clock, new RecordingEmailService());
        var res = await svc.ProcessWebhookAsync(payload, JsonSerializer.Serialize(payload));

        Assert.True(res.Matched);
        var inv = await db.Invoices.IgnoreQueryFilters().SingleAsync(i => i.Id == seed.SentInvoiceId);
        Assert.Equal(InvoiceStatus.Paid, inv.Status);

        var tx = await db.PaymentTransactions.IgnoreQueryFilters().SingleAsync();
        Assert.Equal(3_400_000m, tx.Amount);
    }

    [Fact]
    public async Task ProcessWebhook_EmailFailure_DoesNotRollbackPaidOrTransaction()
    {
        var dbName = Guid.NewGuid().ToString();
        var clock = new FakeClock();
        await using var db = CreateDb(dbName, clock, new AnonymousUserService());
        var seed = await SeedAsync(db);
        var failingEmail = new RecordingEmailService { ShouldFail = true };

        var payload = new SePayWebhookPayloadDto
        {
            Id = 9275006,
            Code = "HD202611A102",
            TransferType = "in",
            TransferAmount = 3_350_000m
        };

        var svc = CreateWebhookService(db, clock, failingEmail);
        var res = await svc.ProcessWebhookAsync(payload, JsonSerializer.Serialize(payload));

        Assert.True(res.Matched);
        var inv = await db.Invoices.IgnoreQueryFilters().SingleAsync(i => i.Id == seed.SentInvoiceId);
        Assert.Equal(InvoiceStatus.Paid, inv.Status);
        Assert.Equal(1, await db.PaymentTransactions.IgnoreQueryFilters().CountAsync());
    }

    [Fact]
    public async Task InvoiceService_GetInvoiceById_ReturnsPaymentTransactionsAfterSePayReconciliation()
    {
        var dbName = Guid.NewGuid().ToString();
        var clock = new FakeClock();

        SeedInfo seed;
        await using (var webhookDb = CreateDb(dbName, clock, new AnonymousUserService()))
        {
            seed = await SeedAsync(webhookDb);
            var webhookSvc = CreateWebhookService(webhookDb, clock, new RecordingEmailService());
            await webhookSvc.ProcessWebhookAsync(
                new SePayWebhookPayloadDto
                {
                    Id = 9275007,
                    Gateway = "MBBank",
                    TransactionDate = "2026-12-02 20:15:30",
                    Code = "HD202611A102",
                    TransferType = "in",
                    TransferAmount = 3_350_000m
                },
                "{}");
        }

        var ownerUser = new OwnerUserService(seed.OwnerId);
        await using var ownerDb = CreateDb(dbName, clock, ownerUser);
        var config = new ConfigurationBuilder().Build();
        var priceService = new UtilityPriceService(ownerDb, ownerUser, new UpdateUtilityPricesRequestValidator());
        var invoiceSvc = new InvoiceService(
            ownerDb,
            ownerUser,
            clock,
            priceService,
            new RecordingEmailService(),
            config,
            NullLogger<InvoiceService>.Instance,
            new GenerateMonthlyInvoicesRequestValidator(),
            new UpsertInvoiceExtraFeeRequestValidator(),
            new SendInvoicesBatchRequestValidator(),
            new MarkCashPaidRequestValidator());

        var detail = await invoiceSvc.GetInvoiceByIdAsync(seed.SentInvoiceId);
        Assert.Equal("PAID", detail.Status);
        Assert.Equal("SEPAY_VIETQR", detail.PaymentMethod);
        Assert.Single(detail.PaymentTransactions);
        Assert.Equal("9275007", detail.PaymentTransactions[0].ExternalTransactionId);
        Assert.Equal("SEPAY_VIETQR", detail.PaymentTransactions[0].PaymentMethod);
        Assert.Equal(3_350_000m, detail.PaymentTransactions[0].Amount);
    }
}
