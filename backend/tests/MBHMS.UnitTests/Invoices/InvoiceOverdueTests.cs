using MBHMS.Application.Common.Interfaces;
using MBHMS.Domain.Common;
using MBHMS.Domain.Entities;
using MBHMS.Domain.Enums;
using MBHMS.Domain.Exceptions;
using MBHMS.Infrastructure.Persistence;
using MBHMS.Infrastructure.Persistence.Interceptors;
using MBHMS.Infrastructure.Services;
using MBHMS.WebApi.BackgroundServices;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging.Abstractions;
using Xunit;

namespace MBHMS.UnitTests.Invoices;

public class InvoiceOverdueTests
{
    private sealed class FakeClock : IDateTimeProvider
    {
        public DateTimeOffset Current { get; set; } = new(2026, 12, 6, 0, 5, 0, TimeSpan.FromHours(7));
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
        public bool IsAuthenticated => UserId.HasValue;
        public bool IsOwner => Role == UserRole.Owner;
        public bool IsManager => Role == UserRole.Manager;
        public bool IsTenant => Role == UserRole.Tenant;

        public static FakeCurrentUserService SystemJob() => new();
        public static FakeCurrentUserService Owner(Guid id) => new() { UserId = id, Email = "owner@mbhms.vn", Role = UserRole.Owner };
        public static FakeCurrentUserService Manager(Guid id, params Guid[] buildingIds) => new()
        {
            UserId = id,
            Email = "manager@mbhms.vn",
            Role = UserRole.Manager,
            AssignedBuildingIds = buildingIds
        };
        public static FakeCurrentUserService Tenant(Guid id, string email = "tenant@mbhms.vn") => new()
        {
            UserId = id,
            Email = email,
            Role = UserRole.Tenant
        };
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

    private static InvoiceOverdueService CreateService(
        AppDbContext db,
        ICurrentUserService currentUser,
        IDateTimeProvider clock,
        IEmailService emailService)
    {
        var config = new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["App:FrontendUrl"] = "https://mbhms.vercel.app"
            })
            .Build();

