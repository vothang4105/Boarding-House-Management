using MBHMS.Application.Common.Interfaces;
using MBHMS.Domain.Common;
using MBHMS.Domain.Constants;
using MBHMS.Domain.Entities;
using MBHMS.Domain.Enums;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging;

namespace MBHMS.Infrastructure.Persistence.Seed;

public static class DbInitializer
{
    public static async Task SeedOwnerAsync(
        AppDbContext dbContext,
        IPasswordHasher passwordHasher,
        IDateTimeProvider dateTimeProvider,
        IConfiguration configuration,
        ILogger logger,
        CancellationToken cancellationToken = default)
    {
        try
        {
            if (!await dbContext.Database.CanConnectAsync(cancellationToken))
            {
                logger.LogWarning("Bỏ qua SeedOwnerAsync vì chưa kết nối được tới cơ sở dữ liệu PostgreSQL.");
                return;
            }

            var hasOwner = await dbContext.Users
                .IgnoreQueryFilters()
                .AnyAsync(u => !u.IsDeleted && u.Role == UserRole.Owner, cancellationToken);

            if (hasOwner)
                return;

            var ownerEmail = (configuration["Seed:OwnerEmail"] ?? "lan.owner@mbhms.vn").Trim().ToLowerInvariant();
            var ownerPassword = configuration["Seed:OwnerPassword"] ?? "Owner@2026!";
            var ownerName = configuration["Seed:OwnerFullName"] ?? "Nguyễn Thị Lan";
            var ownerPhone = configuration["Seed:OwnerPhoneNumber"] ?? "0909123456";

            var now = dateTimeProvider.NowOffset;
            var owner = new User
            {
                Id = Guid.CreateVersion7(),
                Email = ownerEmail,
                PasswordHash = passwordHasher.Hash(ownerPassword),
                FullName = ownerName,
                PhoneNumber = ownerPhone,
                Role = UserRole.Owner,
                IsActive = true,
                FailedLoginAttempts = 0,
                CreatedAt = now,
                UpdatedAt = now
            };

            await dbContext.Users.AddAsync(owner, cancellationToken);
            await dbContext.SaveChangesAsync(cancellationToken);

            logger.LogInformation("Đã khởi tạo tài khoản Chủ trọ mặc định ({Email}) thành công.", ownerEmail);
        }
        catch (Exception ex)
        {
            logger.LogWarning(ex, "Không thể chạy SeedOwnerAsync khi khởi động (có thể bảng chưa chạy migration).");
        }
    }

