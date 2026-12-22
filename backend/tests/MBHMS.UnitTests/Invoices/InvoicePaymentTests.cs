using System.Text.Json;
using MBHMS.Application.Common.Interfaces;
using MBHMS.Application.Features.ElectricityReadings.Validators;
using MBHMS.Application.Features.Invoices.DTOs;
using MBHMS.Application.Features.Invoices.Validators;
using MBHMS.Domain.Common;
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
using ValidationException = MBHMS.Domain.Exceptions.ValidationException;

namespace MBHMS.UnitTests.Invoices;

public class InvoicePaymentTests
{
    private sealed class FakeClock : IDateTimeProvider
    {
        public DateTimeOffset Current { get; set; } = new(2026, 12, 2, 16, 30, 0, TimeSpan.FromHours(7));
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

    private static InvoiceService CreateService(
        AppDbContext db,
        ICurrentUserService currentUser,
        IDateTimeProvider clock,
        IEmailService emailService)
    {
        var config = new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["SePay:BankCode"] = "MBBank",
                ["SePay:BankName"] = "Ngân hàng TMCP Quân Đội (MB Bank)",
                ["SePay:AccountNumber"] = "0909123456888",
                ["SePay:AccountHolder"] = "NGUYEN THI LAN",
                ["SePay:QrBaseUrl"] = "https://qr.sepay.vn/img",
                ["SePay:QrTemplate"] = "compact",
                ["Frontend:BaseUrl"] = "https://mbhms.vercel.app"
            })
            .Build();

