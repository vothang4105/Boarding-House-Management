using System.Text;
using MBHMS.Application.Common.Interfaces;
using MBHMS.Application.Features.ElectricityReadings.DTOs;
using MBHMS.Application.Features.ElectricityReadings.Validators;
using MBHMS.Application.Features.Invoices.DTOs;
using MBHMS.Application.Features.Invoices.Validators;
using MBHMS.Application.Features.Payments.DTOs;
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

namespace MBHMS.UnitTests.Integration;

public class Sprint2EndToEndLifecycleTests
{
    private const string TestSePaySecret = "sp_e2e_secret_sprint2_2027";

    private sealed class FakeClock : IDateTimeProvider
    {
        public DateTimeOffset Current { get; set; } = new(2026, 11, 27, 16, 0, 0, TimeSpan.FromHours(7));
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
        public static FakeCurrentUserService Tenant(Guid id, string email) => new()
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

    private sealed class FakeStorageService : IStorageService
    {
        public Task<string> UploadPublicFileAsync(string bucketName, string fileName, Stream content, string contentType, CancellationToken cancellationToken = default)
            => Task.FromResult($"https://storage.local/{bucketName}/{fileName}");

        public Task<string> UploadPrivateFileAsync(string bucketName, string fileName, Stream content, string contentType, CancellationToken cancellationToken = default)
            => Task.FromResult(fileName);

        public Task<string> GetSignedUrlAsync(string bucketName, string fileName, int expirySeconds = 3600, CancellationToken cancellationToken = default)
            => Task.FromResult($"https://storage.local/signed/{bucketName}/{fileName}?ttl={expirySeconds}");

        public Task DeleteFileAsync(string bucketName, string fileName, CancellationToken cancellationToken = default)
            => Task.CompletedTask;
    }

    private static IConfiguration CreateConfig() => new ConfigurationBuilder()
        .AddInMemoryCollection(new Dictionary<string, string?>
        {
            ["SePay:BankCode"] = "MBBank",
            ["SePay:BankName"] = "Ngân hàng TMCP Quân Đội (MB Bank)",
            ["SePay:AccountNumber"] = "0909123456888",
            ["SePay:AccountHolder"] = "NGUYEN THI LAN",
            ["SePay:QrTemplate"] = "compact",
            ["SePay:WebhookSecret"] = TestSePaySecret,
            ["App:FrontendUrl"] = "https://mbhms.vercel.app"
        })
        .Build();

    private static AppDbContext CreateDb(string dbName, IDateTimeProvider clock, ICurrentUserService user)
    {
        var options = new DbContextOptionsBuilder<AppDbContext>()
            .UseInMemoryDatabase(dbName)
            .Options;
        var auditable = new AuditableEntitySaveChangesInterceptor(clock, user);
        var auditLog = new AuditLogSaveChangesInterceptor(clock, user);
        return new AppDbContext(options, auditable, user, auditLog);
    }

    private sealed record ScopeServices(
        UtilityPriceService UtilityPriceService,
        ElectricityReadingService ElectricityService,
        InvoiceService InvoiceService,
        InvoiceOverdueService OverdueService,
        InvoicePdfService PdfService,
        SePayWebhookService WebhookService);