    /// <summary>
    /// Khởi tạo bộ dữ liệu mẫu quy mô thực tế chuẩn SRS Mục 7.2 &amp; Ngày 61 (Idempotent 100%):
    /// 1 Owner, 2 Manager (phân dãy BR-14), 10 Tenant (CCCD 12 số BR-13), 3 Dãy trọ, 64 Phòng
    /// (đủ 3 loại phòng &amp; 4 trạng thái), 10 Hợp đồng ACTIVE, 6 tháng Chỉ số điện &amp; Hóa đơn (đủ 4 trạng thái),
    /// 4 Sự cố Ticket (đủ 4 trạng thái + đánh giá 5 sao) &amp; Thông báo In-app.
    /// </summary>
    public static async Task SeedDemoDatasetAsync(
        AppDbContext dbContext,
        IPasswordHasher passwordHasher,
        IDateTimeProvider dateTimeProvider,
        IConfiguration configuration,
        ILogger logger,
        CancellationToken cancellationToken = default)
    {
        try
        {
            if (!await dbContext.Database.CanConnectAsync(cancellationToken))
            {
                logger.LogWarning("Bỏ qua SeedDemoDatasetAsync vì chưa kết nối được tới cơ sở dữ liệu.");
                return;
            }

            await SeedOwnerAsync(dbContext, passwordHasher, dateTimeProvider, configuration, logger, cancellationToken);

            var hasAnyBuilding = await dbContext.Buildings
                .IgnoreQueryFilters()
                .AnyAsync(b => !b.IsDeleted, cancellationToken);

            if (hasAnyBuilding)
            {
                logger.LogInformation("Bỏ qua SeedDemoDatasetAsync vì hệ thống đã có dữ liệu dãy trọ (Idempotent).");
                return;
            }

            var owner = await dbContext.Users
                .IgnoreQueryFilters()
                .FirstAsync(u => !u.IsDeleted && u.Role == UserRole.Owner, cancellationToken);

            var now = dateTimeProvider.NowOffset;
            var today = dateTimeProvider.Today;
            var demoPassword = configuration["Seed:DemoDefaultPassword"] ?? "Demo@2026!";

            // 1. Khởi tạo cấu hình đơn giá dịch vụ chuẩn mặc định (NOTE-07)
            var hasPriceSetting = await dbContext.UtilityPriceSettings
                .IgnoreQueryFilters()
                .AnyAsync(p => !p.IsDeleted, cancellationToken);
            if (!hasPriceSetting)
            {
                dbContext.UtilityPriceSettings.Add(new UtilityPriceSetting
                {
                    Id = Guid.CreateVersion7(),
                    ElectricityUnitPrice = BusinessRulesConstants.ElectricityUnitPrice,
                    WaterUnitPricePerPerson = BusinessRulesConstants.WaterUnitPricePerPerson,
                    InternetUnitPricePerPerson = BusinessRulesConstants.InternetUnitPricePerPerson,
                    WasteUnitPricePerRoom = BusinessRulesConstants.WasteUnitPricePerRoom,
                    ParkingUnitPricePerVehicle = BusinessRulesConstants.ParkingUnitPricePerVehicle,
                    CreatedAt = now,
                    UpdatedAt = now
                });
            }

            // 2. Tạo 2 Quản lý dãy (BR-14): Bảo quản lý Dãy A (22 phòng); Nam quản lý Dãy B (22) & Dãy C (20)
            var managerA = new User
            {
                Id = Guid.CreateVersion7(),
                Email = "bao.manager@mbhms.vn",
                PasswordHash = passwordHasher.Hash(demoPassword),
                FullName = "Trần Quốc Bảo",
                PhoneNumber = "0912345601",
                Role = UserRole.Manager,
                IsActive = true,
                CreatedAt = now,
                UpdatedAt = now
            };
            var managerBC = new User
            {
                Id = Guid.CreateVersion7(),
                Email = "nam.manager@mbhms.vn",
                PasswordHash = passwordHasher.Hash(demoPassword),
                FullName = "Lê Hoàng Nam",
                PhoneNumber = "0912345602",
                Role = UserRole.Manager,
                IsActive = true,
                CreatedAt = now,
                UpdatedAt = now
            };
            dbContext.Users.AddRange(managerA, managerBC);

            // 3. Tạo 3 Dãy trọ quy mô Làng Đại học Thủ Đức (22 + 22 + 20 = 64 phòng)
            var buildingA = new Building
            {
                Id = Guid.CreateVersion7(),
                Name = "Dãy A - Khu Nhà Trọ Lan Anh",
                Address = "12 Đường 6, Khu phố 6, Linh Trung, TP. Thủ Đức, TP.HCM",
                TotalRooms = 22,
                ManagerId = managerA.Id,
                CreatedAt = now,
                UpdatedAt = now
            };
            var buildingB = new Building
            {
                Id = Guid.CreateVersion7(),
                Name = "Dãy B - Khu Nhà Trọ Lan Anh",
                Address = "14 Đường 6, Khu phố 6, Linh Trung, TP. Thủ Đức, TP.HCM",
                TotalRooms = 22,
                ManagerId = managerBC.Id,
                CreatedAt = now,
                UpdatedAt = now
            };
            var buildingC = new Building
            {
                Id = Guid.CreateVersion7(),
                Name = "Dãy C - Khu Nhà Trọ Lan Anh",
                Address = "16 Đường 6, Khu phố 6, Linh Trung, TP. Thủ Đức, TP.HCM",
                TotalRooms = 20,
                ManagerId = managerBC.Id,
                CreatedAt = now,
                UpdatedAt = now
            };
            dbContext.Buildings.AddRange(buildingA, buildingB, buildingC);

            // 4. Sinh chính xác 64 phòng (10 OCCUPIED, 5 DEPOSITED, 3 MAINTENANCE, 46 EMPTY; đủ 3 loại SINGLE/DOUBLE/FAMILY)
            var buildingSpecs = new[]
            {
                (Building: buildingA, Prefix: "A", Count: 22, Occupied: 4, Deposited: 2, Maintenance: 1, ManagerId: managerA.Id),
                (Building: buildingB, Prefix: "B", Count: 22, Occupied: 3, Deposited: 2, Maintenance: 1, ManagerId: managerBC.Id),
                (Building: buildingC, Prefix: "C", Count: 20, Occupied: 3, Deposited: 1, Maintenance: 1, ManagerId: managerBC.Id)
            };

            var allRooms = new List<Room>(64);
            var occupiedEntries = new List<(Room Room, Guid ManagerId)>(10);

            foreach (var spec in buildingSpecs)
            {
                for (var i = 1; i <= spec.Count; i++)
                {
                    var floor = ((i - 1) / 8) + 1;
                    var slot = ((i - 1) % 8) + 1;
                    var roomNumber = $"{spec.Prefix}{floor}{slot:D2}";

                    var (roomType, maxOcc, area, basePrice) = (i % 6) switch
                    {
                        0 => (RoomType.Family, 4, 32m, 3800000m),
                        2 or 4 => (RoomType.Double, 2, 24m, 2600000m),
                        _ => (RoomType.Single, 1, 18m, 1900000m)
                    };

                    RoomStatus status;
                    if (i <= spec.Occupied)
                    {
                        status = RoomStatus.Occupied;
                    }
                    else if (i <= spec.Occupied + spec.Deposited)
                    {
                        status = RoomStatus.Deposited;
                    }
                    else if (i <= spec.Occupied + spec.Deposited + spec.Maintenance)
                    {
                        status = RoomStatus.Maintenance;
                    }
                    else
                    {
                        status = RoomStatus.Empty;
                    }

                    var room = new Room
                    {
                        Id = Guid.CreateVersion7(),
                        BuildingId = spec.Building.Id,
                        RoomNumber = roomNumber,
                        RoomType = roomType,
                        AreaSquareMeters = area,
                        BasePrice = basePrice,
                        MaxOccupants = maxOcc,
                        Status = status,
                        CreatedAt = now,
                        UpdatedAt = now
                    };
                    allRooms.Add(room);

                    if (status == RoomStatus.Occupied)
                    {
                        occupiedEntries.Add((room, spec.ManagerId));
                    }
                }
            }
            dbContext.Rooms.AddRange(allRooms);

            // 5. Tạo 10 Khách thuê (User + Tenant CCCD 12 số duy nhất) & 10 Hợp đồng ACTIVE khớp 1-1 với 10 phòng OCCUPIED
            var tenantProfiles = new[]
            {
                (Name: "Nguyễn Văn Minh", Email: "minh.a101@sv.vn", Phone: "0987650101", Cccd: "079204001001", Vehicles: 1, ExpiringSoonDays: 18, Companion: (string?)null),
                (Name: "Trần Thị Ngọc Anh", Email: "anh.a102@sv.vn", Phone: "0987650102", Cccd: "079204001002", Vehicles: 2, ExpiringSoonDays: 0, Companion: "Lê Thị Kim Ngân"),
                (Name: "Phạm Quốc Huy", Email: "huy.a103@sv.vn", Phone: "0987650103", Cccd: "079204001003", Vehicles: 1, ExpiringSoonDays: 0, Companion: (string?)null),
                (Name: "Võ Thị Thanh Thảo", Email: "thao.a104@sv.vn", Phone: "0987650104", Cccd: "079204001004", Vehicles: 1, ExpiringSoonDays: 0, Companion: "Nguyễn Ngọc Diệp"),
                (Name: "Lê Đức Thắng", Email: "thang.b101@sv.vn", Phone: "0987650201", Cccd: "079204002001", Vehicles: 1, ExpiringSoonDays: 24, Companion: (string?)null),
                (Name: "Hoàng Mỹ Linh", Email: "linh.b102@sv.vn", Phone: "0987650202", Cccd: "079204002002", Vehicles: 2, ExpiringSoonDays: 0, Companion: "Đặng Minh Thư"),
                (Name: "Đỗ Gia Bảo", Email: "bao.b103@sv.vn", Phone: "0987650203", Cccd: "079204002003", Vehicles: 1, ExpiringSoonDays: 0, Companion: (string?)null),
                (Name: "Bùi Quang Khải", Email: "khai.c101@sv.vn", Phone: "0987650301", Cccd: "079204003001", Vehicles: 1, ExpiringSoonDays: 0, Companion: (string?)null),
                (Name: "Ngô Thùy Trang", Email: "trang.c102@sv.vn", Phone: "0987650302", Cccd: "079204003002", Vehicles: 2, ExpiringSoonDays: 0, Companion: "Phan Bảo Trâm"),
                (Name: "Đinh Tuấn Kiệt", Email: "kiet.c103@sv.vn", Phone: "0987650303", Cccd: "079204003003", Vehicles: 1, ExpiringSoonDays: 0, Companion: (string?)null)
            };

            var tenantUsers = new List<User>(10);
            var tenants = new List<Tenant>(10);
            var contracts = new List<Contract>(10);
            var members = new List<ContractMember>();
            var electricityReadings = new List<ElectricityReading>(60);
            var invoices = new List<Invoice>(60);
            var transactions = new List<PaymentTransaction>();

            var currentMonthStart = new DateOnly(today.Year, today.Month, 1);

            for (var idx = 0; idx < occupiedEntries.Count; idx++)
            {
                var (room, managerId) = occupiedEntries[idx];
                var profile = tenantProfiles[idx];

                var tenantUser = new User
                {
                    Id = Guid.CreateVersion7(),
                    Email = profile.Email,
                    PasswordHash = passwordHasher.Hash(demoPassword),
                    FullName = profile.Name,
                    PhoneNumber = profile.Phone,
                    Role = UserRole.Tenant,
                    IsActive = true,
                    CreatedAt = now,
                    UpdatedAt = now
                };
                tenantUsers.Add(tenantUser);

                var tenant = new Tenant
                {
                    Id = Guid.CreateVersion7(),
                    UserId = tenantUser.Id,
                    FullName = profile.Name,
                    IdentityNumber = profile.Cccd,
                    PhoneNumber = profile.Phone,
                    Email = profile.Email,
                    DateOfBirth = new DateOnly(2003, (idx % 12) + 1, 10 + idx),
                    PermanentAddress = "TP. Hồ Chí Minh",
                    CreatedAt = now,
                    UpdatedAt = now
                };
                tenants.Add(tenant);

                var startDate = currentMonthStart.AddMonths(-8);
                var endDate = profile.ExpiringSoonDays > 0
                    ? today.AddDays(profile.ExpiringSoonDays)
                    : startDate.AddYears(1).AddDays(-1);

                var contract = new Contract
                {
                    Id = Guid.CreateVersion7(),
                    ContractCode = $"HD-{room.RoomNumber}-{startDate:yyyyMM}",
                    RoomId = room.Id,
                    RepresentativeTenantId = tenant.Id,
                    StartDate = startDate,
                    EndDate = endDate,
                    MonthlyRent = room.BasePrice,
                    DepositAmount = room.BasePrice,
                    VehicleCount = profile.Vehicles,
                    Status = ContractStatus.Active,
                    CreatedAt = now,
                    UpdatedAt = now
                };
                contracts.Add(contract);

                var occupantsCount = 1;
                if (profile.Companion is not null && room.MaxOccupants >= 2)
                {
                    occupantsCount = 2;
                    members.Add(new ContractMember
                    {
                        Id = Guid.CreateVersion7(),
                        ContractId = contract.Id,
                        FullName = profile.Companion,
                        IdentityNumber = $"079204009{idx + 1:D3}",
                        PhoneNumber = $"0987659{idx + 1:D3}",
                        Relationship = "Bạn cùng phòng",
                        JoinedAt = startDate
                    });
                }

                // 6. Sinh 6 tháng Chỉ số điện & 6 tháng Hóa đơn (5 tháng lịch sử PAID + kỳ gần nhất đủ 4 trạng thái)
                var runningIndex = 1000 + (idx * 120);
                for (var back = 5; back >= 0; back--)
                {
                    var periodStart = currentMonthStart.AddMonths(-back);
                    var billingMonth = periodStart.ToString("yyyy-MM");

                    // Phòng A102 (idx == 1) kỳ gần nhất (back == 0) tăng đột biến 195 kWh (> 200% TB 60 kWh) -> FR-17
                    var isAbnormalSpike = idx == 1 && back == 0;
                    var usageKwh = isAbnormalSpike ? 195 : 55 + ((idx * 7 + back * 3) % 25);
                    var oldIndex = runningIndex;
                    var newIndex = oldIndex + usageKwh;
                    runningIndex = newIndex;

                    var recordedAt = new DateTimeOffset(
                        periodStart.Year,
                        periodStart.Month,
                        Math.Min(27, DateTime.DaysInMonth(periodStart.Year, periodStart.Month)),
                        16, 0, 0, TimeSpan.FromHours(7));
                    if (recordedAt > now)
                    {
                        recordedAt = now.AddHours(-2);
                    }

                    electricityReadings.Add(new ElectricityReading
                    {
                        Id = Guid.CreateVersion7(),
                        RoomId = room.Id,
                        BillingMonth = billingMonth,
                        OldIndex = oldIndex,
                        NewIndex = newIndex,
                        UsageKwh = usageKwh,
                        IsAbnormal = isAbnormalSpike,
                        ClientSyncId = Guid.CreateVersion7(),
                        RecordedByUserId = managerId,
                        RecordedAt = recordedAt,
                        CreatedAt = recordedAt
                    });

                    var elecAmount = usageKwh * BusinessRulesConstants.ElectricityUnitPrice;
                    var waterAmount = occupantsCount * BusinessRulesConstants.WaterUnitPricePerPerson;
                    var netAmount = occupantsCount * BusinessRulesConstants.InternetUnitPricePerPerson;
                    var wasteAmount = BusinessRulesConstants.WasteUnitPricePerRoom;
                    var parkingAmount = profile.Vehicles * BusinessRulesConstants.ParkingUnitPricePerVehicle;
                    var totalAmount = room.BasePrice + elecAmount + waterAmount + netAmount + wasteAmount + parkingAmount;

                    InvoiceStatus invStatus;
                    DateOnly dueDate;
                    PaymentMethod? paymentMethod = null;
                    DateTimeOffset? paidAt = null;

                    if (back > 0)
                    {
                        invStatus = InvoiceStatus.Paid;
                        dueDate = periodStart.AddMonths(1).AddDays(4);
                        paymentMethod = (idx + back) % 2 == 0 ? PaymentMethod.SePayVietQR : PaymentMethod.Cash;
                        paidAt = new DateTimeOffset(periodStart.Year, periodStart.Month, Math.Min(28, DateTime.DaysInMonth(periodStart.Year, periodStart.Month)), 19, 30, 0, TimeSpan.FromHours(7));
                    }
                    else
                    {
                        // Kỳ gần nhất trải đủ 4 trạng thái: PAID (4), SENT (2), OVERDUE (2), DRAFT (2)
                        switch (idx)
                        {
                            case 0 or 3 or 4 or 7:
                                invStatus = InvoiceStatus.Paid;
                                dueDate = periodStart.AddMonths(1).AddDays(4);
                                paymentMethod = idx % 2 == 0 ? PaymentMethod.SePayVietQR : PaymentMethod.Cash;
                                paidAt = now.AddDays(-1);
                                break;
                            case 1 or 5:
                                invStatus = InvoiceStatus.Sent;
                                dueDate = today.AddDays(5);
                                break;
                            case 2 or 6:
                                invStatus = InvoiceStatus.Overdue;
                                dueDate = today.AddDays(-4); // Quá hạn 4 ngày kích hoạt nhắc nợ & báo cáo công nợ
                                break;
                            default:
                                invStatus = InvoiceStatus.Draft;
                                dueDate = today.AddDays(7);
                                break;
                        }
                    }

                    var invoiceId = Guid.CreateVersion7();
                    var invoiceCode = $"HD{periodStart:yyyyMM}{room.RoomNumber}";
                    invoices.Add(new Invoice
                    {
                        Id = invoiceId,
                        InvoiceCode = invoiceCode,
                        ContractId = contract.Id,
                        RoomId = room.Id,
                        BillingMonth = billingMonth,
                        RoomPriceSnapshot = room.BasePrice,
                        ElectricityUsageKwh = usageKwh,
                        ElectricityPriceSnapshot = BusinessRulesConstants.ElectricityUnitPrice,
                        ElectricityAmount = elecAmount,
                        WaterOccupantsCount = occupantsCount,
                        WaterPriceSnapshot = BusinessRulesConstants.WaterUnitPricePerPerson,
                        WaterAmount = waterAmount,
                        InternetOccupantsCount = occupantsCount,
                        InternetPriceSnapshot = BusinessRulesConstants.InternetUnitPricePerPerson,
                        InternetAmount = netAmount,
                        WastePriceSnapshot = BusinessRulesConstants.WasteUnitPricePerRoom,
                        WasteAmount = wasteAmount,
                        VehicleCountSnapshot = profile.Vehicles,
                        ParkingPriceSnapshot = BusinessRulesConstants.ParkingUnitPricePerVehicle,
                        ParkingAmount = parkingAmount,
                        ExtraFeesAmount = 0m,
                        TotalAmount = totalAmount,
                        Status = invStatus,
                        DueDate = dueDate,
                        PaymentMethod = paymentMethod,
                        PaidAt = paidAt,
                        CreatedAt = recordedAt,
                        UpdatedAt = paidAt ?? recordedAt
                    });

                    if (invStatus == InvoiceStatus.Paid && paymentMethod.HasValue && paidAt.HasValue)
                    {
                        transactions.Add(new PaymentTransaction
                        {
                            Id = Guid.CreateVersion7(),
                            InvoiceId = invoiceId,
                            ExternalTransactionId = $"SEED-{invoiceCode}-{idx:D2}",
                            Amount = totalAmount,
                            PaymentMethod = paymentMethod.Value,
                            TransactionDate = paidAt.Value,
                            GatewayResponsePayload = paymentMethod == PaymentMethod.SePayVietQR
                                ? $"{{\"source\":\"seed\",\"invoiceCode\":\"{invoiceCode}\",\"transferAmount\":{totalAmount:0}}}"
                                : $"{{\"source\":\"seed\",\"method\":\"CASH\",\"note\":\"Thu tiền mặt tại văn phòng\"}}",
                            CreatedAt = paidAt.Value
                        });
                    }
                }
            }

            dbContext.Users.AddRange(tenantUsers);
            dbContext.Tenants.AddRange(tenants);
            dbContext.Contracts.AddRange(contracts);
            dbContext.ContractMembers.AddRange(members);
            dbContext.ElectricityReadings.AddRange(electricityReadings);
            dbContext.Invoices.AddRange(invoices);
            dbContext.PaymentTransactions.AddRange(transactions);

            // 7. Tạo 4 Sự cố Ticket trải đủ 4 trạng thái (NEW, IN_PROGRESS, RESOLVED, CLOSED + 5 sao) & bình luận
            var ticketNew = new Ticket
            {
                Id = Guid.CreateVersion7(),
                TicketCode = $"TK-{today:yyyyMM}-001",
                RoomId = occupiedEntries[0].Room.Id,
                TenantId = tenants[0].Id,
                Title = "Vòi nước bồn rửa phòng A101 bị rỉ mạnh",
                Description = "Nước nhỏ giọt liên tục từ tối qua, nhờ quản lý kiểm tra sớm giúp em.",
                Severity = TicketSeverity.Urgent,
                Status = TicketStatus.New,
                CreatedAt = now.AddHours(-3),
                UpdatedAt = now.AddHours(-3)
            };
            var ticketInProgress = new Ticket
            {
                Id = Guid.CreateVersion7(),
                TicketCode = $"TK-{today:yyyyMM}-002",
                RoomId = occupiedEntries[1].Room.Id,
                TenantId = tenants[1].Id,
                Title = "Bóng đèn hành lang tầng 1 chập chờn",
                Description = "Đèn hành lang trước phòng A102 hay nhấp nháy vào buổi tối.",
                Severity = TicketSeverity.High,
                Status = TicketStatus.InProgress,
                CreatedAt = now.AddDays(-1),
                UpdatedAt = now.AddHours(-5)
            };
            var ticketResolved = new Ticket
            {
                Id = Guid.CreateVersion7(),
                TicketCode = $"TK-{today:yyyyMM}-003",
                RoomId = occupiedEntries[4].Room.Id,
                TenantId = tenants[4].Id,
                Title = "Khóa cửa ban công phòng B101 bị kẹt",
                Description = "Khóa hơi cứng khó đóng mở.",
                Severity = TicketSeverity.Medium,
                Status = TicketStatus.Resolved,
                ResolvedAt = now.AddHours(-6),
                CreatedAt = now.AddDays(-2),
                UpdatedAt = now.AddHours(-6)
            };
            var ticketClosed = new Ticket
            {
                Id = Guid.CreateVersion7(),
                TicketCode = $"TK-{today:yyyyMM}-004",
                RoomId = occupiedEntries[7].Room.Id,
                TenantId = tenants[7].Id,
                Title = "Vệ sinh lưới lọc máy lạnh phòng C101",
                Description = "Máy lạnh chạy hơi yếu, nhờ bảo trì vệ sinh định kỳ.",
                Severity = TicketSeverity.Low,
                Status = TicketStatus.Closed,
                ResolvedAt = now.AddDays(-4),
                Rating = 5,
                RatingComment = "Anh quản lý hỗ trợ vệ sinh rất nhanh và sạch sẽ!",
                CreatedAt = now.AddDays(-5),
                UpdatedAt = now.AddDays(-3)
            };
            dbContext.Tickets.AddRange(ticketNew, ticketInProgress, ticketResolved, ticketClosed);

            dbContext.TicketComments.AddRange(
                new TicketComment
                {
                    Id = Guid.CreateVersion7(),
                    TicketId = ticketInProgress.Id,
                    UserId = managerA.Id,
                    Content = "Anh đã mua bóng LED mới, chiều nay 17:00 thợ điện sẽ thay ngay nhé.",
                    CreatedAt = now.AddHours(-5)
                },
                new TicketComment
                {
                    Id = Guid.CreateVersion7(),
                    TicketId = ticketResolved.Id,
                    UserId = managerBC.Id,
                    Content = "Đã tra dầu và thay chốt khóa mới, em kiểm tra lại và xác nhận đóng phiếu giúp anh.",
                    CreatedAt = now.AddHours(-6)
                },
                new TicketComment
                {
                    Id = Guid.CreateVersion7(),
                    TicketId = ticketClosed.Id,
                    UserId = managerBC.Id,
                    Content = "Đã hoàn tất vệ sinh dàn lạnh và bơm ga kiểm tra.",
                    CreatedAt = now.AddDays(-4)
                },
                new TicketComment
                {
                    Id = Guid.CreateVersion7(),
                    TicketId = ticketClosed.Id,
                    UserId = tenantUsers[7].Id,
                    Content = "Máy chạy mát lạnh trở lại rồi, cảm ơn anh nhiều!",
                    CreatedAt = now.AddDays(-3)
                });

            // 8. Thông báo In-app chưa đọc kích hoạt chuông Header & OnScreenRemindersBanner (NOTE-05)
            dbContext.Notifications.AddRange(
                new Notification
                {
                    Id = Guid.CreateVersion7(),
                    UserId = owner.Id,
                    Title = "Sự cố khẩn cấp mới tại phòng A101",
                    Content = "Khách thuê Nguyễn Văn Minh vừa báo vòi nước bồn rửa phòng A101 bị rỉ mạnh.",
                    Type = NotificationType.Ticket,
                    IsRead = false,
                    CreatedAt = now.AddHours(-3)
                },
                new Notification
                {
                    Id = Guid.CreateVersion7(),
                    UserId = managerA.Id,
                    Title = "Sự cố khẩn cấp mới tại phòng A101",
                    Content = "Vui lòng kiểm tra phiếu TK phòng A101 thuộc Dãy A.",
                    Type = NotificationType.Ticket,
                    IsRead = false,
                    CreatedAt = now.AddHours(-3)
                },
                new Notification
                {
                    Id = Guid.CreateVersion7(),
                    UserId = owner.Id,
                    Title = "Có 2 hóa đơn quá hạn cần theo dõi",
                    Content = "Phòng A103 và phòng B103 đã quá hạn thanh toán 4 ngày.",
                    Type = NotificationType.Invoice,
                    IsRead = false,
                    CreatedAt = now.AddHours(-2)
                },
                new Notification
                {
                    Id = Guid.CreateVersion7(),
                    UserId = tenantUsers[1].Id,
                    Title = $"Hóa đơn kỳ {currentMonthStart:yyyy-MM} đã phát hành",
                    Content = "Hóa đơn phòng A102 đã sẵn sàng, vui lòng thanh toán qua SePay VietQR trước hạn.",
                    Type = NotificationType.Invoice,
                    IsRead = false,
                    CreatedAt = now.AddHours(-4)
                },
                new Notification
                {
                    Id = Guid.CreateVersion7(),
                    UserId = tenantUsers[2].Id,
                    Title = "Nhắc nhở hóa đơn phòng A103 quá hạn",
                    Content = "Hóa đơn phòng A103 đã quá hạn 4 ngày. Vui lòng thanh toán sớm để tránh gián đoạn.",
                    Type = NotificationType.Invoice,
                    IsRead = false,
                    CreatedAt = now.AddHours(-2)
                },
                new Notification
                {
                    Id = Guid.CreateVersion7(),
                    UserId = tenantUsers[0].Id,
                    Title = "Hợp đồng phòng A101 sắp hết hạn",
                    Content = "Hợp đồng phòng A101 còn 18 ngày nữa sẽ hết hạn. Vui lòng liên hệ quản lý nếu muốn gia hạn.",
                    Type = NotificationType.Contract,
                    IsRead = false,
                    CreatedAt = now.AddHours(-1)
                });

            await dbContext.SaveChangesAsync(cancellationToken);

            logger.LogInformation(
                "Đã khởi tạo bộ dữ liệu mẫu MBHMS thành công: 1 Owner, 2 Manager, 10 Tenant, 3 Dãy, 64 Phòng, 10 Hợp đồng, {InvoicesCount} Hóa đơn, 4 Tickets.",
                invoices.Count);
        }
        catch (Exception ex)
        {
            logger.LogWarning(ex, "Không thể chạy SeedDemoDatasetAsync (có thể DB chưa sẵn sàng hoặc chưa áp migration).");
        }
    }
}
