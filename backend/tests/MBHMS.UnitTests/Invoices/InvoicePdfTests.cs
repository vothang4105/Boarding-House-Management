using System.Text;
using MBHMS.Application.Common.Interfaces;
using MBHMS.Application.Features.ElectricityReadings.Validators;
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

namespace MBHMS.UnitTests.Invoices;

public class InvoicePdfTests
{
    private sealed class FakeClock : IDateTimeProvider
    {
        public DateTimeOffset Current { get; set; } = new(2026, 12, 3, 10, 30, 0, TimeSpan.FromHours(7));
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

    private sealed class NoOpEmailService : IEmailService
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

    private static InvoicePdfService CreatePdfService(
        AppDbContext db,
        ICurrentUserService currentUser,
        IDateTimeProvider clock)
    {
        var config = new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["SePay:BankCode"] = "MBBank",
                ["SePay:BankName"] = "Ngân hàng TMCP Quân Đội (MB Bank)",
                ["SePay:AccountNumber"] = "0909123456888",
                ["SePay:AccountHolder"] = "NGUYEN THI LAN",
                ["App:FrontendUrl"] = "https://mbhms.vercel.app"
            })
            .Build();

        var utilityPriceService = new UtilityPriceService(db, currentUser, new UpdateUtilityPricesRequestValidator());
        var invoiceService = new InvoiceService(
            db,
            currentUser,
            clock,
            utilityPriceService,
            new NoOpEmailService(),
            config,
            NullLogger<InvoiceService>.Instance,
            new GenerateMonthlyInvoicesRequestValidator(),
            new UpsertInvoiceExtraFeeRequestValidator(),
            new SendInvoicesBatchRequestValidator(),
            new MarkCashPaidRequestValidator());

