using System.Text.Json;
using MBHMS.Application.Common.Interfaces;
using MBHMS.Domain.Common;
using MBHMS.Domain.Entities;
using MBHMS.Domain.Enums;
using MBHMS.Infrastructure.Persistence;
using MBHMS.Infrastructure.Persistence.Interceptors;
using MBHMS.Infrastructure.Services;
using Microsoft.EntityFrameworkCore;
using Xunit;

namespace MBHMS.UnitTests.Persistence;

public class AuditLogInterceptorTests
{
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

        public static FakeCurrentUserService Manager(Guid userId) => new()
        {
            UserId = userId,
            Email = "manager.a@mbhms.vn",
            Role = UserRole.Manager
        };

        public static FakeCurrentUserService Owner(Guid userId) => new()
        {
            UserId = userId,
            Email = "owner@mbhms.vn",
            Role = UserRole.Owner
        };

        public static FakeCurrentUserService SystemJob() => new();
    }

    private readonly IDateTimeProvider _dateTimeProvider = new DateTimeProvider();

    private AppDbContext CreateContext(string dbName, ICurrentUserService currentUserService)
    {
        var options = new DbContextOptionsBuilder<AppDbContext>()
            .UseInMemoryDatabase(dbName)
            .Options;

        var auditableInterceptor = new AuditableEntitySaveChangesInterceptor(_dateTimeProvider, currentUserService);
        var auditLogInterceptor = new AuditLogSaveChangesInterceptor(_dateTimeProvider, currentUserService);

        return new AppDbContext(options, auditableInterceptor, currentUserService, auditLogInterceptor);
    }

    private static Contract BuildSampleContract(Guid roomId, Guid tenantId, string? terminationReason = null) => new()
    {
        ContractCode = "HD-2026-A101",
        RoomId = roomId,
        RepresentativeTenantId = tenantId,
        StartDate = new DateOnly(2026, 5, 1),
        EndDate = new DateOnly(2027, 5, 1),
        MonthlyRent = 3_200_000m,
        DepositAmount = 3_200_000m,
        VehicleCount = 2,
        Status = ContractStatus.Active,
        TerminationReason = terminationReason
    };

    private static Invoice BuildSampleInvoice(Guid contractId, Guid roomId) => new()
    {
        InvoiceCode = "MBHMS-INV202611A101",
        ContractId = contractId,
        RoomId = roomId,
        BillingMonth = "2026-11",
        RoomPriceSnapshot = 2_500_000m,
        ElectricityUsageKwh = 100,
        ElectricityPriceSnapshot = 3_500m,
        ElectricityAmount = 350_000m,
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
        TotalAmount = 3_120_000m,
        Status = InvoiceStatus.Sent,
        DueDate = new DateOnly(2026, 12, 5)
    };

    [Fact]
    public async Task TestCase1_Insert_Contract_And_Invoice_ShouldWriteInsertAuditLogsWithVietnameseJson()
    {
        var dbName = $"AuditLog_Insert_{Guid.NewGuid()}";
        var managerId = Guid.NewGuid();
        var roomId = Guid.NewGuid();
        var tenantId = Guid.NewGuid();

        await using (var context = CreateContext(dbName, FakeCurrentUserService.Manager(managerId)))
        {
            var contract = BuildSampleContract(roomId, tenantId, "Ghi chú bàn giao phòng sạch sẽ");
            var invoice = BuildSampleInvoice(contract.Id, roomId);

            context.Contracts.Add(contract);
            context.Invoices.Add(invoice);
            await context.SaveChangesAsync();
        }

        await using var verifyContext = CreateContext(dbName, FakeCurrentUserService.Owner(Guid.NewGuid()));
        var logs = await verifyContext.AuditLogs.OrderBy(l => l.EntityName).ToListAsync();

        Assert.Equal(2, logs.Count);

        var contractLog = Assert.Single(logs, l => l.EntityName == nameof(Contract));
        Assert.Equal(AuditAction.Insert, contractLog.Action);
        Assert.Null(contractLog.OldValues);
        Assert.NotNull(contractLog.NewValues);
        Assert.Equal(managerId, contractLog.PerformedByUserId);
        Assert.Equal(TimeSpan.FromHours(7), contractLog.Timestamp.Offset);
        Assert.Contains("Ghi chú bàn giao phòng sạch sẽ", contractLog.NewValues);

        using (var contractJson = JsonDocument.Parse(contractLog.NewValues))
        {
            Assert.Equal("HD-2026-A101", contractJson.RootElement.GetProperty("ContractCode").GetString());
            Assert.Equal("Active", contractJson.RootElement.GetProperty("Status").GetString());
            Assert.Equal(3_200_000m, contractJson.RootElement.GetProperty("MonthlyRent").GetDecimal());
        }

        var invoiceLog = Assert.Single(logs, l => l.EntityName == nameof(Invoice));
        Assert.Equal(AuditAction.Insert, invoiceLog.Action);
        Assert.Null(invoiceLog.OldValues);
        Assert.NotNull(invoiceLog.NewValues);
        Assert.Equal(managerId, invoiceLog.PerformedByUserId);

        using var invoiceJson = JsonDocument.Parse(invoiceLog.NewValues);
        Assert.Equal("MBHMS-INV202611A101", invoiceJson.RootElement.GetProperty("InvoiceCode").GetString());
        Assert.Equal("Sent", invoiceJson.RootElement.GetProperty("Status").GetString());
        Assert.Equal(3_120_000m, invoiceJson.RootElement.GetProperty("TotalAmount").GetDecimal());
    }

    [Fact]
    public async Task TestCase2_Update_InvoiceStatusAndTotalAmount_ShouldRecordOnlyChangedFieldsDiff()
    {
        var dbName = $"AuditLog_UpdateDiff_{Guid.NewGuid()}";
        var ownerId = Guid.NewGuid();
        var invoiceId = Guid.Empty;
        var paidTime = new DateTimeOffset(2026, 12, 3, 14, 30, 0, TimeSpan.FromHours(7));

        await using (var context = CreateContext(dbName, FakeCurrentUserService.Owner(ownerId)))
        {
            var invoice = BuildSampleInvoice(Guid.NewGuid(), Guid.NewGuid());
            invoiceId = invoice.Id;
            context.Invoices.Add(invoice);
            await context.SaveChangesAsync();
        }

        await using (var updateContext = CreateContext(dbName, FakeCurrentUserService.Owner(ownerId)))
        {
            var invoice = await updateContext.Invoices.IgnoreQueryFilters().SingleAsync(i => i.Id == invoiceId);
            invoice.Status = InvoiceStatus.Paid;
            invoice.PaymentMethod = PaymentMethod.SePayVietQR;
            invoice.PaidAt = paidTime;
            invoice.ExtraFeesAmount = 150_000m;
            invoice.TotalAmount = 3_270_000m;

            await updateContext.SaveChangesAsync();
        }

        await using var verifyContext = CreateContext(dbName, FakeCurrentUserService.Owner(ownerId));
        var updateLog = await verifyContext.AuditLogs
            .SingleAsync(l => l.EntityId == invoiceId && l.Action == AuditAction.Update);

        Assert.Equal(nameof(Invoice), updateLog.EntityName);
        Assert.Equal(ownerId, updateLog.PerformedByUserId);
        Assert.NotNull(updateLog.OldValues);
        Assert.NotNull(updateLog.NewValues);

        using var oldDoc = JsonDocument.Parse(updateLog.OldValues);
        using var newDoc = JsonDocument.Parse(updateLog.NewValues);

        // Chỉ chứa đúng các thuộc tính nghiệp vụ thay đổi
        Assert.Equal("Sent", oldDoc.RootElement.GetProperty("Status").GetString());
        Assert.Equal("Paid", newDoc.RootElement.GetProperty("Status").GetString());
        Assert.Equal(3_120_000m, oldDoc.RootElement.GetProperty("TotalAmount").GetDecimal());
        Assert.Equal(3_270_000m, newDoc.RootElement.GetProperty("TotalAmount").GetDecimal());
        Assert.Equal("SePayVietQR", newDoc.RootElement.GetProperty("PaymentMethod").GetString());

        // Không ghi thừa các trường không đổi hoặc trường hạ tầng UpdatedAt/UpdatedBy
        Assert.False(newDoc.RootElement.TryGetProperty("RoomPriceSnapshot", out _));
        Assert.False(newDoc.RootElement.TryGetProperty("InvoiceCode", out _));
        Assert.False(newDoc.RootElement.TryGetProperty("UpdatedAt", out _));
        Assert.False(newDoc.RootElement.TryGetProperty("UpdatedBy", out _));
    }

    [Fact]
    public async Task TestCase3_Update_WithoutBusinessFieldChanges_ShouldNotWriteEmptyAuditLog()
    {
        var dbName = $"AuditLog_NoOpUpdate_{Guid.NewGuid()}";
        var managerId = Guid.NewGuid();
        var contractId = Guid.Empty;

        await using (var context = CreateContext(dbName, FakeCurrentUserService.Manager(managerId)))
        {
            var contract = BuildSampleContract(Guid.NewGuid(), Guid.NewGuid());
            contractId = contract.Id;
            context.Contracts.Add(contract);
            await context.SaveChangesAsync();
        }

        await using (var noOpContext = CreateContext(dbName, FakeCurrentUserService.Manager(managerId)))
        {
            var contract = await noOpContext.Contracts.IgnoreQueryFilters().SingleAsync(c => c.Id == contractId);
            noOpContext.Entry(contract).State = EntityState.Modified;
            await noOpContext.SaveChangesAsync();
        }

        await using var verifyContext = CreateContext(dbName, FakeCurrentUserService.Owner(Guid.NewGuid()));
        var logs = await verifyContext.AuditLogs.Where(l => l.EntityId == contractId).ToListAsync();

        // Chỉ có duy nhất 1 bản ghi Insert ban đầu, không sinh thêm bản ghi Update rỗng
        Assert.Single(logs);
        Assert.Equal(AuditAction.Insert, logs[0].Action);
    }

    [Fact]
    public async Task TestCase4_SoftDelete_Contract_ViaRemove_ShouldClassifyAsDeleteAuditAction()
    {
        var dbName = $"AuditLog_SoftDelete_{Guid.NewGuid()}";
        var ownerId = Guid.NewGuid();
        var contractId = Guid.Empty;

        await using (var context = CreateContext(dbName, FakeCurrentUserService.Owner(ownerId)))
        {
            var contract = BuildSampleContract(Guid.NewGuid(), Guid.NewGuid(), "Khách chuyển nơi công tác");
            contractId = contract.Id;
            context.Contracts.Add(contract);
            await context.SaveChangesAsync();
        }

        await using (var deleteContext = CreateContext(dbName, FakeCurrentUserService.Owner(ownerId)))
        {
            var contract = await deleteContext.Contracts.IgnoreQueryFilters().SingleAsync(c => c.Id == contractId);
            deleteContext.Contracts.Remove(contract);
            await deleteContext.SaveChangesAsync();
        }

        await using var verifyContext = CreateContext(dbName, FakeCurrentUserService.Owner(ownerId));
        var softDeletedContract = await verifyContext.Contracts.IgnoreQueryFilters().SingleAsync(c => c.Id == contractId);
        Assert.True(softDeletedContract.IsDeleted);
        Assert.NotNull(softDeletedContract.DeletedAt);
        Assert.Equal(ownerId, softDeletedContract.DeletedBy);

        var deleteLog = await verifyContext.AuditLogs
            .SingleAsync(l => l.EntityId == contractId && l.Action == AuditAction.Delete);

        Assert.Equal(nameof(Contract), deleteLog.EntityName);
        Assert.Equal(ownerId, deleteLog.PerformedByUserId);
        Assert.NotNull(deleteLog.OldValues);
        Assert.Null(deleteLog.NewValues);
        Assert.Contains("Khách chuyển nơi công tác", deleteLog.OldValues);

        using var oldDoc = JsonDocument.Parse(deleteLog.OldValues);
        Assert.False(oldDoc.RootElement.GetProperty("IsDeleted").GetBoolean());
    }

    [Fact]
    public async Task TestCase5_SystemBackgroundOperation_WithoutAuthenticatedUser_ShouldStoreNullPerformedByUserId()
    {
        var dbName = $"AuditLog_SystemJob_{Guid.NewGuid()}";
        var invoiceId = Guid.Empty;

        await using (var cronContext = CreateContext(dbName, FakeCurrentUserService.SystemJob()))
        {
            var invoice = BuildSampleInvoice(Guid.NewGuid(), Guid.NewGuid());
            invoiceId = invoice.Id;
            cronContext.Invoices.Add(invoice);
            await cronContext.SaveChangesAsync();
        }

        await using var verifyContext = CreateContext(dbName, FakeCurrentUserService.Owner(Guid.NewGuid()));
        var log = await verifyContext.AuditLogs.SingleAsync(l => l.EntityId == invoiceId);

        Assert.Equal(AuditAction.Insert, log.Action);
        Assert.Null(log.PerformedByUserId);
        Assert.Equal(TimeSpan.FromHours(7), log.Timestamp.Offset);
    }

    [Fact]
    public async Task TestCase6_NonAuditedEntities_ShouldNotGenerateAuditLogs()
    {
        var dbName = $"AuditLog_NonAudited_{Guid.NewGuid()}";
        var ownerId = Guid.NewGuid();

        await using (var context = CreateContext(dbName, FakeCurrentUserService.Owner(ownerId)))
        {
            var room = new Room
            {
                BuildingId = Guid.NewGuid(),
                RoomNumber = "A101",
                AreaSquareMeters = 20m,
                BasePrice = 2_500_000m,
                RoomType = RoomType.Single,
                MaxOccupants = 1,
                Status = RoomStatus.Empty
            };

            var ticket = new Ticket
            {
                TicketCode = "TK-001",
                RoomId = room.Id,
                TenantId = Guid.NewGuid(),
                Title = "Rò rỉ vòi nước",
                Description = "Vòi rửa mặt bị rỉ nước nhẹ",
                Severity = TicketSeverity.High,
                Status = TicketStatus.New,
                CreatedAt = _dateTimeProvider.NowOffset,
                UpdatedAt = _dateTimeProvider.NowOffset
            };

            context.Rooms.Add(room);
            context.Tickets.Add(ticket);
            await context.SaveChangesAsync();

            room.BasePrice = 2_700_000m;
            ticket.Status = TicketStatus.InProgress;
            await context.SaveChangesAsync();
        }

        await using var verifyContext = CreateContext(dbName, FakeCurrentUserService.Owner(ownerId));
        Assert.Empty(await verifyContext.AuditLogs.ToListAsync());
    }

    [Fact]
    public async Task TestCase7_ModifyOrDelete_AuditLogEntry_ShouldThrowInvalidOperationException()
    {
        var dbName = $"AuditLog_Immutable_{Guid.NewGuid()}";
        var ownerId = Guid.NewGuid();
        var auditLogId = Guid.Empty;

        await using (var seedContext = CreateContext(dbName, FakeCurrentUserService.Owner(ownerId)))
        {
            var contract = BuildSampleContract(Guid.NewGuid(), Guid.NewGuid());
            seedContext.Contracts.Add(contract);
            await seedContext.SaveChangesAsync();

            auditLogId = await seedContext.AuditLogs.Select(l => l.Id).SingleAsync();
        }

        // Thử sửa bản ghi AuditLog -> bắt buộc chặn bằng InvalidOperationException
        await using (var modifyContext = CreateContext(dbName, FakeCurrentUserService.Owner(ownerId)))
        {
            var existingLog = await modifyContext.AuditLogs.SingleAsync(l => l.Id == auditLogId);
            existingLog.NewValues = "{\"tampered\": true}";

            await Assert.ThrowsAsync<InvalidOperationException>(() => modifyContext.SaveChangesAsync());
        }

        // Thử xóa bản ghi AuditLog -> bắt buộc chặn bằng InvalidOperationException
        await using (var deleteContext = CreateContext(dbName, FakeCurrentUserService.Owner(ownerId)))
        {
            var existingLog = await deleteContext.AuditLogs.SingleAsync(l => l.Id == auditLogId);
            deleteContext.AuditLogs.Remove(existingLog);

            await Assert.ThrowsAsync<InvalidOperationException>(() => deleteContext.SaveChangesAsync());
        }
    }
}