    private static ScopeServices CreateServices(
        AppDbContext db,
        ICurrentUserService user,
        IDateTimeProvider clock,
        IEmailService emailService)
    {
        var config = CreateConfig();
        var utilityPriceService = new UtilityPriceService(db, user, new UpdateUtilityPricesRequestValidator());
        var electricityService = new ElectricityReadingService(
            db,
            user,
            clock,
            new FakeStorageService(),
            config,
            utilityPriceService,
            new UpsertElectricityReadingRequestValidator(),
            new SyncElectricityReadingsBatchRequestValidator());
        var invoiceService = new InvoiceService(
            db,
            user,
            clock,
            utilityPriceService,
            emailService,
            config,
            NullLogger<InvoiceService>.Instance,
            new GenerateMonthlyInvoicesRequestValidator(),
            new UpsertInvoiceExtraFeeRequestValidator(),
            new SendInvoicesBatchRequestValidator(),
            new MarkCashPaidRequestValidator());
        var overdueService = new InvoiceOverdueService(
            db,
            user,
            clock,
            emailService,
            config,
            NullLogger<InvoiceOverdueService>.Instance);
        var pdfService = new InvoicePdfService(invoiceService, clock, config);
        var webhookService = new SePayWebhookService(
            db,
            clock,
            emailService,
            config,
            NullLogger<SePayWebhookService>.Instance);

        return new ScopeServices(utilityPriceService, electricityService, invoiceService, overdueService, pdfService, webhookService);
    }

    private sealed record WorldSeed(
        Guid OwnerId,
        Guid ManagerAId,
        Guid ManagerBId,
        Guid BuildingAId,
        Guid BuildingBId,
        Guid RoomAId,
        Guid RoomBId,
        Guid TenantAUserId,
        Guid TenantBUserId);