        return new InvoicePdfService(invoiceService, clock, config);
    }

    private sealed record SeedIds(
        Guid OwnerId,
        Guid ManagerAId,
        Guid BuildingAId,
        Guid BuildingBId,
        Guid TenantAUserId,
        Guid TenantBUserId,
        Guid DraftInvoiceAId,
        Guid SentInvoiceAId,
        Guid PaidInvoiceBId);

    private static async Task<SeedIds> SeedAsync(string dbName, IDateTimeProvider clock)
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

        var tenantA = new Tenant { Id = Guid.CreateVersion7(), UserId = tenantAUserId, FullName = "Nguyễn Văn Minh", PhoneNumber = "0987654321", IdentityNumber = "079200000101" };
        var tenantB = new Tenant { Id = Guid.CreateVersion7(), UserId = tenantBUserId, FullName = "Trần Thị Lan", PhoneNumber = "0987654322", IdentityNumber = "079200000201" };

        var contractA = new Contract { Id = Guid.CreateVersion7(), ContractCode = "HD-A101-202611", RoomId = roomA.Id, RepresentativeTenantId = tenantA.Id, StartDate = new DateOnly(2026, 1, 1), EndDate = new DateOnly(2026, 12, 31), MonthlyRent = 2500000m, DepositAmount = 2500000m, VehicleCount = 2, Status = ContractStatus.Active };
        var contractB = new Contract { Id = Guid.CreateVersion7(), ContractCode = "HD-B201-202611", RoomId = roomB.Id, RepresentativeTenantId = tenantB.Id, StartDate = new DateOnly(2026, 1, 1), EndDate = new DateOnly(2026, 12, 31), MonthlyRent = 2000000m, DepositAmount = 2000000m, VehicleCount = 1, Status = ContractStatus.Active };

        var draftA = new Invoice
        {
            Id = Guid.CreateVersion7(),
            InvoiceCode = "HD202612A101",
            ContractId = contractA.Id,
            RoomId = roomA.Id,
            BillingMonth = "2026-12",
            DueDate = new DateOnly(2027, 1, 5),
            RoomPriceSnapshot = 2500000m,
            ElectricityUsageKwh = 80,
            ElectricityPriceSnapshot = 3500m,
            ElectricityAmount = 280000m,
            WaterOccupantsCount = 2,
            WaterPriceSnapshot = 100000m,
            WaterAmount = 200000m,
            InternetOccupantsCount = 2,
            InternetPriceSnapshot = 50000m,
            InternetAmount = 100000m,
            WastePriceSnapshot = 20000m,
            WasteAmount = 20000m,
            VehicleCountSnapshot = 2,
            ParkingPriceSnapshot = 100000m,
            ParkingAmount = 200000m,
            ExtraFeesAmount = 0m,
            TotalAmount = 3300000m,
            Status = InvoiceStatus.Draft
        };

        var sentA = new Invoice
        {
            Id = Guid.CreateVersion7(),
            InvoiceCode = "HD202611A101",
            ContractId = contractA.Id,
            RoomId = roomA.Id,
            BillingMonth = "2026-11",
            DueDate = new DateOnly(2026, 12, 5),
            RoomPriceSnapshot = 2500000m,
            ElectricityUsageKwh = 80,
            ElectricityPriceSnapshot = 3500m,
            ElectricityAmount = 280000m,
            WaterOccupantsCount = 2,
            WaterPriceSnapshot = 100000m,
            WaterAmount = 200000m,
            InternetOccupantsCount = 2,
            InternetPriceSnapshot = 50000m,
            InternetAmount = 100000m,
            WastePriceSnapshot = 20000m,
            WasteAmount = 20000m,
            VehicleCountSnapshot = 2,
            ParkingPriceSnapshot = 100000m,
            ParkingAmount = 200000m,
            ExtraFeesAmount = 50000m,
            TotalAmount = 3350000m,
            Status = InvoiceStatus.Sent
        };

        var paidB = new Invoice
        {
            Id = Guid.CreateVersion7(),
            InvoiceCode = "HD202611B201",
            ContractId = contractB.Id,
            RoomId = roomB.Id,
            BillingMonth = "2026-11",
            DueDate = new DateOnly(2026, 12, 5),
            RoomPriceSnapshot = 2000000m,
            ElectricityUsageKwh = 60,
            ElectricityPriceSnapshot = 3500m,
            ElectricityAmount = 210000m,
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
            ExtraFeesAmount = -50000m,
            TotalAmount = 2430000m,
            Status = InvoiceStatus.Paid,
            PaymentMethod = PaymentMethod.SePayVietQR,
            PaidAt = new DateTimeOffset(2026, 12, 2, 19, 45, 0, TimeSpan.FromHours(7))
        };

        var extraFeeA = new InvoiceExtraFee
        {
            Id = Guid.CreateVersion7(),
            InvoiceId = sentA.Id,
            FeeName = "Làm thêm 01 thẻ từ cổng",
            Amount = 50000m,
            Description = "Cấp bổ sung ngày 15/11/2026"
        };

        var discountB = new InvoiceExtraFee
        {
            Id = Guid.CreateVersion7(),
            InvoiceId = paidB.Id,
            FeeName = "Hỗ trợ sửa vòi nước",
            Amount = -50000m,
            Description = "Giảm trừ trực tiếp kỳ 11"
        };

        var txB = new PaymentTransaction
        {
            Id = Guid.CreateVersion7(),
            InvoiceId = paidB.Id,
            ExternalTransactionId = "9274815",
            Amount = 2430000m,
            PaymentMethod = PaymentMethod.SePayVietQR,
            TransactionDate = new DateTimeOffset(2026, 12, 2, 19, 45, 0, TimeSpan.FromHours(7)),
            GatewayResponsePayload = """{"id":9274815,"code":"HD202611B201"}"""
        };

        db.Users.AddRange(
            new User { Id = ownerId, Email = "owner@mbhms.vn", PasswordHash = "$2a$11$h", FullName = "Chị Lan", PhoneNumber = "0909000001", Role = UserRole.Owner, IsActive = true },
            new User { Id = managerAId, Email = "managerA@mbhms.vn", PasswordHash = "$2a$11$h", FullName = "QL A", PhoneNumber = "0909000002", Role = UserRole.Manager, IsActive = true },
            new User { Id = managerBId, Email = "managerB@mbhms.vn", PasswordHash = "$2a$11$h", FullName = "QL B", PhoneNumber = "0909000003", Role = UserRole.Manager, IsActive = true },
            new User { Id = tenantAUserId, Email = "tenantA@mbhms.vn", PasswordHash = "$2a$11$h", FullName = "Nguyễn Văn Minh", PhoneNumber = "0987654321", Role = UserRole.Tenant, IsActive = true },
            new User { Id = tenantBUserId, Email = "tenantB@mbhms.vn", PasswordHash = "$2a$11$h", FullName = "Trần Thị Lan", PhoneNumber = "0987654322", Role = UserRole.Tenant, IsActive = true });
        db.Buildings.AddRange(buildingA, buildingB);
        db.Rooms.AddRange(roomA, roomB);
        db.Tenants.AddRange(tenantA, tenantB);
        db.Contracts.AddRange(contractA, contractB);
        db.Invoices.AddRange(draftA, sentA, paidB);
        db.InvoiceExtraFees.AddRange(extraFeeA, discountB);
        db.PaymentTransactions.Add(txB);
        await db.SaveChangesAsync();

        return new SeedIds(ownerId, managerAId, buildingA.Id, buildingB.Id, tenantAUserId, tenantBUserId, draftA.Id, sentA.Id, paidB.Id);
    }

    private static void AssertValidPdf(byte[] bytes)
    {
        Assert.NotNull(bytes);
        Assert.True(bytes.Length > 1000, $"PDF byte length expected > 1000, actual {bytes.Length}");
        var header = Encoding.ASCII.GetString(bytes, 0, 5);
        Assert.Equal("%PDF-", header);
    }

    [Fact]
    public async Task GenerateInvoicePdfAsync_AsOwner_ForPaidInvoiceWithDiscountAndTransaction_ReturnsValidPdf()
    {
        var dbName = nameof(GenerateInvoicePdfAsync_AsOwner_ForPaidInvoiceWithDiscountAndTransaction_ReturnsValidPdf);
        var clock = new FakeClock();
        var seed = await SeedAsync(dbName, clock);

        var owner = FakeCurrentUserService.Owner(seed.OwnerId);
        await using var db = CreateDb(dbName, clock, owner);
        var pdfService = CreatePdfService(db, owner, clock);

        var file = await pdfService.GenerateInvoicePdfAsync(seed.PaidInvoiceBId);

        Assert.Equal("HoaDon_HD202611B201.pdf", file.FileName);
        Assert.Equal("application/pdf", file.ContentType);
        AssertValidPdf(file.Content);
    }

    [Fact]
    public async Task GenerateInvoicePdfAsync_AsOwner_ForUnpaidSentInvoiceWithExtraFees_ReturnsValidPdf()
    {
        var dbName = nameof(GenerateInvoicePdfAsync_AsOwner_ForUnpaidSentInvoiceWithExtraFees_ReturnsValidPdf);
        var clock = new FakeClock();
        var seed = await SeedAsync(dbName, clock);

        var owner = FakeCurrentUserService.Owner(seed.OwnerId);
        await using var db = CreateDb(dbName, clock, owner);
        var pdfService = CreatePdfService(db, owner, clock);

        var file = await pdfService.GenerateInvoicePdfAsync(seed.SentInvoiceAId);

        Assert.Equal("HoaDon_HD202611A101.pdf", file.FileName);
        Assert.Equal("application/pdf", file.ContentType);
        AssertValidPdf(file.Content);
    }

    [Fact]
    public async Task GenerateInvoicePdfAsync_AsManager_SucceedsForAssignedBuilding_AndRejectsOtherBuilding()
    {
        var dbName = nameof(GenerateInvoicePdfAsync_AsManager_SucceedsForAssignedBuilding_AndRejectsOtherBuilding);
        var clock = new FakeClock();
        var seed = await SeedAsync(dbName, clock);

        var managerA = FakeCurrentUserService.Manager(seed.ManagerAId, seed.BuildingAId);
        await using var db = CreateDb(dbName, clock, managerA);
        var pdfService = CreatePdfService(db, managerA, clock);

        var ownFile = await pdfService.GenerateInvoicePdfAsync(seed.SentInvoiceAId);
        AssertValidPdf(ownFile.Content);

        await Assert.ThrowsAsync<ForbiddenAccessException>(
            () => pdfService.GenerateInvoicePdfAsync(seed.PaidInvoiceBId));
    }

    [Fact]
    public async Task GenerateInvoicePdfAsync_AsTenant_SucceedsForOwnSentInvoice()
    {
        var dbName = nameof(GenerateInvoicePdfAsync_AsTenant_SucceedsForOwnSentInvoice);
        var clock = new FakeClock();
        var seed = await SeedAsync(dbName, clock);

        var tenantA = FakeCurrentUserService.Tenant(seed.TenantAUserId, "tenantA@mbhms.vn");
        await using var db = CreateDb(dbName, clock, tenantA);
        var pdfService = CreatePdfService(db, tenantA, clock);

        var file = await pdfService.GenerateInvoicePdfAsync(seed.SentInvoiceAId);

        Assert.Equal("HoaDon_HD202611A101.pdf", file.FileName);
        AssertValidPdf(file.Content);
    }

    [Fact]
    public async Task GenerateInvoicePdfAsync_AsTenant_HidesDraftInvoiceWithNotFound()
    {
        var dbName = nameof(GenerateInvoicePdfAsync_AsTenant_HidesDraftInvoiceWithNotFound);
        var clock = new FakeClock();
        var seed = await SeedAsync(dbName, clock);

        var tenantA = FakeCurrentUserService.Tenant(seed.TenantAUserId, "tenantA@mbhms.vn");
        await using var db = CreateDb(dbName, clock, tenantA);
        var pdfService = CreatePdfService(db, tenantA, clock);

        await Assert.ThrowsAsync<NotFoundException>(
            () => pdfService.GenerateInvoicePdfAsync(seed.DraftInvoiceAId));
    }

    [Fact]
    public async Task GenerateInvoicePdfAsync_AsTenant_RejectsOtherTenantInvoice()
    {
        var dbName = nameof(GenerateInvoicePdfAsync_AsTenant_RejectsOtherTenantInvoice);
        var clock = new FakeClock();
        var seed = await SeedAsync(dbName, clock);

        var tenantA = FakeCurrentUserService.Tenant(seed.TenantAUserId, "tenantA@mbhms.vn");
        await using var db = CreateDb(dbName, clock, tenantA);
        var pdfService = CreatePdfService(db, tenantA, clock);

        await Assert.ThrowsAsync<ForbiddenAccessException>(
            () => pdfService.GenerateInvoicePdfAsync(seed.PaidInvoiceBId));
    }
}
