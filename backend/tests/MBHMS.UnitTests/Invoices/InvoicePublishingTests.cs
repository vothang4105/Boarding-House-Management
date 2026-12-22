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

public class InvoicePublishingTests
{
    private sealed class FakeClock : IDateTimeProvider
    {
        public DateTimeOffset Current { get; set; } = new(2026, 11, 29, 14, 0, 0, TimeSpan.FromHours(7));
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
        public HashSet<string> FailingRecipients { get; } = new(StringComparer.OrdinalIgnoreCase);
        public bool FailAll { get; set; }

        public Task SendEmailAsync(string to, string subject, string body, bool isHtml = true, CancellationToken cancellationToken = default)
        {
            if (FailAll || FailingRecipients.Contains(to))
            {
                throw new InvalidOperationException($"Simulated SMTP/Resend error for {to}");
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
        Guid TenantA1UserId,
        Guid TenantB1UserId,
        Guid BuildingAId,
        Guid BuildingBId,
        Guid DraftInvoiceA1Id,
        Guid DraftInvoiceA2NoAccountId,
        Guid DraftInvoiceB1Id);

    private static async Task<SeedInfo> SeedAsync(AppDbContext db)
    {
        var ownerId = Guid.NewGuid();
        var managerAId = Guid.NewGuid();
        var tenantA1UserId = Guid.NewGuid();
        var tenantB1UserId = Guid.NewGuid();

        db.Users.AddRange(
            new User { Id = ownerId, Email = "owner@mbhms.vn", FullName = "Chủ Nhà", PhoneNumber = "0901000001", PasswordHash = "h", Role = UserRole.Owner, IsActive = true },
            new User { Id = managerAId, Email = "mgr-a@mbhms.vn", FullName = "Quản Lý A", PhoneNumber = "0901000002", PasswordHash = "h", Role = UserRole.Manager, IsActive = true },
            new User { Id = tenantA1UserId, Email = "an@tenant.vn", FullName = "Nguyễn Văn An", PhoneNumber = "0901000003", PasswordHash = "h", Role = UserRole.Tenant, IsActive = true },
            new User { Id = tenantB1UserId, Email = "binh@tenant.vn", FullName = "Trần Thị Bình", PhoneNumber = "0901000004", PasswordHash = "h", Role = UserRole.Tenant, IsActive = true });

        var buildingAId = Guid.NewGuid();
        var buildingBId = Guid.NewGuid();
        db.Buildings.AddRange(
            new Building { Id = buildingAId, Name = "Dãy A", Address = "HN", TotalRooms = 10, ManagerId = managerAId },
            new Building { Id = buildingBId, Name = "Dãy B", Address = "HN", TotalRooms = 10, ManagerId = ownerId });

        var roomA1Id = Guid.NewGuid();
        var roomA2Id = Guid.NewGuid();
        var roomB1Id = Guid.NewGuid();
        db.Rooms.AddRange(
            new Room { Id = roomA1Id, BuildingId = buildingAId, RoomNumber = "A101", RoomType = RoomType.Double, MaxOccupants = 2, BasePrice = 3_000_000m, Status = RoomStatus.Occupied },
            new Room { Id = roomA2Id, BuildingId = buildingAId, RoomNumber = "A102", RoomType = RoomType.Single, MaxOccupants = 1, BasePrice = 2_600_000m, Status = RoomStatus.Occupied },
            new Room { Id = roomB1Id, BuildingId = buildingBId, RoomNumber = "B201", RoomType = RoomType.Double, MaxOccupants = 2, BasePrice = 3_200_000m, Status = RoomStatus.Occupied });

        var tenantA1Id = Guid.NewGuid();
        var tenantA2Id = Guid.NewGuid();
        var tenantB1Id = Guid.NewGuid();
        db.Tenants.AddRange(
            new Tenant { Id = tenantA1Id, UserId = tenantA1UserId, FullName = "Nguyễn Văn An", PhoneNumber = "0901000003", Email = "an@tenant.vn", IdentityNumber = "001200000101" },
            new Tenant { Id = tenantA2Id, UserId = null, FullName = "Lê Không Email", PhoneNumber = "0901000005", Email = null, IdentityNumber = "001200000102" },
            new Tenant { Id = tenantB1Id, UserId = tenantB1UserId, FullName = "Trần Thị Bình", PhoneNumber = "0901000004", Email = "binh@tenant.vn", IdentityNumber = "001200000103" });

        var contractA1Id = Guid.NewGuid();
        var contractA2Id = Guid.NewGuid();
        var contractB1Id = Guid.NewGuid();
        db.Contracts.AddRange(
            new Contract { Id = contractA1Id, ContractCode = "HD-A101-202609", RoomId = roomA1Id, RepresentativeTenantId = tenantA1Id, StartDate = new DateOnly(2026, 9, 1), EndDate = new DateOnly(2027, 8, 31), MonthlyRent = 3_000_000m, DepositAmount = 3_000_000m, VehicleCount = 2, Status = ContractStatus.Active },
            new Contract { Id = contractA2Id, ContractCode = "HD-A102-202609", RoomId = roomA2Id, RepresentativeTenantId = tenantA2Id, StartDate = new DateOnly(2026, 9, 1), EndDate = new DateOnly(2027, 8, 31), MonthlyRent = 2_600_000m, DepositAmount = 2_600_000m, VehicleCount = 1, Status = ContractStatus.Active },
            new Contract { Id = contractB1Id, ContractCode = "HD-B201-202609", RoomId = roomB1Id, RepresentativeTenantId = tenantB1Id, StartDate = new DateOnly(2026, 9, 1), EndDate = new DateOnly(2027, 8, 31), MonthlyRent = 3_200_000m, DepositAmount = 3_200_000m, VehicleCount = 1, Status = ContractStatus.Active });

        var invA1Id = Guid.NewGuid();
        var invA2Id = Guid.NewGuid();
        var invB1Id = Guid.NewGuid();
        db.Invoices.AddRange(
            new Invoice
            {
                Id = invA1Id,
                InvoiceCode = "HD202611A101",
                ContractId = contractA1Id,
                RoomId = roomA1Id,
                BillingMonth = "2026-11",
                RoomPriceSnapshot = 3_000_000m,
                ElectricityUsageKwh = 100,
                ElectricityPriceSnapshot = 3_500m,
                ElectricityAmount = 350_000m,
                WaterOccupantsCount = 2,
                WaterPriceSnapshot = 100_000m,
                WaterAmount = 200_000m,
                InternetOccupantsCount = 2,
                InternetPriceSnapshot = 50_000m,
                InternetAmount = 100_000m,
                WastePriceSnapshot = 20_000m,
                WasteAmount = 20_000m,
                VehicleCountSnapshot = 2,
                ParkingPriceSnapshot = 100_000m,
                ParkingAmount = 200_000m,
                ExtraFeesAmount = 50_000m,
                TotalAmount = 3_920_000m,
                Status = InvoiceStatus.Draft,
                DueDate = new DateOnly(2026, 12, 5)
            },
            new Invoice
            {
                Id = invA2Id,
                InvoiceCode = "HD202611A102",
                ContractId = contractA2Id,
                RoomId = roomA2Id,
                BillingMonth = "2026-11",
                RoomPriceSnapshot = 2_600_000m,
                ElectricityUsageKwh = 60,
                ElectricityPriceSnapshot = 3_500m,
                ElectricityAmount = 210_000m,
                WaterOccupantsCount = 1,
                WaterPriceSnapshot = 100_000m,
                WaterAmount = 100_000m,
                InternetOccupantsCount = 1,
                InternetPriceSnapshot = 50_000m,
                InternetAmount = 50_000m,
                WastePriceSnapshot = 20_000m,
                WasteAmount = 20_000m,
                VehicleCountSnapshot = 1,
                ParkingPriceSnapshot = 100_000m,
                ParkingAmount = 100_000m,
                ExtraFeesAmount = 0m,
                TotalAmount = 3_080_000m,
                Status = InvoiceStatus.Draft,
                DueDate = new DateOnly(2026, 12, 5)
            },
            new Invoice
            {
                Id = invB1Id,
                InvoiceCode = "HD202611B201",
                ContractId = contractB1Id,
                RoomId = roomB1Id,
                BillingMonth = "2026-11",
                RoomPriceSnapshot = 3_200_000m,
                ElectricityUsageKwh = 80,
                ElectricityPriceSnapshot = 3_500m,
                ElectricityAmount = 280_000m,
                WaterOccupantsCount = 1,
                WaterPriceSnapshot = 100_000m,
                WaterAmount = 100_000m,
                InternetOccupantsCount = 1,
                InternetPriceSnapshot = 50_000m,
                InternetAmount = 50_000m,
                WastePriceSnapshot = 20_000m,
                WasteAmount = 20_000m,
                VehicleCountSnapshot = 1,
                ParkingPriceSnapshot = 100_000m,
                ParkingAmount = 100_000m,
                ExtraFeesAmount = 0m,
                TotalAmount = 3_750_000m,
                Status = InvoiceStatus.Draft,
                DueDate = new DateOnly(2026, 12, 5)
            });

        await db.SaveChangesAsync();

        return new SeedInfo(ownerId, managerAId, tenantA1UserId, tenantB1UserId, buildingAId, buildingBId, invA1Id, invA2Id, invB1Id);
    }

    [Fact]
    public async Task SendInvoice_TransitionsDraftToSent_CreatesNotification_SendsHtmlEmail_AndWritesAuditLog()
    {
        var dbName = Guid.NewGuid().ToString();
        var clock = new FakeClock();
        var ownerId = Guid.NewGuid();
        var ownerUser = new FakeCurrentUserService { UserId = ownerId, Role = UserRole.Owner };
        await using var db = CreateDb(dbName, clock, ownerUser);
        var seed = await SeedAsync(db);
        var emailSpy = new RecordingEmailService();

        var service = CreateService(db, ownerUser, clock, emailSpy);
        var res = await service.SendInvoiceAsync(seed.DraftInvoiceA1Id);

        Assert.Equal("SENT", res.Status);
        Assert.Equal("HD202611A101", res.InvoiceCode);
        Assert.True(res.NotificationCreated);
        Assert.True(res.EmailSent);
        Assert.Equal("an@tenant.vn", res.RecipientEmail);
        Assert.Null(res.EmailWarning);

        // Kiểm tra Notification In-app
        var notif = await db.Notifications.IgnoreQueryFilters().SingleAsync();
        Assert.Equal(seed.TenantA1UserId, notif.UserId);
        Assert.Equal(NotificationType.Invoice, notif.Type);
        Assert.False(notif.IsRead);
        Assert.Contains("HD202611A101", notif.Content);

        // Kiểm tra Email HTML
        Assert.Single(emailSpy.Sent);
        Assert.Equal("an@tenant.vn", emailSpy.Sent[0].To);
        Assert.Contains("HD202611A101", emailSpy.Sent[0].Subject);
        Assert.Contains("3.920.000₫", emailSpy.Sent[0].Body);
        Assert.Contains("https://mbhms.vercel.app/my-invoices", emailSpy.Sent[0].Body);

        // Kiểm tra AuditLogs UPDATE
        var audits = await db.AuditLogs
            .IgnoreQueryFilters()
            .Where(a => a.EntityName == nameof(Invoice)
                && a.EntityId == seed.DraftInvoiceA1Id
                && a.Action == AuditAction.Update)
            .ToListAsync();
        Assert.Single(audits);
        Assert.Equal(ownerId, audits[0].PerformedByUserId);
    }

    [Fact]
    public async Task SendInvoice_WhenEmailServiceThrows_StillPersistsSentAndNotification()
    {
        var dbName = Guid.NewGuid().ToString();
        var clock = new FakeClock();
        var ownerUser = new FakeCurrentUserService { UserId = Guid.NewGuid(), Role = UserRole.Owner };
        await using var db = CreateDb(dbName, clock, ownerUser);
        var seed = await SeedAsync(db);
        var emailSpy = new RecordingEmailService { FailAll = true };

        var service = CreateService(db, ownerUser, clock, emailSpy);
        var res = await service.SendInvoiceAsync(seed.DraftInvoiceA1Id);

        Assert.Equal("SENT", res.Status);
        Assert.True(res.NotificationCreated);
        Assert.False(res.EmailSent);
        Assert.NotNull(res.EmailWarning);

        var saved = await db.Invoices.IgnoreQueryFilters().SingleAsync(i => i.Id == seed.DraftInvoiceA1Id);
        Assert.Equal(InvoiceStatus.Sent, saved.Status);
        Assert.Equal(1, await db.Notifications.IgnoreQueryFilters().CountAsync());
    }

    [Fact]
    public async Task SendInvoice_TenantWithoutAccountOrEmail_StillTransitionsToSentCleanly()
    {
        var dbName = Guid.NewGuid().ToString();
        var clock = new FakeClock();
        var ownerUser = new FakeCurrentUserService { UserId = Guid.NewGuid(), Role = UserRole.Owner };
        await using var db = CreateDb(dbName, clock, ownerUser);
        var seed = await SeedAsync(db);
        var emailSpy = new RecordingEmailService();

        var service = CreateService(db, ownerUser, clock, emailSpy);
        var res = await service.SendInvoiceAsync(seed.DraftInvoiceA2NoAccountId);

        Assert.Equal("SENT", res.Status);
        Assert.False(res.NotificationCreated);
        Assert.False(res.EmailSent);
        Assert.Null(res.RecipientEmail);
        Assert.Empty(emailSpy.Sent);
    }

    [Theory]
    [InlineData(InvoiceStatus.Sent)]
    [InlineData(InvoiceStatus.Paid)]
    [InlineData(InvoiceStatus.Overdue)]
    [InlineData(InvoiceStatus.Cancelled)]
    public async Task SendInvoice_NonDraftInvoice_ThrowsFR24BusinessRuleException(InvoiceStatus status)
    {
        var dbName = Guid.NewGuid().ToString();
        var clock = new FakeClock();
        var ownerUser = new FakeCurrentUserService { UserId = Guid.NewGuid(), Role = UserRole.Owner };
        await using var db = CreateDb(dbName, clock, ownerUser);
        var seed = await SeedAsync(db);

        var inv = await db.Invoices.IgnoreQueryFilters().SingleAsync(i => i.Id == seed.DraftInvoiceA1Id);
        inv.Status = status;
        await db.SaveChangesAsync();

        var service = CreateService(db, ownerUser, clock, new RecordingEmailService());
        var ex = await Assert.ThrowsAsync<BusinessRuleException>(() => service.SendInvoiceAsync(seed.DraftInvoiceA1Id));
        Assert.Equal("FR-24", ex.RuleCode);
    }

    [Fact]
    public async Task SendInvoicesBatch_SendsAllDraftsInMonth_AndIsolatesSingleEmailFailure()
    {
        var dbName = Guid.NewGuid().ToString();
        var clock = new FakeClock();
        var ownerUser = new FakeCurrentUserService { UserId = Guid.NewGuid(), Role = UserRole.Owner };
        await using var db = CreateDb(dbName, clock, ownerUser);
        await SeedAsync(db);

        var emailSpy = new RecordingEmailService();
        emailSpy.FailingRecipients.Add("an@tenant.vn");

        var service = CreateService(db, ownerUser, clock, emailSpy);
        var res = await service.SendInvoicesBatchAsync(new SendInvoicesBatchRequestDto
        {
            BillingMonth = "2026-11"
        });

        Assert.Equal(3, res.SentCount);
        Assert.Equal(2, res.NotificationsCreated); // A101 & B201 có UserId; A102 không có UserId
        Assert.Equal(1, res.EmailsSent);           // B201 thành công
        Assert.Equal(2, res.EmailsFailedOrSkipped); // A101 lỗi + A102 không có email
        Assert.Single(emailSpy.Sent);
        Assert.Equal("binh@tenant.vn", emailSpy.Sent[0].To);

        // Chạy lại batch lần 2 không gửi trùng
        var secondRun = await service.SendInvoicesBatchAsync(new SendInvoicesBatchRequestDto
        {
            BillingMonth = "2026-11"
        });
        Assert.Equal(0, secondRun.SentCount);
    }

    [Fact]
    public async Task ManagerBR14_BatchWithoutBuildingId_OnlyPublishesOwnBuildingAndBlocksOtherBuilding403()
    {
        var dbName = Guid.NewGuid().ToString();
        var clock = new FakeClock();
        var ownerUser = new FakeCurrentUserService { UserId = Guid.NewGuid(), Role = UserRole.Owner };

        SeedInfo seed;
        await using (var seedDb = CreateDb(dbName, clock, ownerUser))
        {
            seed = await SeedAsync(seedDb);
        }

        var managerUser = new FakeCurrentUserService
        {
            UserId = seed.ManagerAId,
            Role = UserRole.Manager,
            AssignedBuildingIds = new[] { seed.BuildingAId }
        };
        var emailSpy = new RecordingEmailService();
        await using var mgrDb = CreateDb(dbName, clock, managerUser);
        var mgrService = CreateService(mgrDb, managerUser, clock, emailSpy);

        // Chặn 403 khi trỏ trực tiếp Dãy B (cả lẻ và lô)
        await Assert.ThrowsAsync<ForbiddenAccessException>(() => mgrService.SendInvoiceAsync(seed.DraftInvoiceB1Id));
        await Assert.ThrowsAsync<ForbiddenAccessException>(() =>
            mgrService.SendInvoicesBatchAsync(new SendInvoicesBatchRequestDto
            {
                BillingMonth = "2026-11",
                BuildingId = seed.BuildingBId
            }));

        // Gọi batch bỏ trống buildingId -> chỉ phát hành 2 hóa đơn Dãy A, giữ nguyên DRAFT Dãy B
        var batchRes = await mgrService.SendInvoicesBatchAsync(new SendInvoicesBatchRequestDto
        {
            BillingMonth = "2026-11"
        });

        Assert.Equal(2, batchRes.SentCount);
        Assert.DoesNotContain("HD202611B201", batchRes.SentInvoiceCodes);

        var invB1 = await mgrDb.Invoices.IgnoreQueryFilters().SingleAsync(i => i.Id == seed.DraftInvoiceB1Id);
        Assert.Equal(InvoiceStatus.Draft, invB1.Status);
    }

    [Fact]
    public async Task Tenant_IsBlocked403OnPublish_AndImmediatelySeesInvoiceAfterPublish()
    {
        var dbName = Guid.NewGuid().ToString();
        var clock = new FakeClock();
        var ownerUser = new FakeCurrentUserService { UserId = Guid.NewGuid(), Role = UserRole.Owner };

        SeedInfo seed;
        await using (var seedDb = CreateDb(dbName, clock, ownerUser))
        {
            seed = await SeedAsync(seedDb);
        }

        // Trước khi phát hành: Tenant bị chặn 403 gửi và không thấy hóa đơn DRAFT
        var tenantUser = new FakeCurrentUserService { UserId = seed.TenantA1UserId, Role = UserRole.Tenant };
        await using (var tDbBefore = CreateDb(dbName, clock, tenantUser))
        {
            var tService = CreateService(tDbBefore, tenantUser, clock, new RecordingEmailService());
            await Assert.ThrowsAsync<ForbiddenAccessException>(() => tService.SendInvoiceAsync(seed.DraftInvoiceA1Id));
            await Assert.ThrowsAsync<ForbiddenAccessException>(() =>
                tService.SendInvoicesBatchAsync(new SendInvoicesBatchRequestDto { BillingMonth = "2026-11" }));

            var beforeList = await tService.GetInvoicesAsync(new InvoiceListFilterDto { BillingMonth = "2026-11" });
            Assert.Empty(beforeList.Invoices.Items);
        }

        // Owner phát hành hóa đơn A101
        await using (var ownerDb = CreateDb(dbName, clock, ownerUser))
        {
            var ownerService = CreateService(ownerDb, ownerUser, clock, new RecordingEmailService());
            await ownerService.SendInvoiceAsync(seed.DraftInvoiceA1Id);
        }

        // Ngay sau khi phát hành: Tenant thấy ngay hóa đơn SENT của mình
        await using (var tDbAfter = CreateDb(dbName, clock, tenantUser))
        {
            var tService = CreateService(tDbAfter, tenantUser, clock, new RecordingEmailService());
            var afterList = await tService.GetInvoicesAsync(new InvoiceListFilterDto { BillingMonth = "2026-11" });
            Assert.Single(afterList.Invoices.Items);
            Assert.Equal("HD202611A101", afterList.Invoices.Items.First().InvoiceCode);
            Assert.Equal("SENT", afterList.Invoices.Items.First().Status);
        }
    }

    [Fact]
    public async Task SendInvoicesBatch_InvalidBillingMonth_ThrowsValidationException()
    {
        var dbName = Guid.NewGuid().ToString();
        var clock = new FakeClock();
        var ownerUser = new FakeCurrentUserService { UserId = Guid.NewGuid(), Role = UserRole.Owner };
        await using var db = CreateDb(dbName, clock, ownerUser);

        var service = CreateService(db, ownerUser, clock, new RecordingEmailService());
        await Assert.ThrowsAsync<ValidationException>(() =>
            service.SendInvoicesBatchAsync(new SendInvoicesBatchRequestDto { BillingMonth = "2026/11" }));
    }

    [Fact]
    public void EmailTemplateBuilder_BuildInvoicePublishedEmail_EncodesHtmlAndContainsAll7LineItems()
    {
        var (subject, html) = EmailTemplateBuilder.BuildInvoicePublishedEmail(
            recipientName: "Nguyễn <Admin> An",
            invoiceCode: "HD202611A101",
            billingMonth: "2026-11",
            roomNumber: "A101",
            buildingName: "Dãy A",
            dueDate: new DateOnly(2026, 12, 5),
            roomPrice: 3_000_000m,
            electricityUsageKwh: 100,
            electricityUnitPrice: 3_500m,
            electricityAmount: 350_000m,
            waterOccupants: 2,
            waterUnitPrice: 100_000m,
            waterAmount: 200_000m,
            internetOccupants: 2,
            internetUnitPrice: 50_000m,
            internetAmount: 100_000m,
            wasteAmount: 20_000m,
            vehicleCount: 2,
            parkingUnitPrice: 100_000m,
            parkingAmount: 200_000m,
            extraFeesAmount: -50_000m,
            totalAmount: 3_820_000m,
            actionUrl: "https://mbhms.vercel.app/my-invoices");

        Assert.Contains("HD202611A101", subject);
        Assert.Contains("Nguyễn &lt;Admin&gt; An", html);
        Assert.Contains("05/12/2026", html);
        Assert.Contains("3.000.000₫", html);
        Assert.Contains("350.000₫", html);
        Assert.Contains("200.000₫", html);
        Assert.Contains("100.000₫", html);
        Assert.Contains("20.000₫", html);
        Assert.Contains("-50.000₫", html);
        Assert.Contains("3.820.000₫", html);
    }
}