    private static async Task<WorldSeed> SeedWorldAsync(string dbName, IDateTimeProvider clock)
    {
        var ownerId = Guid.CreateVersion7();
        var managerAId = Guid.CreateVersion7();
        var managerBId = Guid.CreateVersion7();
        var tenantAUserId = Guid.CreateVersion7();
        var tenantBUserId = Guid.CreateVersion7();

        await using var db = CreateDb(dbName, clock, FakeCurrentUserService.Owner(ownerId));

        var buildingA = new Building { Id = Guid.CreateVersion7(), Name = "Dãy A", Address = "123 Lý Thường Kiệt", ManagerId = managerAId };
        var buildingB = new Building { Id = Guid.CreateVersion7(), Name = "Dãy B", Address = "456 Nguyễn Huệ", ManagerId = managerBId };

        var roomA = new Room { Id = Guid.CreateVersion7(), BuildingId = buildingA.Id, RoomNumber = "A101", RoomType = RoomType.Double, MaxOccupants = 2, BasePrice = 2500000m, Status = RoomStatus.Occupied };
        var roomB = new Room { Id = Guid.CreateVersion7(), BuildingId = buildingB.Id, RoomNumber = "B201", RoomType = RoomType.Single, MaxOccupants = 1, BasePrice = 2000000m, Status = RoomStatus.Occupied };

        var tenantA = new Tenant { Id = Guid.CreateVersion7(), UserId = tenantAUserId, FullName = "Nguyễn Văn Minh", PhoneNumber = "0987654321", IdentityNumber = "079200001001" };
        var tenantB = new Tenant { Id = Guid.CreateVersion7(), UserId = tenantBUserId, FullName = "Trần Thị Hương", PhoneNumber = "0987654322", IdentityNumber = "079200001002" };

        var contractA = new Contract
        {
            Id = Guid.CreateVersion7(),
            ContractCode = "HD-A101-202601",
            RoomId = roomA.Id,
            RepresentativeTenantId = tenantA.Id,
            StartDate = new DateOnly(2026, 1, 1),
            EndDate = new DateOnly(2026, 12, 31),
            MonthlyRent = 2500000m,
            DepositAmount = 2500000m,
            VehicleCount = 2,
            Status = ContractStatus.Active
        };
        var contractB = new Contract
        {
            Id = Guid.CreateVersion7(),
            ContractCode = "HD-B201-202601",
            RoomId = roomB.Id,
            RepresentativeTenantId = tenantB.Id,
            StartDate = new DateOnly(2026, 1, 1),
            EndDate = new DateOnly(2026, 12, 31),
            MonthlyRent = 2000000m,
            DepositAmount = 2000000m,
            VehicleCount = 1,
            Status = ContractStatus.Active
        };

        // Thành viên ở ghép bổ sung ngoài người đại diện (A101: 1 đại diện + 1 ở ghép = 2 người; B201: 1 đại diện)
        var memberA2 = new ContractMember { Id = Guid.CreateVersion7(), ContractId = contractA.Id, FullName = "Nguyễn Văn Tùng", PhoneNumber = "0987654399", IdentityNumber = "079200001099", JoinedAt = new DateOnly(2026, 1, 1) };

        // Lịch sử 2 tháng điện trước cho Phòng A101 để kích hoạt FR-17 (> 200% TB 3 tháng)
        var prevReading1 = new ElectricityReading { Id = Guid.CreateVersion7(), RoomId = roomA.Id, BillingMonth = "2026-09", OldIndex = 900, NewIndex = 950, UsageKwh = 50, RecordedByUserId = managerAId, ClientSyncId = Guid.CreateVersion7() };
        var prevReading2 = new ElectricityReading { Id = Guid.CreateVersion7(), RoomId = roomA.Id, BillingMonth = "2026-10", OldIndex = 950, NewIndex = 1000, UsageKwh = 50, RecordedByUserId = managerAId, ClientSyncId = Guid.CreateVersion7() };
        var prevReadingB = new ElectricityReading { Id = Guid.CreateVersion7(), RoomId = roomB.Id, BillingMonth = "2026-10", OldIndex = 200, NewIndex = 260, UsageKwh = 60, RecordedByUserId = managerBId, ClientSyncId = Guid.CreateVersion7() };

        db.Users.AddRange(
            new User { Id = ownerId, Email = "owner@mbhms.vn", PasswordHash = "$2a$11$h", FullName = "Chị Lan", PhoneNumber = "0909000001", Role = UserRole.Owner, IsActive = true },
            new User { Id = managerAId, Email = "managerA@mbhms.vn", PasswordHash = "$2a$11$h", FullName = "QL A", PhoneNumber = "0909000002", Role = UserRole.Manager, IsActive = true },
            new User { Id = managerBId, Email = "managerB@mbhms.vn", PasswordHash = "$2a$11$h", FullName = "QL B", PhoneNumber = "0909000003", Role = UserRole.Manager, IsActive = true },
            new User { Id = tenantAUserId, Email = "tenantA@mbhms.vn", PasswordHash = "$2a$11$h", FullName = "Nguyễn Văn Minh", PhoneNumber = "0987654321", Role = UserRole.Tenant, IsActive = true },
            new User { Id = tenantBUserId, Email = "tenantB@mbhms.vn", PasswordHash = "$2a$11$h", FullName = "Trần Thị Hương", PhoneNumber = "0987654322", Role = UserRole.Tenant, IsActive = true });
        db.Buildings.AddRange(buildingA, buildingB);
        db.Rooms.AddRange(roomA, roomB);
        db.Tenants.AddRange(tenantA, tenantB);
        db.Contracts.AddRange(contractA, contractB);
        db.ContractMembers.Add(memberA2);
        db.ElectricityReadings.AddRange(prevReading1, prevReading2, prevReadingB);
        await db.SaveChangesAsync();

        return new WorldSeed(ownerId, managerAId, managerBId, buildingA.Id, buildingB.Id, roomA.Id, roomB.Id, tenantAUserId, tenantBUserId);
    }

