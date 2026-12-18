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

namespace MBHMS.UnitTests.Contracts;

public class ContractExpiryReminderTests
{
    private sealed class FakeDateTimeProvider : IDateTimeProvider
    {
        public DateTimeOffset Current { get; set; } = new(2026, 12, 23, 8, 0, 0, TimeSpan.FromHours(7));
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

    private sealed class FakeEmailService : IEmailService
    {
        public List<(string To, string Subject, string Body)> SentEmails { get; } = new();
        public bool ThrowOnSend { get; set; }

        public Task SendEmailAsync(string to, string subject, string body, bool isHtml = true, CancellationToken cancellationToken = default)
        {
            if (ThrowOnSend)
            {
                throw new InvalidOperationException("Simulated Resend network failure");
            }
            SentEmails.Add((to, subject, body));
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

    private static ContractExpiryReminderService CreateService(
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

        return new ContractExpiryReminderService(
            db,
            currentUser,
            clock,
            emailService,
            config,
            NullLogger<ContractExpiryReminderService>.Instance);
    }

    private sealed record SeedData(
        Guid OwnerId,
        Guid ManagerAId,
        Guid Tenant1UserId,
        Guid Tenant2UserId,
        Guid BuildingAId,
        Guid BuildingBId,
        Guid Contract0DaysA,
        Guid Contract15DaysA,
        Guid Contract30DaysB,
        Guid Contract31DaysA,
        Guid ContractOverdueA,
        Guid ContractAlreadyRenewedA,
        Guid ContractInactiveTenantA);

    private static async Task<SeedData> SeedAsync(AppDbContext db, DateOnly today)
    {
        var owner = new User
        {
            Id = Guid.NewGuid(),
            FullName = "Chị Lan Chủ Trọ",
            Email = "owner@mbhms.vn",
            PasswordHash = "hash",
            PhoneNumber = "0900000001",
            Role = UserRole.Owner,
            IsActive = true
        };
        var managerA = new User
        {
            Id = Guid.NewGuid(),
            FullName = "Nguyễn Quản Lý A",
            Email = "managerA@mbhms.vn",
            PasswordHash = "hash",
            PhoneNumber = "0900000002",
            Role = UserRole.Manager,
            IsActive = true
        };
        var tenant1User = new User
        {
            Id = Guid.NewGuid(),
            FullName = "Trần Văn An",
            Email = "an.tenant@mbhms.vn",
            PasswordHash = "hash",
            PhoneNumber = "0901111111",
            Role = UserRole.Tenant,
            IsActive = true
        };
        var tenant2User = new User
        {
            Id = Guid.NewGuid(),
            FullName = "Lê Thị Bình",
            Email = "binh.tenant@mbhms.vn",
            PasswordHash = "hash",
            PhoneNumber = "0902222222",
            Role = UserRole.Tenant,
            IsActive = true
        };
        var inactiveTenantUser = new User
        {
            Id = Guid.NewGuid(),
            FullName = "Phạm Chưa Kích Hoạt",
            Email = "inactive.tenant@mbhms.vn",
            PasswordHash = "hash",
            PhoneNumber = "0903333333",
            Role = UserRole.Tenant,
            IsActive = false
        };

        var buildingA = new Building
        {
            Id = Guid.NewGuid(),
            Name = "Dãy A - Lan Anh",
            Address = "12 Đường 6, Thủ Đức",
            TotalRooms = 10,
            ManagerId = managerA.Id
        };
        var buildingB = new Building
        {
            Id = Guid.NewGuid(),
            Name = "Dãy B - Thảo Nguyên",
            Address = "34 Đường 8, Thủ Đức",
            TotalRooms = 10,
            ManagerId = owner.Id
        };

        var roomA101 = new Room { Id = Guid.NewGuid(), BuildingId = buildingA.Id, RoomNumber = "A101", RoomType = RoomType.Single, AreaSquareMeters = 18, BasePrice = 2200000m, MaxOccupants = 1, Status = RoomStatus.Occupied };
        var roomA102 = new Room { Id = Guid.NewGuid(), BuildingId = buildingA.Id, RoomNumber = "A102", RoomType = RoomType.Double, AreaSquareMeters = 24, BasePrice = 3000000m, MaxOccupants = 2, Status = RoomStatus.Occupied };
        var roomA103 = new Room { Id = Guid.NewGuid(), BuildingId = buildingA.Id, RoomNumber = "A103", RoomType = RoomType.Single, AreaSquareMeters = 18, BasePrice = 2200000m, MaxOccupants = 1, Status = RoomStatus.Occupied };
        var roomA104 = new Room { Id = Guid.NewGuid(), BuildingId = buildingA.Id, RoomNumber = "A104", RoomType = RoomType.Single, AreaSquareMeters = 18, BasePrice = 2200000m, MaxOccupants = 1, Status = RoomStatus.Occupied };
        var roomA105 = new Room { Id = Guid.NewGuid(), BuildingId = buildingA.Id, RoomNumber = "A105", RoomType = RoomType.Single, AreaSquareMeters = 18, BasePrice = 2200000m, MaxOccupants = 1, Status = RoomStatus.Occupied };
        var roomA106 = new Room { Id = Guid.NewGuid(), BuildingId = buildingA.Id, RoomNumber = "A106", RoomType = RoomType.Single, AreaSquareMeters = 18, BasePrice = 2200000m, MaxOccupants = 1, Status = RoomStatus.Occupied };
        var roomB201 = new Room { Id = Guid.NewGuid(), BuildingId = buildingB.Id, RoomNumber = "B201", RoomType = RoomType.Double, AreaSquareMeters = 25, BasePrice = 3500000m, MaxOccupants = 2, Status = RoomStatus.Occupied };

        var tenant1 = new Tenant { Id = Guid.NewGuid(), UserId = tenant1User.Id, FullName = tenant1User.FullName, IdentityNumber = "079201001111", PhoneNumber = tenant1User.PhoneNumber, Email = tenant1User.Email };
        var tenant2 = new Tenant { Id = Guid.NewGuid(), UserId = tenant2User.Id, FullName = tenant2User.FullName, IdentityNumber = "079201002222", PhoneNumber = tenant2User.PhoneNumber, Email = tenant2User.Email };
        var tenantInactive = new Tenant { Id = Guid.NewGuid(), UserId = inactiveTenantUser.Id, FullName = inactiveTenantUser.FullName, IdentityNumber = "079201003333", PhoneNumber = inactiveTenantUser.PhoneNumber, Email = inactiveTenantUser.Email };

        // 0 ngày (hết hạn hôm nay) — Dãy A
        var c0 = new Contract
        {
            Id = Guid.NewGuid(),
            ContractCode = "HD-A101-202601",
            RoomId = roomA101.Id,
            RepresentativeTenantId = tenant1.Id,
            StartDate = today.AddMonths(-12),
            EndDate = today,
            MonthlyRent = 2200000m,
            DepositAmount = 2200000m,
            Status = ContractStatus.Active
        };

        // 15 ngày nữa hết hạn — Dãy A
        var c15 = new Contract
        {
            Id = Guid.NewGuid(),
            ContractCode = "HD-A102-202601",
            RoomId = roomA102.Id,
            RepresentativeTenantId = tenant1.Id,
            StartDate = today.AddMonths(-11),
            EndDate = today.AddDays(15),
            MonthlyRent = 3000000m,
            DepositAmount = 3000000m,
            Status = ContractStatus.Active
        };

        // Đúng biên 30 ngày — Dãy B (Owner làm manager trực tiếp, Tenant 2 active)
        var c30 = new Contract
        {
            Id = Guid.NewGuid(),
            ContractCode = "HD-B201-202601",
            RoomId = roomB201.Id,
            RepresentativeTenantId = tenant2.Id,
            StartDate = today.AddMonths(-11),
            EndDate = today.AddDays(30),
            MonthlyRent = 3500000m,
            DepositAmount = 3500000m,
            Status = ContractStatus.Active
        };

        // 31 ngày (ngoài cửa sổ 30 ngày) — phải bỏ qua
        var c31 = new Contract
        {
            Id = Guid.NewGuid(),
            ContractCode = "HD-A103-202601",
            RoomId = roomA103.Id,
            RepresentativeTenantId = tenant1.Id,
            StartDate = today.AddMonths(-11),
            EndDate = today.AddDays(31),
            MonthlyRent = 2200000m,
            DepositAmount = 2200000m,
            Status = ContractStatus.Active
        };

        // Đã quá hạn 1 ngày — phải bỏ qua
        var cOverdue = new Contract
        {
            Id = Guid.NewGuid(),
            ContractCode = "HD-A104-202512",
            RoomId = roomA104.Id,
            RepresentativeTenantId = tenant1.Id,
            StartDate = today.AddMonths(-12),
            EndDate = today.AddDays(-1),
            MonthlyRent = 2200000m,
            DepositAmount = 2200000m,
            Status = ContractStatus.Active
        };

        // Đã có hợp đồng nối tiếp (Renewed) — phải bỏ qua
        var cAlreadyRenewed = new Contract
        {
            Id = Guid.NewGuid(),
            ContractCode = "HD-A105-202601",
            RoomId = roomA105.Id,
            RepresentativeTenantId = tenant1.Id,
            StartDate = today.AddMonths(-11),
            EndDate = today.AddDays(10),
            MonthlyRent = 2200000m,
            DepositAmount = 2200000m,
            Status = ContractStatus.Active
        };
        var cNextChain = new Contract
        {
            Id = Guid.NewGuid(),
            ContractCode = "HD-A105-202701",
            RoomId = roomA105.Id,
            RepresentativeTenantId = tenant1.Id,
            PreviousContractId = cAlreadyRenewed.Id,
            StartDate = today.AddDays(11),
            EndDate = today.AddDays(375),
            MonthlyRent = 2400000m,
            DepositAmount = 2200000m,
            Status = ContractStatus.Draft
        };

        // Trạng thái DRAFT/TERMINATED/EXPIRED — phải bỏ qua
        var cDraft = new Contract
        {
            Id = Guid.NewGuid(),
            ContractCode = "HD-A106-DRAFT",
            RoomId = roomA106.Id,
            RepresentativeTenantId = tenantInactive.Id,
            StartDate = today.AddMonths(-1),
            EndDate = today.AddDays(5),
            MonthlyRent = 2200000m,
            DepositAmount = 2200000m,
            Status = ContractStatus.Draft
        };
        var cTerminated = new Contract
        {
            Id = Guid.NewGuid(),
            ContractCode = "HD-A106-TERM",
            RoomId = roomA106.Id,
            RepresentativeTenantId = tenantInactive.Id,
            StartDate = today.AddMonths(-6),
            EndDate = today.AddDays(5),
            MonthlyRent = 2200000m,
            DepositAmount = 2200000m,
            Status = ContractStatus.Terminated
        };

        // Hợp đồng ACTIVE 10 ngày của Tenant chưa kích hoạt tài khoản
        var cInactiveTenant = new Contract
        {
            Id = Guid.NewGuid(),
            ContractCode = "HD-A106-202601",
            RoomId = roomA106.Id,
            RepresentativeTenantId = tenantInactive.Id,
            StartDate = today.AddMonths(-11),
            EndDate = today.AddDays(10),
            MonthlyRent = 2200000m,
            DepositAmount = 2200000m,
            Status = ContractStatus.Active
        };

        db.Users.AddRange(owner, managerA, tenant1User, tenant2User, inactiveTenantUser);
        db.Buildings.AddRange(buildingA, buildingB);
        db.Rooms.AddRange(roomA101, roomA102, roomA103, roomA104, roomA105, roomA106, roomB201);
        db.Tenants.AddRange(tenant1, tenant2, tenantInactive);
        db.Contracts.AddRange(c0, c15, c30, c31, cOverdue, cAlreadyRenewed, cNextChain, cDraft, cTerminated, cInactiveTenant);
        await db.SaveChangesAsync();

        return new SeedData(
            owner.Id,
            managerA.Id,
            tenant1User.Id,
            tenant2User.Id,
            buildingA.Id,
            buildingB.Id,
            c0.Id,
            c15.Id,
            c30.Id,
            c31.Id,
            cOverdue.Id,
            cAlreadyRenewed.Id,
            cInactiveTenant.Id);
    }

    [Fact]
    public async Task ProcessExpiringContractsAsync_ScansExact30DayWindowAndExcludesRenewedOverdueDraftTerminated()
    {
        var clock = new FakeDateTimeProvider();
        var anon = new FakeCurrentUserService();
        var email = new FakeEmailService();
        await using var db = CreateDb(nameof(ProcessExpiringContractsAsync_ScansExact30DayWindowAndExcludesRenewedOverdueDraftTerminated), clock, anon);
        var seed = await SeedAsync(db, clock.Today);
        var service = CreateService(db, anon, clock, email);

        var result = await service.ProcessExpiringContractsAsync();

        // Đúng 4 hợp đồng hợp lệ: c0 (0 ngày), cInactiveTenant (10 ngày), c15 (15 ngày), c30 (30 ngày)
        Assert.Equal(4, result.ScannedContracts);
        Assert.Equal(
            new[] { seed.Contract0DaysA, seed.ContractInactiveTenantA, seed.Contract15DaysA, seed.Contract30DaysB },
            result.ExpiringContracts.Select(x => x.ContractId).ToArray());
        Assert.Equal(new[] { 0, 10, 15, 30 }, result.ExpiringContracts.Select(x => x.DaysRemaining).ToArray());

        // Kiểm tra số lượng người nhận:
        // c0 (A): Owner + ManagerA + Tenant1 = 3
        // cInactiveTenant (A): Owner + ManagerA = 2 (bỏ qua Tenant chưa kích hoạt)
        // c15 (A): Owner + ManagerA + Tenant1 = 3
        // c30 (B): Owner + Tenant2 = 2 (Owner đồng thời là Manager B -> không gửi trùng)
        // Tổng = 10 notifications & 10 emails
        Assert.Equal(10, result.NotificationsCreated);
        Assert.Equal(10, result.EmailsSent);
        Assert.Equal(0, result.SkippedDuplicates);

        var savedNotifications = await db.Notifications.IgnoreQueryFilters().ToListAsync();
        Assert.Equal(10, savedNotifications.Count);
        Assert.All(savedNotifications, n => Assert.Equal(NotificationType.Contract, n.Type));
        Assert.DoesNotContain(email.SentEmails, e => e.To == "inactive.tenant@mbhms.vn");
    }

    [Fact]
    public async Task ProcessExpiringContractsAsync_RunTwiceWithin30Days_IsIdempotentAndDoesNotSpam()
    {
        var clock = new FakeDateTimeProvider();
        var anon = new FakeCurrentUserService();
        var email = new FakeEmailService();
        await using var db = CreateDb(nameof(ProcessExpiringContractsAsync_RunTwiceWithin30Days_IsIdempotentAndDoesNotSpam), clock, anon);
        await SeedAsync(db, clock.Today);
        var service = CreateService(db, anon, clock, email);

        var firstRun = await service.ProcessExpiringContractsAsync();
        Assert.Equal(10, firstRun.NotificationsCreated);
        Assert.Equal(10, firstRun.EmailsSent);

        // Chạy lại lần 2 trong cùng ngày -> chống trùng 100%, không tạo mới hay gửi thêm email
        var sameDayRun = await service.ProcessExpiringContractsAsync();
        Assert.Equal(4, sameDayRun.ScannedContracts);
        Assert.Equal(0, sameDayRun.NotificationsCreated);
        Assert.Equal(0, sameDayRun.EmailsSent);
        Assert.Equal(10, sameDayRun.SkippedDuplicates);
        Assert.Equal(10, email.SentEmails.Count);

        // Sang ngày hôm sau: c0 quá hạn (-1 ngày), 3 HĐ cũ vẫn bị skip (7 duplicates), và c31 mới bước vào mốc đúng 30 ngày (+3 thông báo/email)
        clock.Current = clock.Current.AddDays(1);
        var nextDayRun = await service.ProcessExpiringContractsAsync();

        Assert.Equal(4, nextDayRun.ScannedContracts);
        Assert.Equal(3, nextDayRun.NotificationsCreated);
        Assert.Equal(3, nextDayRun.EmailsSent);
        Assert.Equal(7, nextDayRun.SkippedDuplicates);
        Assert.Equal(13, email.SentEmails.Count);
    }

    [Fact]
    public async Task ProcessExpiringContractsAsync_EmailServiceThrows_StillPersistsInAppNotifications()
    {
        var clock = new FakeDateTimeProvider();
        var anon = new FakeCurrentUserService();
        var email = new FakeEmailService { ThrowOnSend = true };
        await using var db = CreateDb(nameof(ProcessExpiringContractsAsync_EmailServiceThrows_StillPersistsInAppNotifications), clock, anon);
        await SeedAsync(db, clock.Today);
        var service = CreateService(db, anon, clock, email);

        var result = await service.ProcessExpiringContractsAsync();

        Assert.Equal(4, result.ScannedContracts);
        Assert.Equal(10, result.NotificationsCreated);
        Assert.Equal(0, result.EmailsSent);
        Assert.Equal(10, await db.Notifications.IgnoreQueryFilters().CountAsync());
    }

    [Fact]
    public async Task GetExpiringContractsAsync_OwnerSeesAllBuildingsSortedByEndDate()
    {
        var clock = new FakeDateTimeProvider();
        var seedUser = new FakeCurrentUserService { UserId = Guid.NewGuid(), Role = UserRole.Owner };
        await using var db = CreateDb(nameof(GetExpiringContractsAsync_OwnerSeesAllBuildingsSortedByEndDate), clock, seedUser);
        var seed = await SeedAsync(db, clock.Today);

        var ownerUser = new FakeCurrentUserService { UserId = seed.OwnerId, Email = "owner@mbhms.vn", Role = UserRole.Owner };
        var service = CreateService(db, ownerUser, clock, new FakeEmailService());

        var items = await service.GetExpiringContractsAsync(30);

        Assert.Equal(4, items.Count);
        Assert.Equal(new[] { 0, 10, 15, 30 }, items.Select(x => x.DaysRemaining).ToArray());
    }

    [Fact]
    public async Task GetExpiringContractsAsync_ManagerSeesOnlyAssignedBuilding_BR14()
    {
        var clock = new FakeDateTimeProvider();
        var seedUser = new FakeCurrentUserService { UserId = Guid.NewGuid(), Role = UserRole.Owner };
        await using var db = CreateDb(nameof(GetExpiringContractsAsync_ManagerSeesOnlyAssignedBuilding_BR14), clock, seedUser);
        var seed = await SeedAsync(db, clock.Today);

        var managerA = new FakeCurrentUserService
        {
            UserId = seed.ManagerAId,
            Email = "managerA@mbhms.vn",
            Role = UserRole.Manager,
            AssignedBuildingIds = new[] { seed.BuildingAId }
        };
        await using var managerDb = CreateDb(nameof(GetExpiringContractsAsync_ManagerSeesOnlyAssignedBuilding_BR14), clock, managerA);
        var service = CreateService(managerDb, managerA, clock, new FakeEmailService());

        var items = await service.GetExpiringContractsAsync(30);

        Assert.Equal(3, items.Count);
        Assert.All(items, i => Assert.Equal(seed.BuildingAId, i.BuildingId));
        Assert.DoesNotContain(items, i => i.ContractId == seed.Contract30DaysB);
    }

    [Fact]
    public async Task GetExpiringContractsAsync_TenantSeesOnlyOwnContracts_FR14()
    {
        var clock = new FakeDateTimeProvider();
        var seedUser = new FakeCurrentUserService { UserId = Guid.NewGuid(), Role = UserRole.Owner };
        await using var db = CreateDb(nameof(GetExpiringContractsAsync_TenantSeesOnlyOwnContracts_FR14), clock, seedUser);
        var seed = await SeedAsync(db, clock.Today);

        var tenant2 = new FakeCurrentUserService
        {
            UserId = seed.Tenant2UserId,
            Email = "binh.tenant@mbhms.vn",
            Role = UserRole.Tenant
        };
        await using var tenantDb = CreateDb(nameof(GetExpiringContractsAsync_TenantSeesOnlyOwnContracts_FR14), clock, tenant2);
        var service = CreateService(tenantDb, tenant2, clock, new FakeEmailService());

        var items = await service.GetExpiringContractsAsync(30);

        Assert.Single(items);
        Assert.Equal(seed.Contract30DaysB, items[0].ContractId);
        Assert.Equal(30, items[0].DaysRemaining);
    }

    [Fact]
    public async Task GetExpiringContractsAsync_UnauthenticatedUser_ThrowsForbidden()
    {
        var clock = new FakeDateTimeProvider();
        var anon = new FakeCurrentUserService();
        await using var db = CreateDb(nameof(GetExpiringContractsAsync_UnauthenticatedUser_ThrowsForbidden), clock, anon);
        var service = CreateService(db, anon, clock, new FakeEmailService());

        await Assert.ThrowsAsync<ForbiddenAccessException>(() => service.GetExpiringContractsAsync(30));
    }

    [Theory]
    [InlineData(6, 30, 1.5)]   // 06:30 -> chờ 1.5 giờ tới 08:00 cùng ngày
    [InlineData(8, 0, 24.0)]   // Đúng 08:00 -> chờ 24 giờ tới 08:00 ngày mai
    [InlineData(9, 15, 22.75)] // 09:15 -> chờ 22 giờ 45 phút tới 08:00 ngày mai
    public void CalculateDelayUntilNextRun_ReturnsExactDelayTo8AMUtcPlus7(int hour, int minute, double expectedHours)
    {
        var now = new DateTimeOffset(2026, 12, 23, hour, minute, 0, TimeSpan.FromHours(7));
        var delay = ContractExpiryReminderBackgroundService.CalculateDelayUntilNextRun(now, 8);

        Assert.Equal(TimeSpan.FromHours(expectedHours), delay);
    }

    [Fact]
    public void BuildContractExpiringReminderEmail_ContainsVietnameseDetailsAndActionUrl()
    {
        var (subject, html) = EmailTemplateBuilder.BuildContractExpiringReminderEmail(
            "Nguyễn Văn An",
            "HD-A101-202601",
            "A101",
            "Dãy A - Lan Anh",
            new DateOnly(2027, 1, 22),
            30,
            isStaff: false,
            actionUrl: "https://mbhms.vercel.app/my-contracts");

        Assert.Contains("HD-A101-202601", subject);
        Assert.Contains("Nguyễn Văn An", html);
        Assert.Contains("22/01/2027", html);
        Assert.Contains("30 ngày", html);
        Assert.Contains("https://mbhms.vercel.app/my-contracts", html);
    }
}
