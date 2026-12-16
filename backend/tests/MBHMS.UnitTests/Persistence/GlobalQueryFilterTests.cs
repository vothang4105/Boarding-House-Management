using System.Security.Claims;
using MBHMS.Application.Common.Interfaces;
using MBHMS.Domain.Entities;
using MBHMS.Domain.Enums;
using MBHMS.Infrastructure.Persistence;
using MBHMS.Infrastructure.Persistence.Interceptors;
using MBHMS.Infrastructure.Services;
using MBHMS.WebApi.Services;
using Microsoft.AspNetCore.Http;
using Microsoft.EntityFrameworkCore;
using Xunit;

namespace MBHMS.UnitTests.Persistence;

public class GlobalQueryFilterTests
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

        public static FakeCurrentUserService Owner(Guid userId) => new()
        {
            UserId = userId,
            Email = "owner@mbhms.vn",
            Role = UserRole.Owner
        };

        public static FakeCurrentUserService Manager(Guid userId, params Guid[] buildingIds) => new()
        {
            UserId = userId,
            Email = "manager@mbhms.vn",
            Role = UserRole.Manager,
            AssignedBuildingIds = buildingIds
        };

        public static FakeCurrentUserService Tenant(Guid userId) => new()
        {
            UserId = userId,
            Email = "tenant@mbhms.vn",
            Role = UserRole.Tenant
        };

        public static FakeCurrentUserService Anonymous() => new();
    }

    private sealed record SeededIds(
        string DbName,
        Guid OwnerUserId,
        Guid ManagerAUserId,
        Guid ManagerBUserId,
        Guid TenantA101UserId,
        Guid TenantA102UserId,
        Guid BuildingAId,
        Guid BuildingBId,
        Guid RoomA101Id,
        Guid RoomA102Id,
        Guid RoomA103EmptyId,
        Guid RoomB201Id,
        Guid ContractA101Id,
        Guid ContractA102Id,
        Guid ContractB201Id,
        Guid SentInvoiceA101Id,
        Guid DraftInvoiceA101Id,
        Guid SentInvoiceA102Id,
        Guid SentInvoiceB201Id);

    private static AppDbContext CreateInMemoryContext(string dbName, ICurrentUserService currentUser)
    {
        var options = new DbContextOptionsBuilder<AppDbContext>()
            .UseInMemoryDatabase(databaseName: dbName)
            .Options;

        var interceptor = new AuditableEntitySaveChangesInterceptor(new DateTimeProvider(), currentUser);
        return new AppDbContext(options, interceptor, currentUser);
    }

    private static async Task<SeededIds> SeedTwoBuildingScenarioAsync()
    {
        var dbName = $"MBHMS_QueryFilterTest_{Guid.NewGuid():N}";
        var now = new DateTimeProvider().NowOffset;

        var ownerUser = new User
        {
            Id = Guid.NewGuid(),
            Email = "lan.owner@mbhms.vn",
            PasswordHash = "hash",
            FullName = "Nguyễn Thị Lan",
            PhoneNumber = "0909000001",
            Role = UserRole.Owner
        };
        var managerAUser = new User
        {
            Id = Guid.NewGuid(),
            Email = "manager.a@mbhms.vn",
            PasswordHash = "hash",
            FullName = "Quản lý Dãy A",
            PhoneNumber = "0909000002",
            Role = UserRole.Manager
        };
        var managerBUser = new User
        {
            Id = Guid.NewGuid(),
            Email = "manager.b@mbhms.vn",
            PasswordHash = "hash",
            FullName = "Quản lý Dãy B",
            PhoneNumber = "0909000003",
            Role = UserRole.Manager
        };
        var tenantA101User = new User
        {
            Id = Guid.NewGuid(),
            Email = "sv.a101@mbhms.vn",
            PasswordHash = "hash",
            FullName = "Sinh viên A101",
            PhoneNumber = "0909000101",
            Role = UserRole.Tenant
        };
        var tenantA102User = new User
        {
            Id = Guid.NewGuid(),
            Email = "sv.a102@mbhms.vn",
            PasswordHash = "hash",
            FullName = "Sinh viên A102",
            PhoneNumber = "0909000102",
            Role = UserRole.Tenant
        };
        var tenantB201User = new User
        {
            Id = Guid.NewGuid(),
            Email = "sv.b201@mbhms.vn",
            PasswordHash = "hash",
            FullName = "Sinh viên B201",
            PhoneNumber = "0909000201",
            Role = UserRole.Tenant
        };

        var buildingA = new Building
        {
            Id = Guid.NewGuid(),
            Name = "Dãy A - Khu ĐHQG",
            Address = "P. Linh Trung, TP. Thủ Đức",
            TotalRooms = 24,
            ManagerId = managerAUser.Id
        };
        var buildingB = new Building
        {
            Id = Guid.NewGuid(),
            Name = "Dãy B - Khu ĐHQG",
            Address = "P. Đông Hòa, TP. Dĩ An",
            TotalRooms = 20,
            ManagerId = managerBUser.Id
        };

        var roomA101 = new Room
        {
            Id = Guid.NewGuid(),
            BuildingId = buildingA.Id,
            RoomNumber = "A101",
            AreaSquareMeters = 20m,
            BasePrice = 2500000m,
            RoomType = RoomType.Double,
            MaxOccupants = 2,
            Status = RoomStatus.Occupied
        };
        var roomA102 = new Room
        {
            Id = Guid.NewGuid(),
            BuildingId = buildingA.Id,
            RoomNumber = "A102",
            AreaSquareMeters = 20m,
            BasePrice = 2500000m,
            RoomType = RoomType.Double,
            MaxOccupants = 2,
            Status = RoomStatus.Occupied
        };
        var roomA103Empty = new Room
        {
            Id = Guid.NewGuid(),
            BuildingId = buildingA.Id,
            RoomNumber = "A103",
            AreaSquareMeters = 18m,
            BasePrice = 2200000m,
            RoomType = RoomType.Single,
            MaxOccupants = 1,
            Status = RoomStatus.Empty
        };
        var roomB201 = new Room
        {
            Id = Guid.NewGuid(),
            BuildingId = buildingB.Id,
            RoomNumber = "B201",
            AreaSquareMeters = 25m,
            BasePrice = 3000000m,
            RoomType = RoomType.Family,
            MaxOccupants = 4,
            Status = RoomStatus.Occupied
        };

        var tenantA101 = new Tenant
        {
            Id = Guid.NewGuid(),
            UserId = tenantA101User.Id,
            FullName = "Sinh viên A101",
            PhoneNumber = "0909000101",
            IdentityNumber = "079204000101"
        };
        var tenantA102 = new Tenant
        {
            Id = Guid.NewGuid(),
            UserId = tenantA102User.Id,
            FullName = "Sinh viên A102",
            PhoneNumber = "0909000102",
            IdentityNumber = "079204000102"
        };
        var tenantB201 = new Tenant
        {
            Id = Guid.NewGuid(),
            UserId = tenantB201User.Id,
            FullName = "Sinh viên B201",
            PhoneNumber = "0909000201",
            IdentityNumber = "079204000201"
        };

        var contractA101 = new Contract
        {
            Id = Guid.NewGuid(),
            ContractCode = "HD-A101-202611",
            RoomId = roomA101.Id,
            RepresentativeTenantId = tenantA101.Id,
            StartDate = new DateOnly(2026, 9, 1),
            EndDate = new DateOnly(2027, 8, 31),
            MonthlyRent = 2500000m,
            DepositAmount = 2500000m,
            Status = ContractStatus.Active
        };
        var contractA102 = new Contract
        {
            Id = Guid.NewGuid(),
            ContractCode = "HD-A102-202611",
            RoomId = roomA102.Id,
            RepresentativeTenantId = tenantA102.Id,
            StartDate = new DateOnly(2026, 9, 1),
            EndDate = new DateOnly(2027, 8, 31),
            MonthlyRent = 2500000m,
            DepositAmount = 2500000m,
            Status = ContractStatus.Active
        };
        var contractB201 = new Contract
        {
            Id = Guid.NewGuid(),
            ContractCode = "HD-B201-202611",
            RoomId = roomB201.Id,
            RepresentativeTenantId = tenantB201.Id,
            StartDate = new DateOnly(2026, 9, 1),
            EndDate = new DateOnly(2027, 8, 31),
            MonthlyRent = 3000000m,
            DepositAmount = 3000000m,
            Status = ContractStatus.Active
        };

        var sentInvoiceA101 = new Invoice
        {
            Id = Guid.NewGuid(),
            InvoiceCode = "HD202611A101",
            ContractId = contractA101.Id,
            RoomId = roomA101.Id,
            BillingMonth = "2026-11",
            RoomPriceSnapshot = 2500000m,
            TotalAmount = 2800000m,
            Status = InvoiceStatus.Sent,
            DueDate = new DateOnly(2026, 12, 5)
        };
        var draftInvoiceA101 = new Invoice
        {
            Id = Guid.NewGuid(),
            InvoiceCode = "HD202612A101",
            ContractId = contractA101.Id,
            RoomId = roomA101.Id,
            BillingMonth = "2026-12",
            RoomPriceSnapshot = 2500000m,
            TotalAmount = 2800000m,
            Status = InvoiceStatus.Draft,
            DueDate = new DateOnly(2027, 1, 5)
        };
        var sentInvoiceA102 = new Invoice
        {
            Id = Guid.NewGuid(),
            InvoiceCode = "HD202611A102",
            ContractId = contractA102.Id,
            RoomId = roomA102.Id,
            BillingMonth = "2026-11",
            RoomPriceSnapshot = 2500000m,
            TotalAmount = 2900000m,
            Status = InvoiceStatus.Sent,
            DueDate = new DateOnly(2026, 12, 5)
        };
        var sentInvoiceB201 = new Invoice
        {
            Id = Guid.NewGuid(),
            InvoiceCode = "HD202611B201",
            ContractId = contractB201.Id,
            RoomId = roomB201.Id,
            BillingMonth = "2026-11",
            RoomPriceSnapshot = 3000000m,
            TotalAmount = 3500000m,
            Status = InvoiceStatus.Sent,
            DueDate = new DateOnly(2026, 12, 5)
        };

        await using (var seedCtx = CreateInMemoryContext(dbName, FakeCurrentUserService.Owner(ownerUser.Id)))
        {
            seedCtx.Users.AddRange(ownerUser, managerAUser, managerBUser, tenantA101User, tenantA102User, tenantB201User);
            seedCtx.Buildings.AddRange(buildingA, buildingB);
            seedCtx.Rooms.AddRange(roomA101, roomA102, roomA103Empty, roomB201);
            seedCtx.RoomImages.AddRange(
                new RoomImage { RoomId = roomA103Empty.Id, ImageKey = "a103.jpg", IsPrimary = true, CreatedAt = now },
                new RoomImage { RoomId = roomB201.Id, ImageKey = "b201.jpg", IsPrimary = true, CreatedAt = now });
            seedCtx.ViewingRequests.AddRange(
                new ViewingRequest { RoomId = roomA103Empty.Id, GuestName = "Khách A", GuestPhoneNumber = "0911111111", PreferredTime = now, CreatedAt = now, UpdatedAt = now },
                new ViewingRequest { RoomId = roomB201.Id, GuestName = "Khách B", GuestPhoneNumber = "0922222222", PreferredTime = now, CreatedAt = now, UpdatedAt = now });
            seedCtx.Tenants.AddRange(tenantA101, tenantA102, tenantB201);
            seedCtx.Contracts.AddRange(contractA101, contractA102, contractB201);
            seedCtx.ContractMembers.AddRange(
                new ContractMember { ContractId = contractA101.Id, FullName = "Bạn cùng phòng A101", JoinedAt = new DateOnly(2026, 9, 1) },
                new ContractMember { ContractId = contractB201.Id, FullName = "Bạn cùng phòng B201", JoinedAt = new DateOnly(2026, 9, 1) });
            seedCtx.ElectricityReadings.AddRange(
                new ElectricityReading { RoomId = roomA101.Id, BillingMonth = "2026-11", OldIndex = 100, NewIndex = 180, UsageKwh = 80, ClientSyncId = Guid.NewGuid(), RecordedByUserId = managerAUser.Id, RecordedAt = now, CreatedAt = now },
                new ElectricityReading { RoomId = roomA102.Id, BillingMonth = "2026-11", OldIndex = 200, NewIndex = 290, UsageKwh = 90, ClientSyncId = Guid.NewGuid(), RecordedByUserId = managerAUser.Id, RecordedAt = now, CreatedAt = now },
                new ElectricityReading { RoomId = roomB201.Id, BillingMonth = "2026-11", OldIndex = 300, NewIndex = 410, UsageKwh = 110, ClientSyncId = Guid.NewGuid(), RecordedByUserId = managerBUser.Id, RecordedAt = now, CreatedAt = now });
            seedCtx.Invoices.AddRange(sentInvoiceA101, draftInvoiceA101, sentInvoiceA102, sentInvoiceB201);
            seedCtx.InvoiceExtraFees.AddRange(
                new InvoiceExtraFee { InvoiceId = sentInvoiceA101.Id, FeeName = "Thẻ từ A101", Amount = 50000m, CreatedAt = now },
                new InvoiceExtraFee { InvoiceId = sentInvoiceB201.Id, FeeName = "Thẻ từ B201", Amount = 50000m, CreatedAt = now });
            seedCtx.PaymentTransactions.AddRange(
                new PaymentTransaction { InvoiceId = sentInvoiceA101.Id, ExternalTransactionId = "SEPAY-A101", Amount = 2800000m, PaymentMethod = PaymentMethod.SePayVietQR, TransactionDate = now, CreatedAt = now },
                new PaymentTransaction { InvoiceId = sentInvoiceB201.Id, ExternalTransactionId = "SEPAY-B201", Amount = 3500000m, PaymentMethod = PaymentMethod.SePayVietQR, TransactionDate = now, CreatedAt = now });

            var ticketA101 = new Ticket
            {
                Id = Guid.NewGuid(),
                TicketCode = "TK-A101",
                RoomId = roomA101.Id,
                TenantId = tenantA101.Id,
                Title = "Hỏng vòi nước A101",
                Description = "Rò nước",
                CreatedAt = now,
                UpdatedAt = now
            };
            var ticketB201 = new Ticket
            {
                Id = Guid.NewGuid(),
                TicketCode = "TK-B201",
                RoomId = roomB201.Id,
                TenantId = tenantB201.Id,
                Title = "Hỏng đèn B201",
                Description = "Cháy bóng",
                CreatedAt = now,
                UpdatedAt = now
            };
            seedCtx.Tickets.AddRange(ticketA101, ticketB201);
            seedCtx.TicketComments.AddRange(
                new TicketComment { TicketId = ticketA101.Id, UserId = managerAUser.Id, Content = "Đang sửa A101", CreatedAt = now },
                new TicketComment { TicketId = ticketB201.Id, UserId = managerBUser.Id, Content = "Đang sửa B201", CreatedAt = now });

            seedCtx.Notifications.AddRange(
                new Notification { UserId = ownerUser.Id, Title = "Tin cho Owner", Content = "Báo cáo", Type = NotificationType.System, CreatedAt = now },
                new Notification { UserId = tenantA101User.Id, Title = "Tin cho A101", Content = "Hóa đơn A101", Type = NotificationType.Invoice, CreatedAt = now },
                new Notification { UserId = tenantA102User.Id, Title = "Tin cho A102", Content = "Hóa đơn A102", Type = NotificationType.Invoice, CreatedAt = now });

            seedCtx.AuditLogs.Add(new AuditLog
            {
                EntityName = nameof(Contract),
                EntityId = contractA101.Id,
                Action = AuditAction.Insert,
                NewValues = "{\"ContractCode\":\"HD-A101-202611\"}",
                PerformedByUserId = ownerUser.Id,
                Timestamp = now
            });

            await seedCtx.SaveChangesAsync();
        }

        return new SeededIds(
            dbName,
            ownerUser.Id,
            managerAUser.Id,
            managerBUser.Id,
            tenantA101User.Id,
            tenantA102User.Id,
            buildingA.Id,
            buildingB.Id,
            roomA101.Id,
            roomA102.Id,
            roomA103Empty.Id,
            roomB201.Id,
            contractA101.Id,
            contractA102.Id,
            contractB201.Id,
            sentInvoiceA101.Id,
            draftInvoiceA101.Id,
            sentInvoiceA102.Id,
            sentInvoiceB201.Id);
    }

    [Fact]
    public async Task TestCase1_ManagerScope_BR14_ManagerA_ShouldOnlySeeBuildingA_AndZeroRecordsFromBuildingB()
    {
        var seeded = await SeedTwoBuildingScenarioAsync();

        // Act: Truy vấn dưới ngữ cảnh Manager A
        await using var managerACtx = CreateInMemoryContext(
            seeded.DbName,
            FakeCurrentUserService.Manager(seeded.ManagerAUserId, seeded.BuildingAId));

        var buildingsA = await managerACtx.Buildings.ToListAsync();
        var roomsA = await managerACtx.Rooms.ToListAsync();
        var roomImagesA = await managerACtx.RoomImages.ToListAsync();
        var viewingRequestsA = await managerACtx.ViewingRequests.ToListAsync();
        var contractsA = await managerACtx.Contracts.ToListAsync();
        var membersA = await managerACtx.ContractMembers.ToListAsync();
        var readingsA = await managerACtx.ElectricityReadings.ToListAsync();
        var invoicesA = await managerACtx.Invoices.ToListAsync();
        var extraFeesA = await managerACtx.InvoiceExtraFees.ToListAsync();
        var paymentsA = await managerACtx.PaymentTransactions.ToListAsync();
        var ticketsA = await managerACtx.Tickets.ToListAsync();
        var commentsA = await managerACtx.TicketComments.ToListAsync();
        var auditLogsA = await managerACtx.AuditLogs.ToListAsync();

        // Assert: Chỉ có dữ liệu Dãy A, tuyệt đối 0 bản ghi Dãy B
        Assert.Single(buildingsA);
        Assert.Equal(seeded.BuildingAId, buildingsA[0].Id);

        Assert.Equal(3, roomsA.Count);
        Assert.All(roomsA, r => Assert.Equal(seeded.BuildingAId, r.BuildingId));
        Assert.DoesNotContain(roomsA, r => r.Id == seeded.RoomB201Id);

        Assert.Single(roomImagesA);
        Assert.Single(viewingRequestsA);
        Assert.Equal("Khách A", viewingRequestsA[0].GuestName);

        Assert.Equal(2, contractsA.Count);
        Assert.DoesNotContain(contractsA, c => c.Id == seeded.ContractB201Id);

        Assert.Single(membersA);
        Assert.Equal(2, readingsA.Count);

        Assert.Equal(3, invoicesA.Count); // Manager A thấy cả SENT lẫn DRAFT của Dãy A
        Assert.DoesNotContain(invoicesA, i => i.Id == seeded.SentInvoiceB201Id);

        Assert.Single(extraFeesA);
        Assert.Single(paymentsA);

        Assert.Single(ticketsA);
        Assert.Equal("TK-A101", ticketsA[0].TicketCode);
        Assert.Single(commentsA);

        // Manager không được đọc bảng AuditLogs
        Assert.Empty(auditLogsA);

        // Kiểm chứng đối xứng: Chuyển sang Manager B ngay trên cùng IModel đã cache -> chỉ thấy Dãy B
        await using var managerBCtx = CreateInMemoryContext(
            seeded.DbName,
            FakeCurrentUserService.Manager(seeded.ManagerBUserId, seeded.BuildingBId));

        var roomsB = await managerBCtx.Rooms.ToListAsync();
        Assert.Single(roomsB);
        Assert.Equal(seeded.RoomB201Id, roomsB[0].Id);
    }

    [Fact]
    public async Task TestCase2_OwnerScope_ShouldSeeFullDataAcrossAllBuildings()
    {
        var seeded = await SeedTwoBuildingScenarioAsync();

        await using var ownerCtx = CreateInMemoryContext(
            seeded.DbName,
            FakeCurrentUserService.Owner(seeded.OwnerUserId));

        Assert.Equal(2, await ownerCtx.Buildings.CountAsync());
        Assert.Equal(4, await ownerCtx.Rooms.CountAsync());
        Assert.Equal(2, await ownerCtx.ViewingRequests.CountAsync());
        Assert.Equal(3, await ownerCtx.Contracts.CountAsync());
        Assert.Equal(4, await ownerCtx.Invoices.CountAsync());
        Assert.Equal(2, await ownerCtx.Tickets.CountAsync());
        Assert.Equal(1, await ownerCtx.AuditLogs.CountAsync());

        // Nhưng hộp thông báo In-app của Owner chỉ trả về tin gửi cho chính Owner
        var ownerNotifications = await ownerCtx.Notifications.ToListAsync();
        Assert.Single(ownerNotifications);
        Assert.Equal(seeded.OwnerUserId, ownerNotifications[0].UserId);
    }

    [Fact]
    public async Task TestCase3_TenantScope_TenantA101_ShouldOnlySeeOwnRoomData_AndHideDraftInvoices()
    {
        var seeded = await SeedTwoBuildingScenarioAsync();

        await using var tenantCtx = CreateInMemoryContext(
            seeded.DbName,
            FakeCurrentUserService.Tenant(seeded.TenantA101UserId));

        var contracts = await tenantCtx.Contracts
            .Include(c => c.Room)
            .ThenInclude(r => r.Building)
            .ToListAsync();
        var invoices = await tenantCtx.Invoices.ToListAsync();
        var readings = await tenantCtx.ElectricityReadings.ToListAsync();
        var tickets = await tenantCtx.Tickets.ToListAsync();
        var tenantProfiles = await tenantCtx.Tenants.ToListAsync();
        var notifications = await tenantCtx.Notifications.ToListAsync();
        var viewingRequests = await tenantCtx.ViewingRequests.ToListAsync();
        var auditLogs = await tenantCtx.AuditLogs.ToListAsync();

        // Chỉ đọc được hợp đồng phòng A101 (kèm thông tin phòng/dãy), không thấy phòng A102 hay B201
        Assert.Single(contracts);
        Assert.Equal(seeded.ContractA101Id, contracts[0].Id);
        Assert.Equal("A101", contracts[0].Room.RoomNumber);
        Assert.Equal("Dãy A - Khu ĐHQG", contracts[0].Room.Building.Name);

        // Chỉ thấy hóa đơn SENT của A101; ẩn cả hóa đơn DRAFT của A101 lẫn hóa đơn A102/B201 (FR-27)
        Assert.Single(invoices);
        Assert.Equal(seeded.SentInvoiceA101Id, invoices[0].Id);
        Assert.DoesNotContain(invoices, i => i.Id == seeded.DraftInvoiceA101Id);
        Assert.DoesNotContain(invoices, i => i.Id == seeded.SentInvoiceA102Id);

        // Chỉ thấy hồ sơ CCCD, lịch sử điện, ticket và thông báo của chính mình
        Assert.Single(tenantProfiles);
        Assert.Equal(seeded.TenantA101UserId, tenantProfiles[0].UserId);
        Assert.Single(readings);
        Assert.Equal(seeded.RoomA101Id, readings[0].RoomId);
        Assert.Single(tickets);
        Assert.Equal("TK-A101", tickets[0].TicketCode);
        Assert.Single(notifications);
        Assert.Equal(seeded.TenantA101UserId, notifications[0].UserId);

        // Không được phép đọc đơn xem phòng hoặc nhật ký kiểm toán nội bộ
        Assert.Empty(viewingRequests);
        Assert.Empty(auditLogs);
    }

    [Fact]
    public async Task TestCase4_SoftDelete_And_IgnoreQueryFilters_ShouldWorkAsDocumented()
    {
        var seeded = await SeedTwoBuildingScenarioAsync();

        // Xóa mềm phòng trống A103 dưới quyền Owner
        await using (var deleteCtx = CreateInMemoryContext(seeded.DbName, FakeCurrentUserService.Owner(seeded.OwnerUserId)))
        {
            var roomToDelete = await deleteCtx.Rooms.SingleAsync(r => r.Id == seeded.RoomA103EmptyId);
            deleteCtx.Rooms.Remove(roomToDelete);
            await deleteCtx.SaveChangesAsync();
        }

        // 1. Truy vấn thường (kể cả Owner) tự động ẩn bản ghi IsDeleted = true (và ẩn luôn RoomImages con)
        await using var ownerCtx = CreateInMemoryContext(seeded.DbName, FakeCurrentUserService.Owner(seeded.OwnerUserId));
        var activeRooms = await ownerCtx.Rooms.ToListAsync();
        Assert.Equal(3, activeRooms.Count);
        Assert.DoesNotContain(activeRooms, r => r.Id == seeded.RoomA103EmptyId);
        Assert.Single(await ownerCtx.RoomImages.ToListAsync());

        // 2. Truy vấn kèm .IgnoreQueryFilters() vẫn lấy lại được bản ghi đã xóa mềm phục vụ kiểm toán
        var allRoomsIncludingDeleted = await ownerCtx.Rooms.IgnoreQueryFilters().ToListAsync();
        Assert.Equal(4, allRoomsIncludingDeleted.Count);
        var deletedRoom = Assert.Single(allRoomsIncludingDeleted, r => r.Id == seeded.RoomA103EmptyId);
        Assert.True(deletedRoom.IsDeleted);
        Assert.NotNull(deletedRoom.DeletedAt);

        // 3. Kịch bản Guest chưa đăng nhập: mặc định bị chặn (0 phòng), chỉ đọc qua IgnoreQueryFilters + điều kiện tường minh
        await using var anonCtx = CreateInMemoryContext(seeded.DbName, FakeCurrentUserService.Anonymous());
        Assert.Empty(await anonCtx.Rooms.ToListAsync());

        var publicEmptyRooms = await anonCtx.Rooms
            .IgnoreQueryFilters()
            .Where(r => !r.IsDeleted && r.Status == RoomStatus.Empty)
            .ToListAsync();
        Assert.Empty(publicEmptyRooms); // vì phòng trống A103 vừa xóa mềm
    }

    [Fact]
    public void TestCase5_CurrentUserService_ShouldParseJwtClaimsAccurately()
    {
        var userId = Guid.NewGuid();
        var buildingAId = Guid.NewGuid();
        var buildingBId = Guid.NewGuid();

        var claims = new[]
        {
            new Claim(ClaimTypes.NameIdentifier, userId.ToString()),
            new Claim(ClaimTypes.Email, "bao.manager@mbhms.vn"),
            new Claim(ClaimTypes.Role, "MANAGER"),
            new Claim("building_ids", $"[\"{buildingAId}\",\"{buildingBId}\"]")
        };

        var identity = new ClaimsIdentity(claims, authenticationType: "Bearer");
        var httpContext = new DefaultHttpContext { User = new ClaimsPrincipal(identity) };
        var accessor = new HttpContextAccessor { HttpContext = httpContext };

        var service = new CurrentUserService(accessor);

        Assert.True(service.IsAuthenticated);
        Assert.Equal(userId, service.UserId);
        Assert.Equal("bao.manager@mbhms.vn", service.Email);
        Assert.Equal(UserRole.Manager, service.Role);
        Assert.True(service.IsManager);
        Assert.False(service.IsOwner);
        Assert.False(service.IsTenant);
        Assert.Equal(new[] { buildingAId, buildingBId }, service.AssignedBuildingIds);
    }
}