    // Luồng 1: Đơn giá tùy chỉnh (NOTE-07) -> Offline Sync điện (FR-17, FR-18) -> Sinh hóa đơn ngày 28 (FR-21, FR-22) -> Phụ thu (FR-23) -> Phát hành (FR-24) -> VietQR (FR-25) -> SePay Webhook (FR-26) -> Xuất PDF (FR-29)
    [Fact]
    public async Task FullBillingToSePayWebhookAndPdf_E2ELifecycle_SucceedsEndToEnd()
    {
        var dbName = nameof(FullBillingToSePayWebhookAndPdf_E2ELifecycle_SucceedsEndToEnd);
        var clock = new FakeClock { Current = new DateTimeOffset(2026, 11, 27, 16, 0, 0, TimeSpan.FromHours(7)) };
        var emailService = new RecordingEmailService();
        var seed = await SeedWorldAsync(dbName, clock);

        // 1. Owner cập nhật đơn giá dịch vụ mới (NOTE-07: Điện 4.000đ/kWh, Nước 110.000đ/người)
        var owner = FakeCurrentUserService.Owner(seed.OwnerId);
        await using (var ownerDb = CreateDb(dbName, clock, owner))
        {
            var svc = CreateServices(ownerDb, owner, clock, emailService);
            var prices = await svc.UtilityPriceService.UpdatePricesAsync(new UpdateUtilityPricesRequestDto
            {
                ElectricityUnitPrice = 4000m,
                WaterUnitPricePerPerson = 110000m,
                InternetUnitPricePerPerson = 50000m,
                WasteUnitPricePerRoom = 20000m,
                ParkingUnitPricePerVehicle = 100000m
            });
            Assert.Equal(4000m, prices.ElectricityUnitPrice);
        }

        // 2. Manager A đồng bộ chỉ số điện Offline batch (ClientSyncId) cho Phòng A101 (1000 -> 1120 = 120 kWh > 200% TB 50 kWh -> FR-17 bất thường)
        var clientSyncId = Guid.CreateVersion7();
        var managerA = FakeCurrentUserService.Manager(seed.ManagerAId, seed.BuildingAId);
        await using (var managerDb = CreateDb(dbName, clock, managerA))
        {
            var svc = CreateServices(managerDb, managerA, clock, emailService);
            var syncRes = await svc.ElectricityService.SyncBatchAsync(new SyncElectricityReadingsBatchRequestDto
            {
                Readings =
                [
                    new SyncElectricityReadingItemDto
                    {
                        ClientSyncId = clientSyncId,
                        RoomId = seed.RoomAId,
                        BillingMonth = "2026-11",
                        NewIndex = 1120,
                        RecordedAt = clock.NowOffset
                    }
                ]
            });

            Assert.Equal(1, syncRes.SyncedCount);
            Assert.Single(syncRes.AbnormalAlerts);
            Assert.Equal("A101", syncRes.AbnormalAlerts[0].RoomNumber);

            // Chạy lại batch cùng ClientSyncId -> Idempotent
            var retrySync = await svc.ElectricityService.SyncBatchAsync(new SyncElectricityReadingsBatchRequestDto
            {
                Readings =
                [
                    new SyncElectricityReadingItemDto
                    {
                        ClientSyncId = clientSyncId,
                        RoomId = seed.RoomAId,
                        BillingMonth = "2026-11",
                        NewIndex = 1120,
                        RecordedAt = clock.NowOffset
                    }
                ]
            });
            Assert.Equal(0, retrySync.SyncedCount);
            Assert.Contains(clientSyncId, retrySync.AlreadySyncedIds);
        }

        // 3. Cronjob ngày 28 (00:00 UTC+7) sinh hóa đơn hàng loạt cho Dãy A (AllowPartial=true bỏ qua B201 thiếu điện)
        clock.Current = new DateTimeOffset(2026, 11, 28, 0, 0, 0, TimeSpan.FromHours(7));
        Guid invoiceId;
        string invoiceCode;
        await using (var sysDb = CreateDb(dbName, clock, FakeCurrentUserService.SystemJob()))
        {
            var svc = CreateServices(sysDb, FakeCurrentUserService.SystemJob(), clock, emailService);
            var gen = await svc.InvoiceService.GenerateMonthlyInvoicesAsync(
                new GenerateMonthlyInvoicesRequestDto { BillingMonth = "2026-11", AllowPartial = true },
                isSystemCronjob: true);

            Assert.Equal(1, gen.GeneratedCount);
            Assert.Single(gen.MissingElectricityReadingRooms); // B201

            var created = await sysDb.Invoices.IgnoreQueryFilters().SingleAsync();
            invoiceId = created.Id;
            invoiceCode = created.InvoiceCode;
            // 2.500.000 + (120*4000=480.000) + (2*110.000=220.000) + (2*50.000=100.000) + 20.000 + (2*100.000=200.000) = 3.520.000
            Assert.Equal(3520000m, created.TotalAmount);
        }

        // 4. Manager A thêm phụ thu 50.000đ trên hóa đơn Nháp (FR-23) rồi Phát hành (FR-24)
        await using (var managerDb = CreateDb(dbName, clock, managerA))
        {
            var svc = CreateServices(managerDb, managerA, clock, emailService);
            var feeRes = await svc.InvoiceService.AddExtraFeeAsync(invoiceId, new UpsertInvoiceExtraFeeRequestDto
            {
                FeeName = "Làm thêm thẻ từ",
                Amount = 50000m
            });
            Assert.Equal(3570000m, feeRes.TotalAmount);

            var sendRes = await svc.InvoiceService.SendInvoiceAsync(invoiceId);
            Assert.Equal("SENT", sendRes.Status);
            Assert.True(sendRes.EmailSent);
        }

        // 5. Khách thuê lấy mã VietQR (FR-25) -> SePay Webhook đối soát tự động (FR-26) -> Khách thuê xem PDF (FR-29)
        var tenantA = FakeCurrentUserService.Tenant(seed.TenantAUserId, "tenantA@mbhms.vn");
        await using (var tenantDb = CreateDb(dbName, clock, tenantA))
        {
            var svc = CreateServices(tenantDb, tenantA, clock, emailService);
            var qr = await svc.InvoiceService.GetInvoiceQrAsync(invoiceId);
            Assert.Equal(3570000m, qr.TotalAmount);
            Assert.Contains($"des={invoiceCode}", qr.QrImageUrl);
        }

        clock.Current = new DateTimeOffset(2026, 12, 2, 20, 15, 0, TimeSpan.FromHours(7));
        await using (var webhookDb = CreateDb(dbName, clock, FakeCurrentUserService.SystemJob()))
        {
            var svc = CreateServices(webhookDb, FakeCurrentUserService.SystemJob(), clock, emailService);
            Assert.True(svc.WebhookService.VerifyWebhookApiKey($"Apikey {TestSePaySecret}"));

            var whRes = await svc.WebhookService.ProcessWebhookAsync(
                new SePayWebhookPayloadDto
                {
                    Id = 8899001,
                    Gateway = "MBBank",
                    TransactionDate = "2026-12-02 20:15:00",
                    AccountNumber = "0909123456888",
                    Code = invoiceCode,
                    Content = $"Chuyen khoan {invoiceCode}",
                    TransferType = "in",
                    TransferAmount = 3570000m
                },
                """{"id":8899001,"transferType":"in","transferAmount":3570000}""");

            Assert.True(whRes.Matched);
            Assert.Equal(invoiceCode, whRes.InvoiceCode);
        }

        await using (var tenantDb = CreateDb(dbName, clock, tenantA))
        {
            var svc = CreateServices(tenantDb, tenantA, clock, emailService);
            var detail = await svc.InvoiceService.GetInvoiceByIdAsync(invoiceId);
            Assert.Equal("PAID", detail.Status);
            Assert.Equal("SEPAY_VIETQR", detail.PaymentMethod);
            Assert.Single(detail.PaymentTransactions);

            var pdf = await svc.PdfService.GenerateInvoicePdfAsync(invoiceId);
            Assert.Equal($"HoaDon_{invoiceCode}.pdf", pdf.FileName);
            Assert.Equal("%PDF-", Encoding.ASCII.GetString(pdf.Content, 0, 5));
        }
    }