        var priceService = new UtilityPriceService(db, currentUser, new UpdateUtilityPricesRequestValidator());
        return new InvoiceService(
            db,
            currentUser,
            clock,
            priceService,
            emailService,
            config,
            NullLogger<InvoiceService>.Instance,
            new GenerateMonthlyInvoicesRequestValidator(),
            new UpsertInvoiceExtraFeeRequestValidator(),
            new SendInvoicesBatchRequestValidator(),
            new MarkCashPaidRequestValidator());
    }

    private sealed record SeedInfo(
        Guid OwnerId,
        Guid ManagerAId,
        Guid TenantAUserId,
        Guid TenantBUserId,
        Guid BuildingAId,
        Guid BuildingBId,
        Guid SentInvoiceAId,
        Guid DraftInvoiceAId,
        Guid OverdueInvoiceBId);

    private static async Task<SeedInfo> SeedAsync(AppDbContext db)
    {
        var ownerId = Guid.NewGuid();
        var managerAId = Guid.NewGuid();
        var tenantAUserId = Guid.NewGuid();
        var tenantBUserId = Guid.NewGuid();

        db.Users.AddRange(
            new User { Id = ownerId, Email = "owner@mbhms.vn", FullName = "Chủ Nhà", PhoneNumber = "0901000001", PasswordHash = "h", Role = UserRole.Owner, IsActive = true },
            new User { Id = managerAId, Email = "mgr-a@mbhms.vn", FullName = "Quản Lý A", PhoneNumber = "0901000002", PasswordHash = "h", Role = UserRole.Manager, IsActive = true },
            new User { Id = tenantAUserId, Email = "an@tenant.vn", FullName = "Nguyễn Văn An", PhoneNumber = "0901000003", PasswordHash = "h", Role = UserRole.Tenant, IsActive = true },
            new User { Id = tenantBUserId, Email = "binh@tenant.vn", FullName = "Trần Thị Bình", PhoneNumber = "0901000004", PasswordHash = "h", Role = UserRole.Tenant, IsActive = true });

        var buildingAId = Guid.NewGuid();
        var buildingBId = Guid.NewGuid();
        db.Buildings.AddRange(
            new Building { Id = buildingAId, Name = "Dãy A", Address = "HN", TotalRooms = 10, ManagerId = managerAId },
            new Building { Id = buildingBId, Name = "Dãy B", Address = "HN", TotalRooms = 10, ManagerId = ownerId });

        var roomAId = Guid.NewGuid();
        var roomBId = Guid.NewGuid();
        db.Rooms.AddRange(
            new Room { Id = roomAId, BuildingId = buildingAId, RoomNumber = "A102", RoomType = RoomType.Double, MaxOccupants = 2, BasePrice = 3_000_000m, Status = RoomStatus.Occupied },
            new Room { Id = roomBId, BuildingId = buildingBId, RoomNumber = "B201", RoomType = RoomType.Single, MaxOccupants = 1, BasePrice = 2_800_000m, Status = RoomStatus.Occupied });

        var tenantAId = Guid.NewGuid();
        var tenantBId = Guid.NewGuid();
        db.Tenants.AddRange(
            new Tenant { Id = tenantAId, UserId = tenantAUserId, FullName = "Nguyễn Văn An", PhoneNumber = "0901000003", Email = "an@tenant.vn", IdentityNumber = "001200000201" },
            new Tenant { Id = tenantBId, UserId = tenantBUserId, FullName = "Trần Thị Bình", PhoneNumber = "0901000004", Email = "binh@tenant.vn", IdentityNumber = "001200000202" });

        var contractAId = Guid.NewGuid();
        var contractBId = Guid.NewGuid();
        db.Contracts.AddRange(
            new Contract { Id = contractAId, ContractCode = "HD-A102-202609", RoomId = roomAId, RepresentativeTenantId = tenantAId, StartDate = new DateOnly(2026, 9, 1), EndDate = new DateOnly(2027, 8, 31), MonthlyRent = 3_000_000m, DepositAmount = 3_000_000m, VehicleCount = 2, Status = ContractStatus.Active },
            new Contract { Id = contractBId, ContractCode = "HD-B201-202609", RoomId = roomBId, RepresentativeTenantId = tenantBId, StartDate = new DateOnly(2026, 9, 1), EndDate = new DateOnly(2027, 8, 31), MonthlyRent = 2_800_000m, DepositAmount = 2_800_000m, VehicleCount = 1, Status = ContractStatus.Active });

        var sentAId = Guid.NewGuid();
        var draftAId = Guid.NewGuid();
        var overdueBId = Guid.NewGuid();

        db.Invoices.AddRange(
            new Invoice
            {
                Id = sentAId,
                InvoiceCode = "HD202611A102",
                ContractId = contractAId,
                RoomId = roomAId,
                BillingMonth = "2026-11",
                RoomPriceSnapshot = 3_000_000m,
                ElectricityAmount = 350_000m,
                TotalAmount = 3_350_000m,
                Status = InvoiceStatus.Sent,
                DueDate = new DateOnly(2026, 12, 5)
            },
            new Invoice
            {
                Id = draftAId,
                InvoiceCode = "HD202612A102",
                ContractId = contractAId,
                RoomId = roomAId,
                BillingMonth = "2026-12",
                RoomPriceSnapshot = 3_000_000m,
                TotalAmount = 3_000_000m,
                Status = InvoiceStatus.Draft,
                DueDate = new DateOnly(2027, 1, 5)
            },
            new Invoice
            {
                Id = overdueBId,
                InvoiceCode = "HD202610B201",
                ContractId = contractBId,
                RoomId = roomBId,
                BillingMonth = "2026-10",
                RoomPriceSnapshot = 2_800_000m,
                TotalAmount = 3_120_000m,
                Status = InvoiceStatus.Overdue,
                DueDate = new DateOnly(2026, 11, 5)
            });

        await db.SaveChangesAsync();

        return new SeedInfo(ownerId, managerAId, tenantAUserId, tenantBUserId, buildingAId, buildingBId, sentAId, draftAId, overdueBId);
    }

    [Fact]
    public async Task GetInvoiceQr_ForSentInvoice_ReturnsExactSePayVietQrUrlAndBankMetadata()
    {
        var dbName = Guid.NewGuid().ToString();
        var clock = new FakeClock();
        var ownerUser = new FakeCurrentUserService { UserId = Guid.NewGuid(), Role = UserRole.Owner };
        await using var db = CreateDb(dbName, clock, ownerUser);
        var seed = await SeedAsync(db);

        var service = CreateService(db, ownerUser, clock, new RecordingEmailService());
        var qr = await service.GetInvoiceQrAsync(seed.SentInvoiceAId);

        Assert.Equal("HD202611A102", qr.InvoiceCode);
        Assert.Equal("SENT", qr.Status);
        Assert.Equal(3_350_000m, qr.TotalAmount);
        Assert.Equal("MBBank", qr.BankCode);
        Assert.Equal("Ngân hàng TMCP Quân Đội (MB Bank)", qr.BankName);
        Assert.Equal("0909123456888", qr.AccountNumber);
        Assert.Equal("NGUYEN THI LAN", qr.AccountHolder);
        Assert.Equal("HD202611A102", qr.TransferContent);
        Assert.Equal(
            "https://qr.sepay.vn/img?acc=0909123456888&bank=MBBank&amount=3350000&des=HD202611A102&template=compact",
            qr.QrImageUrl);
        Assert.Null(qr.PaidAt);
    }

    [Theory]
    [InlineData(InvoiceStatus.Draft)]
    [InlineData(InvoiceStatus.Cancelled)]
    public async Task GetInvoiceQr_ForDraftOrCancelledInvoice_ThrowsFR25BusinessRuleException(InvoiceStatus status)
    {
        var dbName = Guid.NewGuid().ToString();
        var clock = new FakeClock();
        var ownerUser = new FakeCurrentUserService { UserId = Guid.NewGuid(), Role = UserRole.Owner };
        await using var db = CreateDb(dbName, clock, ownerUser);
        var seed = await SeedAsync(db);

        var inv = await db.Invoices.IgnoreQueryFilters().SingleAsync(i => i.Id == seed.DraftInvoiceAId);
        inv.Status = status;
        await db.SaveChangesAsync();

        var service = CreateService(db, ownerUser, clock, new RecordingEmailService());
        var ex = await Assert.ThrowsAsync<BusinessRuleException>(() => service.GetInvoiceQrAsync(seed.DraftInvoiceAId));
        Assert.Equal("FR-25", ex.RuleCode);
    }

    [Fact]
    public async Task GetInvoiceQr_EnforcesTenantAndManagerBR14AccessScope()
    {
        var dbName = Guid.NewGuid().ToString();
        var clock = new FakeClock();
        var ownerUser = new FakeCurrentUserService { UserId = Guid.NewGuid(), Role = UserRole.Owner };

        SeedInfo seed;
        await using (var seedDb = CreateDb(dbName, clock, ownerUser))
        {
            seed = await SeedAsync(seedDb);
        }

        // Tenant A đọc được QR hóa đơn SENT của mình, nhận 404 với DRAFT của mình, nhận 403 với phòng B
        var tenantA = new FakeCurrentUserService { UserId = seed.TenantAUserId, Role = UserRole.Tenant };
        await using (var tDb = CreateDb(dbName, clock, tenantA))
        {
            var tService = CreateService(tDb, tenantA, clock, new RecordingEmailService());
            var ownQr = await tService.GetInvoiceQrAsync(seed.SentInvoiceAId);
            Assert.Equal("HD202611A102", ownQr.InvoiceCode);

            await Assert.ThrowsAsync<NotFoundException>(() => tService.GetInvoiceQrAsync(seed.DraftInvoiceAId));
            await Assert.ThrowsAsync<ForbiddenAccessException>(() => tService.GetInvoiceQrAsync(seed.OverdueInvoiceBId));
        }

        // Manager A đọc được QR Dãy A, bị chặn 403 Dãy B
        var managerA = new FakeCurrentUserService
        {
            UserId = seed.ManagerAId,
            Role = UserRole.Manager,
            AssignedBuildingIds = new[] { seed.BuildingAId }
        };
        await using (var mDb = CreateDb(dbName, clock, managerA))
        {
            var mService = CreateService(mDb, managerA, clock, new RecordingEmailService());
            var qrA = await mService.GetInvoiceQrAsync(seed.SentInvoiceAId);
            Assert.Equal("HD202611A102", qrA.InvoiceCode);

            await Assert.ThrowsAsync<ForbiddenAccessException>(() => mService.GetInvoiceQrAsync(seed.OverdueInvoiceBId));
        }
    }

    [Fact]
    public async Task MarkCashPaid_FromSentAndOverdue_PersistsTransactionNotificationAuditAndSendsReceiptEmail()
    {
        var dbName = Guid.NewGuid().ToString();
        var clock = new FakeClock();
        var ownerId = Guid.NewGuid();
        var ownerUser = new FakeCurrentUserService { UserId = ownerId, Email = "owner@mbhms.vn", Role = UserRole.Owner };
        await using var db = CreateDb(dbName, clock, ownerUser);
        var seed = await SeedAsync(db);
        var emailSpy = new RecordingEmailService();

        var service = CreateService(db, ownerUser, clock, emailSpy);

        // 1. Từ SENT -> PAID
        var resA = await service.MarkCashPaidAsync(seed.SentInvoiceAId, new MarkCashPaidRequestDto
        {
            Note = "Thu tiền mặt trực tiếp tại phòng A102"
        });

        Assert.Equal("PAID", resA.Status);
        Assert.Equal("CASH", resA.PaymentMethod);
        Assert.Equal(3_350_000m, resA.TotalAmount);
        Assert.Equal(clock.NowOffset, resA.PaidAt);
        Assert.StartsWith("CASH-HD202611A102-", resA.ExternalTransactionId);
        Assert.True(resA.NotificationCreated);
        Assert.True(resA.EmailSent);

        // 2. Từ OVERDUE -> PAID
        var resB = await service.MarkCashPaidAsync(seed.OverdueInvoiceBId, new MarkCashPaidRequestDto());
        Assert.Equal("PAID", resB.Status);
        Assert.Equal(3_120_000m, resB.TotalAmount);

        // Xác minh PaymentTransactions
        var txA = await db.PaymentTransactions.IgnoreQueryFilters().SingleAsync(t => t.InvoiceId == seed.SentInvoiceAId);
        Assert.Equal(PaymentMethod.Cash, txA.PaymentMethod);
        Assert.Equal(3_350_000m, txA.Amount);
        Assert.NotNull(txA.GatewayResponsePayload);
        using var jsonDoc = JsonDocument.Parse(txA.GatewayResponsePayload!);
        Assert.Equal("Thu tiền mặt trực tiếp tại phòng A102", jsonDoc.RootElement.GetProperty("note").GetString());

        // Xác minh Notifications In-app
        var notifs = await db.Notifications.IgnoreQueryFilters().ToListAsync();
        Assert.Equal(2, notifs.Count);
        Assert.All(notifs, n => Assert.Equal(NotificationType.Invoice, n.Type));

        // Xác minh Email biên lai
        Assert.Equal(2, emailSpy.Sent.Count);
        Assert.Contains("3.350.000₫", emailSpy.Sent[0].Body);
        Assert.Contains("Tiền mặt", emailSpy.Sent[0].Body);

        // Xác minh AuditLogs UPDATE
        var audits = await db.AuditLogs
            .IgnoreQueryFilters()
            .Where(a => a.EntityName == nameof(Invoice) && a.Action == AuditAction.Update)
            .ToListAsync();
        Assert.Equal(2, audits.Count);
    }

    [Fact]
    public async Task MarkCashPaid_WhenEmailFails_StillPersistsPaidStatusAndTransaction()
    {
        var dbName = Guid.NewGuid().ToString();
        var clock = new FakeClock();
        var ownerUser = new FakeCurrentUserService { UserId = Guid.NewGuid(), Role = UserRole.Owner };
        await using var db = CreateDb(dbName, clock, ownerUser);
        var seed = await SeedAsync(db);
        var emailSpy = new RecordingEmailService { ShouldFail = true };

        var service = CreateService(db, ownerUser, clock, emailSpy);
        var res = await service.MarkCashPaidAsync(seed.SentInvoiceAId, new MarkCashPaidRequestDto());

        Assert.Equal("PAID", res.Status);
        Assert.False(res.EmailSent);
        Assert.NotNull(res.EmailWarning);

        var saved = await db.Invoices.IgnoreQueryFilters().SingleAsync(i => i.Id == seed.SentInvoiceAId);
        Assert.Equal(InvoiceStatus.Paid, saved.Status);
        Assert.Equal(1, await db.PaymentTransactions.IgnoreQueryFilters().CountAsync());
    }

    [Theory]
    [InlineData(InvoiceStatus.Draft)]
    [InlineData(InvoiceStatus.Paid)]
    [InlineData(InvoiceStatus.Cancelled)]
    public async Task MarkCashPaid_NonPayableStatus_ThrowsFR25BusinessRuleException(InvoiceStatus status)
    {
        var dbName = Guid.NewGuid().ToString();
        var clock = new FakeClock();
        var ownerUser = new FakeCurrentUserService { UserId = Guid.NewGuid(), Role = UserRole.Owner };
        await using var db = CreateDb(dbName, clock, ownerUser);
        var seed = await SeedAsync(db);

        var inv = await db.Invoices.IgnoreQueryFilters().SingleAsync(i => i.Id == seed.DraftInvoiceAId);
        inv.Status = status;
        await db.SaveChangesAsync();

        var service = CreateService(db, ownerUser, clock, new RecordingEmailService());
        var ex = await Assert.ThrowsAsync<BusinessRuleException>(() =>
            service.MarkCashPaidAsync(seed.DraftInvoiceAId, new MarkCashPaidRequestDto()));
        Assert.Equal("FR-25", ex.RuleCode);
    }

    [Fact]
    public async Task MarkCashPaid_ManagerBR14ScopeAndTenant403Guard()
    {
        var dbName = Guid.NewGuid().ToString();
        var clock = new FakeClock();
        var ownerUser = new FakeCurrentUserService { UserId = Guid.NewGuid(), Role = UserRole.Owner };

        SeedInfo seed;
        await using (var seedDb = CreateDb(dbName, clock, ownerUser))
        {
            seed = await SeedAsync(seedDb);
        }

        // Tenant bị chặn 403
        var tenantA = new FakeCurrentUserService { UserId = seed.TenantAUserId, Role = UserRole.Tenant };
        await using (var tDb = CreateDb(dbName, clock, tenantA))
        {
            var tService = CreateService(tDb, tenantA, clock, new RecordingEmailService());
            await Assert.ThrowsAsync<ForbiddenAccessException>(() =>
                tService.MarkCashPaidAsync(seed.SentInvoiceAId, new MarkCashPaidRequestDto()));
        }

        // Manager A thu được tiền mặt Dãy A, bị chặn 403 Dãy B
        var managerA = new FakeCurrentUserService
        {
            UserId = seed.ManagerAId,
            Role = UserRole.Manager,
            AssignedBuildingIds = new[] { seed.BuildingAId }
        };
        await using (var mDb = CreateDb(dbName, clock, managerA))
        {
            var mService = CreateService(mDb, managerA, clock, new RecordingEmailService());
            var okRes = await mService.MarkCashPaidAsync(seed.SentInvoiceAId, new MarkCashPaidRequestDto());
            Assert.Equal("PAID", okRes.Status);

            await Assert.ThrowsAsync<ForbiddenAccessException>(() =>
                mService.MarkCashPaidAsync(seed.OverdueInvoiceBId, new MarkCashPaidRequestDto()));
        }
    }

    [Fact]
    public async Task MarkCashPaid_NoteExceeding500Chars_ThrowsValidationException()
    {
        var dbName = Guid.NewGuid().ToString();
        var clock = new FakeClock();
        var ownerUser = new FakeCurrentUserService { UserId = Guid.NewGuid(), Role = UserRole.Owner };
        await using var db = CreateDb(dbName, clock, ownerUser);
        var seed = await SeedAsync(db);

        var service = CreateService(db, ownerUser, clock, new RecordingEmailService());
        await Assert.ThrowsAsync<ValidationException>(() =>
            service.MarkCashPaidAsync(seed.SentInvoiceAId, new MarkCashPaidRequestDto
            {
                Note = new string('A', 501)
            }));
    }

    [Fact]
    public void EmailTemplateBuilder_BuildPaymentReceiptEmail_EncodesHtmlAndFormatsDetails()
    {
        var (subject, html) = EmailTemplateBuilder.BuildPaymentReceiptEmail(
            recipientName: "Nguyễn <Test> An",
            invoiceCode: "HD202611A102",
            billingMonth: "2026-11",
            roomNumber: "A102",
            buildingName: "Dãy A",
            totalAmount: 3_350_000m,
            paymentMethodLabel: "Chuyển khoản VietQR",
            paidAt: new DateTimeOffset(2026, 12, 2, 20, 15, 0, TimeSpan.FromHours(7)),
            note: "Đối soát tự động <SePay>",
            actionUrl: "https://mbhms.vercel.app/my-invoices");

        Assert.Contains("HD202611A102", subject);
        Assert.Contains("Nguyễn &lt;Test&gt; An", html);
        Assert.Contains("3.350.000₫", html);
        Assert.Contains("Chuyển khoản VietQR", html);
        Assert.Contains("20:15 ngày 02/12/2026", html);
        Assert.Contains("&lt;SePay&gt;", html);
        Assert.DoesNotContain("<SePay>", html);
    }
}