        return new InvoiceOverdueService(
            db,
            currentUser,
            clock,
            emailService,
            config,
            NullLogger<InvoiceOverdueService>.Instance);
    }

    private sealed record SeedResult(
        Guid OwnerId,
        Guid ManagerAId,
        Guid ManagerBId,
        Guid BuildingAId,
        Guid BuildingBId,
        Guid TenantAUserId,
        Guid TenantBUserId,
        Guid InvoiceAId,
        Guid InvoiceBId);

    private static async Task<SeedResult> SeedScenarioAsync(
        AppDbContext db,
        InvoiceStatus invoiceAStatus = InvoiceStatus.Sent,
        DateOnly? invoiceADueDate = null,
        bool includeTenantAAccount = true,
        InvoiceStatus invoiceBStatus = InvoiceStatus.Overdue,
        DateOnly? invoiceBDueDate = null)
    {
        var ownerId = Guid.CreateVersion7();
        var managerAId = Guid.CreateVersion7();
        var managerBId = Guid.CreateVersion7();
        var tenantAUserId = Guid.CreateVersion7();
        var tenantBUserId = Guid.CreateVersion7();

        var owner = new User
        {
            Id = ownerId,
            Email = "owner@mbhms.vn",
            PasswordHash = "$2a$11$hash",
            FullName = "Chị Lan",
            PhoneNumber = "0909000001",
            Role = UserRole.Owner,
            IsActive = true
        };
        var managerA = new User
        {
            Id = managerAId,
            Email = "managerA@mbhms.vn",
            PasswordHash = "$2a$11$hash",
            FullName = "Quản lý Dãy A",
            PhoneNumber = "0909000002",
            Role = UserRole.Manager,
            IsActive = true
        };
        var managerB = new User
        {
            Id = managerBId,
            Email = "managerB@mbhms.vn",
            PasswordHash = "$2a$11$hash",
            FullName = "Quản lý Dãy B",
            PhoneNumber = "0909000003",
            Role = UserRole.Manager,
            IsActive = true
        };
        var tenantBUser = new User
        {
            Id = tenantBUserId,
            Email = "tenantB@mbhms.vn",
            PasswordHash = "$2a$11$hash",
            FullName = "Trần Thị B",
            PhoneNumber = "0988000002",
            Role = UserRole.Tenant,
            IsActive = true
        };

        var users = new List<User> { owner, managerA, managerB, tenantBUser };
        if (includeTenantAAccount)
        {
            users.Add(new User
            {
                Id = tenantAUserId,
                Email = "tenantA@mbhms.vn",
                PasswordHash = "$2a$11$hash",
                FullName = "Nguyễn Văn A",
                PhoneNumber = "0988000001",
                Role = UserRole.Tenant,
                IsActive = true
            });
        }

        var buildingA = new Building
        {
            Id = Guid.CreateVersion7(),
            Name = "Dãy A",
            Address = "123 Lý Thường Kiệt",
            ManagerId = managerAId
        };
        var buildingB = new Building
        {
            Id = Guid.CreateVersion7(),
            Name = "Dãy B",
            Address = "456 Nguyễn Huệ",
            ManagerId = managerBId
        };

        var roomA = new Room
        {
            Id = Guid.CreateVersion7(),
            BuildingId = buildingA.Id,
            RoomNumber = "A101",
            RoomType = RoomType.Double,
            MaxOccupants = 2,
            BasePrice = 2500000m,
            Status = RoomStatus.Occupied
        };
        var roomB = new Room
        {
            Id = Guid.CreateVersion7(),
            BuildingId = buildingB.Id,
            RoomNumber = "B201",
            RoomType = RoomType.Single,
            MaxOccupants = 1,
            BasePrice = 2000000m,
            Status = RoomStatus.Occupied
        };

        var tenantA = new Tenant
        {
            Id = Guid.CreateVersion7(),
            UserId = includeTenantAAccount ? tenantAUserId : null,
            FullName = "Nguyễn Văn A",
            PhoneNumber = "0988000001",
            IdentityNumber = "079200000001"
        };
        var tenantB = new Tenant
        {
            Id = Guid.CreateVersion7(),
            UserId = tenantBUserId,
            FullName = "Trần Thị B",
            PhoneNumber = "0988000002",
            IdentityNumber = "079200000002"
        };

        var contractA = new Contract
        {
            Id = Guid.CreateVersion7(),
            ContractCode = "HD-A101-202611",
            RoomId = roomA.Id,
            RepresentativeTenantId = tenantA.Id,
            StartDate = new DateOnly(2026, 1, 1),
            EndDate = new DateOnly(2026, 12, 31),
            MonthlyRent = 2500000m,
            DepositAmount = 2500000m,
            VehicleCount = 1,
            Status = ContractStatus.Active
        };
        var contractB = new Contract
        {
            Id = Guid.CreateVersion7(),
            ContractCode = "HD-B201-202611",
            RoomId = roomB.Id,
            RepresentativeTenantId = tenantB.Id,
            StartDate = new DateOnly(2026, 1, 1),
            EndDate = new DateOnly(2026, 12, 31),
            MonthlyRent = 2000000m,
            DepositAmount = 2000000m,
            VehicleCount = 1,
            Status = ContractStatus.Active
        };

        var invoiceA = new Invoice
        {
            Id = Guid.CreateVersion7(),
            InvoiceCode = "HD202611A101",
            ContractId = contractA.Id,
            RoomId = roomA.Id,
            BillingMonth = "2026-11",
            DueDate = invoiceADueDate ?? new DateOnly(2026, 12, 5),
            RoomPriceSnapshot = 2500000m,
            ElectricityUsageKwh = 100,
            ElectricityPriceSnapshot = 3500m,
            ElectricityAmount = 350000m,
            WaterOccupantsCount = 2,
            WaterPriceSnapshot = 100000m,
            WaterAmount = 200000m,
            InternetOccupantsCount = 2,
            InternetPriceSnapshot = 50000m,
            InternetAmount = 100000m,
            WastePriceSnapshot = 20000m,
            WasteAmount = 20000m,
            VehicleCountSnapshot = 1,
            ParkingPriceSnapshot = 100000m,
            ParkingAmount = 100000m,
            ExtraFeesAmount = 0m,
            TotalAmount = 3270000m,
            Status = invoiceAStatus
        };

        var invoiceB = new Invoice
        {
            Id = Guid.CreateVersion7(),
            InvoiceCode = "HD202610B201",
            ContractId = contractB.Id,
            RoomId = roomB.Id,
            BillingMonth = "2026-10",
            DueDate = invoiceBDueDate ?? new DateOnly(2026, 11, 5),
            RoomPriceSnapshot = 2000000m,
            ElectricityUsageKwh = 50,
            ElectricityPriceSnapshot = 3500m,
            ElectricityAmount = 175000m,
            WaterOccupantsCount = 1,
            WaterPriceSnapshot = 100000m,
            WaterAmount = 100000m,
            InternetOccupantsCount = 1,
            InternetPriceSnapshot = 50000m,
            InternetAmount = 50000m,
            WastePriceSnapshot = 20000m,
            WasteAmount = 20000m,
            VehicleCountSnapshot = 1,
            ParkingPriceSnapshot = 100000m,
            ParkingAmount = 100000m,
            ExtraFeesAmount = 0m,
            TotalAmount = 2445000m,
            Status = invoiceBStatus
        };

        db.Users.AddRange(users);
        db.Buildings.AddRange(buildingA, buildingB);
        db.Rooms.AddRange(roomA, roomB);
        db.Tenants.AddRange(tenantA, tenantB);
        db.Contracts.AddRange(contractA, contractB);
        db.Invoices.AddRange(invoiceA, invoiceB);
        await db.SaveChangesAsync();

        return new SeedResult(
            ownerId,
            managerAId,
            managerBId,
            buildingA.Id,
            buildingB.Id,
            tenantAUserId,
            tenantBUserId,
            invoiceA.Id,
            invoiceB.Id);
    }

    // 1. Tính lịch chạy 00:05 UTC+7 hàng ngày
    [Fact]
    public void CalculateDelayUntilNextRun_ComputesExactNext0005UtcPlus7()
    {
        var beforeTarget = new DateTimeOffset(2026, 12, 6, 0, 1, 0, TimeSpan.FromHours(7));
        var delayBefore = InvoiceOverdueBackgroundService.CalculateDelayUntilNextRun(beforeTarget);
        Assert.Equal(TimeSpan.FromMinutes(4), delayBefore);

        var afterTarget = new DateTimeOffset(2026, 12, 6, 0, 10, 0, TimeSpan.FromHours(7));
        var delayAfter = InvoiceOverdueBackgroundService.CalculateDelayUntilNextRun(afterTarget);
        Assert.Equal(TimeSpan.FromHours(23) + TimeSpan.FromMinutes(55), delayAfter);
    }

    // 2. Biên BR-08: 23:59 ngày 05 vẫn còn trong hạn -> KHÔNG chuyển OVERDUE
    [Fact]
    public async Task ProcessOverdueInvoicesAsync_OnDueDateAt2359_DoesNotMarkOverdue()
    {
        var clock = new FakeClock { Current = new DateTimeOffset(2026, 12, 5, 23, 59, 59, TimeSpan.FromHours(7)) };
        await using var db = CreateDb(nameof(ProcessOverdueInvoicesAsync_OnDueDateAt2359_DoesNotMarkOverdue), clock, FakeCurrentUserService.SystemJob());
        var seed = await SeedScenarioAsync(
            db,
            invoiceAStatus: InvoiceStatus.Sent,
            invoiceADueDate: new DateOnly(2026, 12, 5),
            invoiceBStatus: InvoiceStatus.Paid,
            invoiceBDueDate: new DateOnly(2026, 12, 5));

        var emailService = new RecordingEmailService();
        var service = CreateService(db, FakeCurrentUserService.SystemJob(), clock, emailService);

        var result = await service.ProcessOverdueInvoicesAsync();

        Assert.Equal(0, result.ScannedCount);
        Assert.Equal(0, result.TransitionedToOverdueCount);
        Assert.Equal(0, result.NotificationsCreated);
        Assert.Empty(emailService.Sent);

        var invoiceA = await db.Invoices.IgnoreQueryFilters().SingleAsync(i => i.Id == seed.InvoiceAId);
        Assert.Equal(InvoiceStatus.Sent, invoiceA.Status);
    }

    // 3. Biên BR-08: 00:05 ngày 06 -> Chuyển SENT -> OVERDUE, giữ nguyên TotalAmount (BR-09), ghi AuditLog null & gửi thông báo/Email
    [Fact]
    public async Task ProcessOverdueInvoicesAsync_AfterDueDateAt0005_TransitionsSentToOverdue_PreservesAmount_WritesAuditLogAndNotifiesAll()
    {
        var clock = new FakeClock { Current = new DateTimeOffset(2026, 12, 6, 0, 5, 0, TimeSpan.FromHours(7)) };
        await using var db = CreateDb(nameof(ProcessOverdueInvoicesAsync_AfterDueDateAt0005_TransitionsSentToOverdue_PreservesAmount_WritesAuditLogAndNotifiesAll), clock, FakeCurrentUserService.SystemJob());
        var seed = await SeedScenarioAsync(
            db,
            invoiceAStatus: InvoiceStatus.Sent,
            invoiceADueDate: new DateOnly(2026, 12, 5),
            invoiceBStatus: InvoiceStatus.Paid,
            invoiceBDueDate: new DateOnly(2026, 11, 5));

        var emailService = new RecordingEmailService();
        var service = CreateService(db, FakeCurrentUserService.SystemJob(), clock, emailService);

        var result = await service.ProcessOverdueInvoicesAsync();

        Assert.Equal(1, result.ScannedCount);
        Assert.Equal(1, result.TransitionedToOverdueCount);
        Assert.Contains("HD202611A101", result.TransitionedInvoiceCodes);
        Assert.Equal(3, result.NotificationsCreated); // Tenant A + Owner + Manager A
        Assert.Equal(1, result.EmailsSent);
        Assert.Single(emailService.Sent);
        Assert.Equal("tenantA@mbhms.vn", emailService.Sent[0].To);

        var invoiceA = await db.Invoices.IgnoreQueryFilters().SingleAsync(i => i.Id == seed.InvoiceAId);
        Assert.Equal(InvoiceStatus.Overdue, invoiceA.Status);
        Assert.Equal(3270000m, invoiceA.TotalAmount); // BR-09: Không cộng lãi phạt

        var auditLog = await db.AuditLogs.IgnoreQueryFilters()
            .Where(a => a.EntityName == "Invoice" && a.EntityId == seed.InvoiceAId && a.Action == AuditAction.Update)
            .OrderByDescending(a => a.Timestamp)
            .FirstOrDefaultAsync();
        Assert.NotNull(auditLog);
        Assert.Null(auditLog!.PerformedByUserId);
        Assert.Contains("Overdue", auditLog.NewValues ?? string.Empty);
    }

    // 4. State Machine FR-27: Không bao giờ chuyển DRAFT, PAID, CANCELLED sang OVERDUE
    [Fact]
    public async Task ProcessOverdueInvoicesAsync_PreservesDraftPaidAndCancelledStates()
    {
        var clock = new FakeClock { Current = new DateTimeOffset(2026, 12, 10, 0, 5, 0, TimeSpan.FromHours(7)) };
        await using var db = CreateDb(nameof(ProcessOverdueInvoicesAsync_PreservesDraftPaidAndCancelledStates), clock, FakeCurrentUserService.SystemJob());
        var seed = await SeedScenarioAsync(
            db,
            invoiceAStatus: InvoiceStatus.Draft,
            invoiceADueDate: new DateOnly(2026, 12, 5),
            invoiceBStatus: InvoiceStatus.Paid,
            invoiceBDueDate: new DateOnly(2026, 12, 5));

        // Bổ sung thêm 1 hóa đơn CANCELLED quá hạn
        var invoiceA = await db.Invoices.IgnoreQueryFilters().SingleAsync(i => i.Id == seed.InvoiceAId);
        var cancelledInvoice = new Invoice
        {
            Id = Guid.CreateVersion7(),
            InvoiceCode = "HD202609A101",
            ContractId = invoiceA.ContractId,
            RoomId = invoiceA.RoomId,
            BillingMonth = "2026-09",
            DueDate = new DateOnly(2026, 10, 5),
            TotalAmount = 3000000m,
            Status = InvoiceStatus.Cancelled
        };
        db.Invoices.Add(cancelledInvoice);
        await db.SaveChangesAsync();

        var emailService = new RecordingEmailService();
        var service = CreateService(db, FakeCurrentUserService.SystemJob(), clock, emailService);

        var result = await service.ProcessOverdueInvoicesAsync();

        Assert.Equal(0, result.ScannedCount);
        Assert.Equal(0, result.TransitionedToOverdueCount);
        Assert.Empty(emailService.Sent);

        Assert.Equal(InvoiceStatus.Draft, (await db.Invoices.IgnoreQueryFilters().SingleAsync(i => i.Id == seed.InvoiceAId)).Status);
        Assert.Equal(InvoiceStatus.Paid, (await db.Invoices.IgnoreQueryFilters().SingleAsync(i => i.Id == seed.InvoiceBId)).Status);
        Assert.Equal(InvoiceStatus.Cancelled, (await db.Invoices.IgnoreQueryFilters().SingleAsync(i => i.Id == cancelledInvoice.Id)).Status);
    }

    // 5. Idempotency: chạy lại Job lần 2 trong cùng ngày không tạo thông báo hay gửi email trùng
    [Fact]
    public async Task ProcessOverdueInvoicesAsync_WhenRunTwiceSameDay_IsIdempotent()
    {
        var clock = new FakeClock { Current = new DateTimeOffset(2026, 12, 6, 0, 5, 0, TimeSpan.FromHours(7)) };
        await using var db = CreateDb(nameof(ProcessOverdueInvoicesAsync_WhenRunTwiceSameDay_IsIdempotent), clock, FakeCurrentUserService.SystemJob());
        await SeedScenarioAsync(
            db,
            invoiceAStatus: InvoiceStatus.Sent,
            invoiceADueDate: new DateOnly(2026, 12, 5),
            invoiceBStatus: InvoiceStatus.Paid,
            invoiceBDueDate: new DateOnly(2026, 11, 5));

        var emailService = new RecordingEmailService();
        var service = CreateService(db, FakeCurrentUserService.SystemJob(), clock, emailService);

        var firstRun = await service.ProcessOverdueInvoicesAsync();
        var secondRun = await service.ProcessOverdueInvoicesAsync();

        Assert.Equal(1, firstRun.TransitionedToOverdueCount);
        Assert.Equal(0, secondRun.TransitionedToOverdueCount);
        Assert.Equal(0, secondRun.Overdue3DayRemindersSentCount);
        Assert.Equal(0, secondRun.NotificationsCreated);
        Assert.Equal(0, secondRun.EmailsSent);
        Assert.Single(emailService.Sent);
    }

    // 6. Nhắc nợ mốc quá hạn >= 3 ngày (FR-37) & chống gửi lặp Idempotent
    [Fact]
    public async Task ProcessOverdueInvoicesAsync_OverdueThreeDaysOrMore_SendsFollowUpReminderOnceIdempotently()
    {
        var clock = new FakeClock { Current = new DateTimeOffset(2026, 12, 8, 0, 5, 0, TimeSpan.FromHours(7)) };
        await using var db = CreateDb(nameof(ProcessOverdueInvoicesAsync_OverdueThreeDaysOrMore_SendsFollowUpReminderOnceIdempotently), clock, FakeCurrentUserService.SystemJob());
        await SeedScenarioAsync(
            db,
            invoiceAStatus: InvoiceStatus.Overdue,
            invoiceADueDate: new DateOnly(2026, 12, 5), // Trễ đúng 3 ngày (08 - 05 = 3)
            invoiceBStatus: InvoiceStatus.Paid,
            invoiceBDueDate: new DateOnly(2026, 11, 5));

        var emailService = new RecordingEmailService();
        var service = CreateService(db, FakeCurrentUserService.SystemJob(), clock, emailService);

        var firstRun = await service.ProcessOverdueInvoicesAsync();
        var secondRun = await service.ProcessOverdueInvoicesAsync();

        Assert.Equal(0, firstRun.TransitionedToOverdueCount);
        Assert.Equal(1, firstRun.Overdue3DayRemindersSentCount);
        Assert.Contains("HD202611A101", firstRun.RemindedInvoiceCodes);
        Assert.Equal(3, firstRun.NotificationsCreated); // Tenant A + Owner + Manager A
        Assert.Equal(1, firstRun.EmailsSent);

        Assert.Equal(0, secondRun.Overdue3DayRemindersSentCount);
        Assert.Equal(0, secondRun.NotificationsCreated);
        Assert.Equal(0, secondRun.EmailsSent);
        Assert.Single(emailService.Sent);
    }

    // 7. Hóa đơn OVERDUE mới trễ 2 ngày chưa tới mốc nhắc nợ 3 ngày
    [Fact]
    public async Task ProcessOverdueInvoicesAsync_OverdueOnlyTwoDays_DoesNotSendThreeDayFollowUp()
    {
        var clock = new FakeClock { Current = new DateTimeOffset(2026, 12, 7, 0, 5, 0, TimeSpan.FromHours(7)) };
        await using var db = CreateDb(nameof(ProcessOverdueInvoicesAsync_OverdueOnlyTwoDays_DoesNotSendThreeDayFollowUp), clock, FakeCurrentUserService.SystemJob());
        await SeedScenarioAsync(
            db,
            invoiceAStatus: InvoiceStatus.Overdue,
            invoiceADueDate: new DateOnly(2026, 12, 5), // Trễ 2 ngày
            invoiceBStatus: InvoiceStatus.Paid,
            invoiceBDueDate: new DateOnly(2026, 11, 5));

        var emailService = new RecordingEmailService();
        var service = CreateService(db, FakeCurrentUserService.SystemJob(), clock, emailService);

        var result = await service.ProcessOverdueInvoicesAsync();

        Assert.Equal(1, result.ScannedCount);
        Assert.Equal(0, result.TransitionedToOverdueCount);
        Assert.Equal(0, result.Overdue3DayRemindersSentCount);
        Assert.Equal(0, result.NotificationsCreated);
        Assert.Empty(emailService.Sent);
    }

    // 8. Chịu lỗi Email: Resend gặp lỗi không rollback trạng thái OVERDUE hay Notifications
    [Fact]
    public async Task ProcessOverdueInvoicesAsync_WhenEmailFails_DoesNotRollbackOverdueOrNotifications()
    {
        var clock = new FakeClock { Current = new DateTimeOffset(2026, 12, 6, 0, 5, 0, TimeSpan.FromHours(7)) };
        await using var db = CreateDb(nameof(ProcessOverdueInvoicesAsync_WhenEmailFails_DoesNotRollbackOverdueOrNotifications), clock, FakeCurrentUserService.SystemJob());
        var seed = await SeedScenarioAsync(
            db,
            invoiceAStatus: InvoiceStatus.Sent,
            invoiceADueDate: new DateOnly(2026, 12, 5),
            invoiceBStatus: InvoiceStatus.Paid,
            invoiceBDueDate: new DateOnly(2026, 11, 5));

        var emailService = new RecordingEmailService { ShouldFail = true };
        var service = CreateService(db, FakeCurrentUserService.SystemJob(), clock, emailService);

        var result = await service.ProcessOverdueInvoicesAsync();

        Assert.Equal(1, result.TransitionedToOverdueCount);
        Assert.Equal(3, result.NotificationsCreated);
        Assert.Equal(0, result.EmailsSent);
        Assert.Equal(1, result.EmailsFailedOrSkipped);

        var invoiceA = await db.Invoices.IgnoreQueryFilters().SingleAsync(i => i.Id == seed.InvoiceAId);
        Assert.Equal(InvoiceStatus.Overdue, invoiceA.Status);
        Assert.Equal(3, await db.Notifications.IgnoreQueryFilters().CountAsync());
    }

    // 9. Khách thuê chưa có tài khoản vẫn chuyển OVERDUE và gửi thông báo cho Owner + Manager
    [Fact]
    public async Task ProcessOverdueInvoicesAsync_WhenTenantHasNoAccount_StillTransitionsAndNotifiesStaff()
    {
        var clock = new FakeClock { Current = new DateTimeOffset(2026, 12, 6, 0, 5, 0, TimeSpan.FromHours(7)) };
        await using var db = CreateDb(nameof(ProcessOverdueInvoicesAsync_WhenTenantHasNoAccount_StillTransitionsAndNotifiesStaff), clock, FakeCurrentUserService.SystemJob());
        var seed = await SeedScenarioAsync(
            db,
            invoiceAStatus: InvoiceStatus.Sent,
            invoiceADueDate: new DateOnly(2026, 12, 5),
            includeTenantAAccount: false,
            invoiceBStatus: InvoiceStatus.Paid,
            invoiceBDueDate: new DateOnly(2026, 11, 5));

        var emailService = new RecordingEmailService();
        var service = CreateService(db, FakeCurrentUserService.SystemJob(), clock, emailService);

        var result = await service.ProcessOverdueInvoicesAsync();

        Assert.Equal(1, result.TransitionedToOverdueCount);
        Assert.Equal(2, result.NotificationsCreated); // Owner + Manager A
        Assert.Equal(0, result.EmailsSent);
        Assert.Equal(1, result.EmailsFailedOrSkipped);

        var invoiceA = await db.Invoices.IgnoreQueryFilters().SingleAsync(i => i.Id == seed.InvoiceAId);
        Assert.Equal(InvoiceStatus.Overdue, invoiceA.Status);
    }

    // 10. GetOverdueInvoicesAsync: sắp xếp theo số ngày trễ giảm dần & khóa BR-14 cho Manager
    [Fact]
    public async Task GetOverdueInvoicesAsync_OrdersByOverdueDaysDescending_AndEnforcesManagerBuildingScope()
    {
        var dbName = nameof(GetOverdueInvoicesAsync_OrdersByOverdueDaysDescending_AndEnforcesManagerBuildingScope);
        var clock = new FakeClock { Current = new DateTimeOffset(2026, 12, 10, 9, 0, 0, TimeSpan.FromHours(7)) };
        var emailService = new RecordingEmailService();

        SeedResult seed;
        await using (var seedDb = CreateDb(dbName, clock, FakeCurrentUserService.SystemJob()))
        {
            seed = await SeedScenarioAsync(
                seedDb,
                invoiceAStatus: InvoiceStatus.Overdue,
                invoiceADueDate: new DateOnly(2026, 12, 5), // Trễ 5 ngày
                invoiceBStatus: InvoiceStatus.Overdue,
                invoiceBDueDate: new DateOnly(2026, 11, 5)); // Trễ 35 ngày
        }

        // Owner thấy đủ 2 dãy, sắp xếp trễ nhiều nhất lên trước (35 ngày -> 5 ngày)
        var ownerUser = FakeCurrentUserService.Owner(seed.OwnerId);
        await using (var ownerDb = CreateDb(dbName, clock, ownerUser))
        {
            var ownerService = CreateService(ownerDb, ownerUser, clock, emailService);
            var ownerItems = await ownerService.GetOverdueInvoicesAsync();

            Assert.Equal(2, ownerItems.Count);
            Assert.Equal("HD202610B201", ownerItems[0].InvoiceCode);
            Assert.Equal(35, ownerItems[0].OverdueDays);
            Assert.Equal("HD202611A101", ownerItems[1].InvoiceCode);
            Assert.Equal(5, ownerItems[1].OverdueDays);
        }

        // Manager Dãy A chỉ thấy Dãy A và bị chặn 403 nếu cố lọc Dãy B
        var managerAUser = FakeCurrentUserService.Manager(seed.ManagerAId, seed.BuildingAId);
        await using (var managerDb = CreateDb(dbName, clock, managerAUser))
        {
            var managerService = CreateService(managerDb, managerAUser, clock, emailService);
            var managerItems = await managerService.GetOverdueInvoicesAsync();

            Assert.Single(managerItems);
            Assert.Equal("HD202611A101", managerItems[0].InvoiceCode);

            await Assert.ThrowsAsync<ForbiddenAccessException>(
                () => managerService.GetOverdueInvoicesAsync(seed.BuildingBId));
        }
    }

    // 11. GetOverdueInvoicesAsync: Tenant chỉ xem được hóa đơn quá hạn của chính mình (FR-14)
    [Fact]
    public async Task GetOverdueInvoicesAsync_TenantSeesOnlyOwnOverdueInvoices()
    {
        var dbName = nameof(GetOverdueInvoicesAsync_TenantSeesOnlyOwnOverdueInvoices);
        var clock = new FakeClock { Current = new DateTimeOffset(2026, 12, 10, 9, 0, 0, TimeSpan.FromHours(7)) };
        var emailService = new RecordingEmailService();

        SeedResult seed;
        await using (var seedDb = CreateDb(dbName, clock, FakeCurrentUserService.SystemJob()))
        {
            seed = await SeedScenarioAsync(
                seedDb,
                invoiceAStatus: InvoiceStatus.Overdue,
                invoiceADueDate: new DateOnly(2026, 12, 5),
                invoiceBStatus: InvoiceStatus.Overdue,
                invoiceBDueDate: new DateOnly(2026, 11, 5));
        }

        var tenantAUser = FakeCurrentUserService.Tenant(seed.TenantAUserId, "tenantA@mbhms.vn");
        await using var tenantDb = CreateDb(dbName, clock, tenantAUser);
        var tenantService = CreateService(tenantDb, tenantAUser, clock, emailService);

        var items = await tenantService.GetOverdueInvoicesAsync();

        Assert.Single(items);
        Assert.Equal("HD202611A101", items[0].InvoiceCode);
        Assert.Equal(5, items[0].OverdueDays);
    }

    // 12. EmailTemplateBuilder.BuildInvoiceOverdueReminderEmail: HTML encode chống XSS & đúng tiền tệ VNĐ
    [Fact]
    public void EmailTemplateBuilder_BuildInvoiceOverdueReminderEmail_EncodesHtmlAndFormatsDetails()
    {
        var (subject, html) = EmailTemplateBuilder.BuildInvoiceOverdueReminderEmail(
            recipientName: "Minh <script>alert(1)</script>",
            invoiceCode: "HD202611A102",
            billingMonth: "2026-11",
            roomNumber: "A102",
            buildingName: "Day A",
            dueDate: new DateOnly(2026, 12, 5),
            overdueDays: 3,
            totalAmount: 3350000m,
            isThreeDayFollowUp: true,
            actionUrl: "https://mbhms.vercel.app/my-invoices");

        Assert.Contains("HD202611A102", subject);
        Assert.Contains("3", subject);
        Assert.Contains("&lt;script&gt;alert(1)&lt;/script&gt;", html);
        Assert.DoesNotContain("<script>", html);
        Assert.Contains("05/12/2026", html);
        Assert.Contains("3.350.000", html);
        Assert.Contains("https://mbhms.vercel.app/my-invoices", html);
    }
}