    // Luồng 2: Phát hành -> Quá hạn sau 23:59 ngày 05 (OVERDUE, không lãi phạt BR-09) -> Nhắc nợ 3 ngày (FR-37) -> Thu tiền mặt (FR-25) -> Sạch công nợ
    [Fact]
    public async Task PublishToOverdueAndCashSettlement_E2ELifecycle_EnforcesBR08BR09AndClearsDebt()
    {
        var dbName = nameof(PublishToOverdueAndCashSettlement_E2ELifecycle_EnforcesBR08BR09AndClearsDebt);
        var clock = new FakeClock { Current = new DateTimeOffset(2026, 11, 27, 15, 0, 0, TimeSpan.FromHours(7)) };
        var emailService = new RecordingEmailService();
        var seed = await SeedWorldAsync(dbName, clock);

        var managerA = FakeCurrentUserService.Manager(seed.ManagerAId, seed.BuildingAId);
        var owner = FakeCurrentUserService.Owner(seed.OwnerId);

        // Nhập điện + sinh + phát hành hóa đơn Phòng A101 (DueDate = 2026-12-05)
        await using (var db = CreateDb(dbName, clock, managerA))
        {
            var svc = CreateServices(db, managerA, clock, emailService);
            await svc.ElectricityService.UpsertReadingAsync(new UpsertElectricityReadingRequestDto
            {
                RoomId = seed.RoomAId,
                BillingMonth = "2026-11",
                NewIndex = 1050
            });
        }

        Guid invoiceId;
        decimal originalTotal;
        await using (var db = CreateDb(dbName, clock, owner))
        {
            var svc = CreateServices(db, owner, clock, emailService);
            await svc.InvoiceService.GenerateMonthlyInvoicesAsync(new GenerateMonthlyInvoicesRequestDto
            {
                BillingMonth = "2026-11",
                BuildingId = seed.BuildingAId
            });
            var inv = await db.Invoices.IgnoreQueryFilters().SingleAsync();
            invoiceId = inv.Id;
            originalTotal = inv.TotalAmount;
            await svc.InvoiceService.SendInvoiceAsync(invoiceId);
        }

        // Lúc 00:05 ngày 06/12 -> Quá hạn (OVERDUE), giữ nguyên TotalAmount (BR-09)
        clock.Current = new DateTimeOffset(2026, 12, 6, 0, 5, 0, TimeSpan.FromHours(7));
        await using (var db = CreateDb(dbName, clock, FakeCurrentUserService.SystemJob()))
        {
            var svc = CreateServices(db, FakeCurrentUserService.SystemJob(), clock, emailService);
            var res = await svc.OverdueService.ProcessOverdueInvoicesAsync();
            Assert.Equal(1, res.TransitionedToOverdueCount);
        }

        // Lúc 00:05 ngày 08/12 (trễ 3 ngày) -> Gửi nhắc nợ mốc 3 ngày (FR-37)
        clock.Current = new DateTimeOffset(2026, 12, 8, 0, 5, 0, TimeSpan.FromHours(7));
        await using (var db = CreateDb(dbName, clock, FakeCurrentUserService.SystemJob()))
        {
            var svc = CreateServices(db, FakeCurrentUserService.SystemJob(), clock, emailService);
            var res = await svc.OverdueService.ProcessOverdueInvoicesAsync();
            Assert.Equal(1, res.Overdue3DayRemindersSentCount);
        }

        // Manager A xem công nợ thấy đúng 1 phòng trễ 3 ngày -> Thu tiền mặt -> Hết công nợ quá hạn
        await using (var db = CreateDb(dbName, clock, managerA))
        {
            var svc = CreateServices(db, managerA, clock, emailService);
            var overdueBefore = await svc.OverdueService.GetOverdueInvoicesAsync();
            Assert.Single(overdueBefore);
            Assert.Equal(3, overdueBefore[0].OverdueDays);
            Assert.Equal(originalTotal, overdueBefore[0].TotalAmount); // BR-09

            var paid = await svc.InvoiceService.MarkCashPaidAsync(invoiceId, new MarkCashPaidRequestDto { Note = "Thu đủ tiền mặt" });
            Assert.Equal("PAID", paid.Status);

            var overdueAfter = await svc.OverdueService.GetOverdueInvoicesAsync();
            Assert.Empty(overdueAfter);
        }
    }

    // Luồng 3: Bất biến Snapshot lịch sử (FR-22 & NOTE-07): đổi đơn giá dịch vụ không ảnh hưởng hóa đơn kỳ cũ
    [Fact]
    public async Task HistoricalInvoiceSnapshots_RemainImmutableAfterOwnerUpdatesUtilityPrices()
    {
        var dbName = nameof(HistoricalInvoiceSnapshots_RemainImmutableAfterOwnerUpdatesUtilityPrices);
        var clock = new FakeClock { Current = new DateTimeOffset(2026, 11, 28, 8, 0, 0, TimeSpan.FromHours(7)) };
        var emailService = new RecordingEmailService();
        var seed = await SeedWorldAsync(dbName, clock);

        var owner = FakeCurrentUserService.Owner(seed.OwnerId);
        await using var db = CreateDb(dbName, clock, owner);
        var svc = CreateServices(db, owner, clock, emailService);

        // Kỳ 2026-11 với đơn giá mặc định 3.500đ/kWh
        await svc.ElectricityService.UpsertReadingAsync(new UpsertElectricityReadingRequestDto
        {
            RoomId = seed.RoomAId,
            BillingMonth = "2026-11",
            NewIndex = 1100 // 100 kWh
        });
        await svc.InvoiceService.GenerateMonthlyInvoicesAsync(new GenerateMonthlyInvoicesRequestDto
        {
            BillingMonth = "2026-11",
            BuildingId = seed.BuildingAId
        });

        // Chủ nhà tăng giá điện lên 4.200đ/kWh & rác lên 30.000đ cho kỳ 2026-12
        await svc.UtilityPriceService.UpdatePricesAsync(new UpdateUtilityPricesRequestDto
        {
            ElectricityUnitPrice = 4200m,
            WaterUnitPricePerPerson = 100000m,
            InternetUnitPricePerPerson = 50000m,
            WasteUnitPricePerRoom = 30000m,
            ParkingUnitPricePerVehicle = 100000m
        });

        await svc.ElectricityService.UpsertReadingAsync(new UpsertElectricityReadingRequestDto
        {
            RoomId = seed.RoomAId,
            BillingMonth = "2026-12",
            NewIndex = 1200 // 100 kWh
        });
        await svc.InvoiceService.GenerateMonthlyInvoicesAsync(new GenerateMonthlyInvoicesRequestDto
        {
            BillingMonth = "2026-12",
            BuildingId = seed.BuildingAId
        });

        var invNov = await db.Invoices.IgnoreQueryFilters().SingleAsync(i => i.BillingMonth == "2026-11");
        var invDec = await db.Invoices.IgnoreQueryFilters().SingleAsync(i => i.BillingMonth == "2026-12");

        Assert.Equal(3500m, invNov.ElectricityPriceSnapshot);
        Assert.Equal(350000m, invNov.ElectricityAmount);
        Assert.Equal(20000m, invNov.WasteAmount);

        Assert.Equal(4200m, invDec.ElectricityPriceSnapshot);
        Assert.Equal(420000m, invDec.ElectricityAmount);
        Assert.Equal(30000m, invDec.WasteAmount);
    }

    // Luồng 4: Ma trận bảo mật Sprint 2 (BR-14 Manager chéo dãy, OwnerOnly, Tenant ẩn DRAFT, SePay Apikey sai)
    [Fact]
    public async Task Sprint2SecurityMatrix_EnforcesBR14OwnerOnlyTenantDraftHidingAndSePayApiKey()
    {
        var dbName = nameof(Sprint2SecurityMatrix_EnforcesBR14OwnerOnlyTenantDraftHidingAndSePayApiKey);
        var clock = new FakeClock { Current = new DateTimeOffset(2026, 11, 28, 9, 0, 0, TimeSpan.FromHours(7)) };
        var emailService = new RecordingEmailService();
        var seed = await SeedWorldAsync(dbName, clock);

        var owner = FakeCurrentUserService.Owner(seed.OwnerId);
        Guid invoiceBId;
        await using (var db = CreateDb(dbName, clock, owner))
        {
            var svc = CreateServices(db, owner, clock, emailService);
            await svc.ElectricityService.UpsertReadingAsync(new UpsertElectricityReadingRequestDto
            {
                RoomId = seed.RoomBId,
                BillingMonth = "2026-11",
                NewIndex = 310
            });
            await svc.InvoiceService.GenerateMonthlyInvoicesAsync(new GenerateMonthlyInvoicesRequestDto
            {
                BillingMonth = "2026-11",
                BuildingId = seed.BuildingBId
            });
            invoiceBId = (await db.Invoices.IgnoreQueryFilters().SingleAsync()).Id;
        }

        // Manager A bị chặn 403 trên mọi thao tác Dãy B & bị chặn sửa đơn giá (OwnerOnly)
        var managerA = FakeCurrentUserService.Manager(seed.ManagerAId, seed.BuildingAId);
        await using (var db = CreateDb(dbName, clock, managerA))
        {
            var svc = CreateServices(db, managerA, clock, emailService);

            await Assert.ThrowsAsync<ForbiddenAccessException>(() => svc.UtilityPriceService.UpdatePricesAsync(new UpdateUtilityPricesRequestDto
            {
                ElectricityUnitPrice = 3500m,
                WaterUnitPricePerPerson = 100000m,
                InternetUnitPricePerPerson = 50000m,
                WasteUnitPricePerRoom = 20000m,
                ParkingUnitPricePerVehicle = 100000m
            }));
            await Assert.ThrowsAsync<ForbiddenAccessException>(() => svc.ElectricityService.UpsertReadingAsync(new UpsertElectricityReadingRequestDto
            {
                RoomId = seed.RoomBId,
                BillingMonth = "2026-11",
                NewIndex = 320
            }));
            await Assert.ThrowsAsync<ForbiddenAccessException>(() => svc.InvoiceService.GetInvoiceByIdAsync(invoiceBId));
            await Assert.ThrowsAsync<ForbiddenAccessException>(() => svc.InvoiceService.AddExtraFeeAsync(invoiceBId, new UpsertInvoiceExtraFeeRequestDto { FeeName = "X", Amount = 10000m }));
            await Assert.ThrowsAsync<ForbiddenAccessException>(() => svc.InvoiceService.SendInvoiceAsync(invoiceBId));
            await Assert.ThrowsAsync<ForbiddenAccessException>(() => svc.PdfService.GenerateInvoicePdfAsync(invoiceBId));
            await Assert.ThrowsAsync<ForbiddenAccessException>(() => svc.OverdueService.GetOverdueInvoicesAsync(seed.BuildingBId));
        }

        // Tenant B không thấy hóa đơn DRAFT của chính mình (404) và không được phát hành/sửa
        var tenantB = FakeCurrentUserService.Tenant(seed.TenantBUserId, "tenantB@mbhms.vn");
        await using (var db = CreateDb(dbName, clock, tenantB))
        {
            var svc = CreateServices(db, tenantB, clock, emailService);
            await Assert.ThrowsAsync<NotFoundException>(() => svc.InvoiceService.GetInvoiceByIdAsync(invoiceBId));
            await Assert.ThrowsAsync<NotFoundException>(() => svc.PdfService.GenerateInvoicePdfAsync(invoiceBId));
            Assert.False(svc.WebhookService.VerifyWebhookApiKey("Apikey wrong_secret"));
            Assert.False(svc.WebhookService.VerifyWebhookApiKey(null));
        }
    }
}
