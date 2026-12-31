using System.Diagnostics;
using System.IO.Compression;
using MBHMS.Application.Common.Interfaces;
using MBHMS.Application.Features.Dashboard.DTOs;
using MBHMS.Application.Features.ElectricityReadings.Validators;
using MBHMS.Application.Features.Invoices.DTOs;
using MBHMS.Application.Features.Invoices.Validators;
using MBHMS.Application.Features.Reports.DTOs;
using MBHMS.Application.Features.Rooms.DTOs;
using MBHMS.Application.Features.Rooms.Validators;
using MBHMS.Domain.Common;
using MBHMS.Domain.Entities;
using MBHMS.Domain.Enums;
using MBHMS.Infrastructure.Persistence;
using MBHMS.Infrastructure.Persistence.Interceptors;
using MBHMS.Infrastructure.Services;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging.Abstractions;
using Xunit;

namespace MBHMS.UnitTests.Performance;

/// <summary>
/// Bộ Kiểm thử Hiệu năng Quy mô Thực tế 64 Phòng / 3 Dãy / 768 Hóa đơn (12 Tháng) — Giai đoạn 6 / Ngày 59.
/// Kiểm chứng định lượng NFR-01 (Dashboard &amp; Room Grid &lt; 3s), NFR-02 (Sinh 64 hóa đơn &lt; 30s),
/// Báo cáo &amp; Xuất Excel .xlsx &lt; 3s, nén phản hồi HTTP Brotli/Gzip và hợp đồng VNĐ/UTC+7 (NFR-12, NFR-13).
/// </summary>
public class ScalePerformanceBenchmarkTests
{
    private sealed class FakeClock : IDateTimeProvider
    {
        public DateTimeOffset Current { get; set; } = new(2027, 1, 28, 0, 5, 0, TimeSpan.FromHours(7));
        public DateTime Now => Current.DateTime;
        public DateTimeOffset NowOffset => Current;
        public DateTime UtcNow => Current.UtcDateTime;
        public DateOnly Today => DateOnly.FromDateTime(Current.DateTime);
    }

    private sealed class OwnerContext : ICurrentUserService
    {
        public Guid? UserId { get; init; }
        public string? Email => "owner@mbhms.vn";
        public UserRole? Role => UserRole.Owner;
        public IReadOnlyList<Guid> AssignedBuildingIds => Array.Empty<Guid>();
        public bool IsAuthenticated => true;
        public bool IsOwner => true;
        public bool IsManager => false;
        public bool IsTenant => false;
    }

    private sealed class NoOpEmailService : IEmailService
    {
        public Task SendEmailAsync(string to, string subject, string body, bool isHtml = true, CancellationToken cancellationToken = default)
            => Task.CompletedTask;

        public Task SendEmailWithAttachmentAsync(string to, string subject, string body, byte[] attachmentBytes, string attachmentFileName, CancellationToken cancellationToken = default)
            => Task.CompletedTask;
    }

    private sealed class NoOpStorageService : IStorageService
    {
        public Task<string> UploadPublicFileAsync(string bucketName, string fileName, Stream content, string contentType, CancellationToken cancellationToken = default)
            => Task.FromResult($"https://demo.supabase.co/storage/v1/object/public/{bucketName}/{fileName}");

        public Task<string> UploadPrivateFileAsync(string bucketName, string fileName, Stream content, string contentType, CancellationToken cancellationToken = default)
            => Task.FromResult(fileName);

        public Task<string> GetSignedUrlAsync(string bucketName, string fileName, int expirySeconds = 900, CancellationToken cancellationToken = default)
            => Task.FromResult($"https://demo.supabase.co/storage/v1/object/sign/{bucketName}/{fileName}?ttl={expirySeconds}");

        public Task DeleteFileAsync(string bucketName, string fileName, CancellationToken cancellationToken = default)
            => Task.CompletedTask;
    }

    private static IConfiguration CreateConfig() => new ConfigurationBuilder()
        .AddInMemoryCollection(new Dictionary<string, string?>
        {
            ["Supabase:Storage:PublicRoomsBucket"] = "public-rooms",
            ["Supabase:Storage:PrivateDocumentsBucket"] = "private-documents",
            ["App:FrontendUrl"] = "https://mbhms.vercel.app"
        })
        .Build();

    private static AppDbContext CreateDb(string dbName, IDateTimeProvider clock, ICurrentUserService user)
    {
        var options = new DbContextOptionsBuilder<AppDbContext>()
            .UseInMemoryDatabase(dbName)
            .Options;
        return new AppDbContext(
            options,
            new AuditableEntitySaveChangesInterceptor(clock, user),
            user,
            new AuditLogSaveChangesInterceptor(clock, user));
    }

    /// <summary>
    /// Tạo thế giới dữ liệu quy mô thật 3 Dãy (22 + 22 + 20 = 64 phòng), 64 hợp đồng ACTIVE,
    /// 64 chỉ số điện kỳ 2027-01, 12 tháng lịch sử hóa đơn (768 hóa đơn) và 18 ticket sự cố.
    /// </summary>
    private static async Task<Guid> SeedFull64RoomScaleAsync(
        string dbName,
        FakeClock clock,
        bool include12MonthHistory,
        bool includeCurrentMonthReadings)
    {
        var ownerId = Guid.CreateVersion7();
        var user = new OwnerContext { UserId = ownerId };
        await using var db = CreateDb(dbName, clock, user);

        db.Users.Add(new User
        {
            Id = ownerId,
            Email = "owner@mbhms.vn",
            PasswordHash = "$2a$11$h",
            FullName = "Nguyễn Thị Lan",
            PhoneNumber = "0909000001",
            Role = UserRole.Owner,
            IsActive = true
        });

        var buildingSpecs = new[]
        {
            (Prefix: "A", Name: "Dãy A - Lan Anh", Count: 22),
            (Prefix: "B", Name: "Dãy B - Lan Anh", Count: 22),
            (Prefix: "C", Name: "Dãy C - Lan Anh", Count: 20)
        };

        var buildings = new List<Building>();
        var rooms = new List<Room>();
        var roomImages = new List<RoomImage>();
        var tenants = new List<Tenant>();
        var contracts = new List<Contract>();
        var readings = new List<ElectricityReading>();
        var invoices = new List<Invoice>();
        var tickets = new List<Ticket>();

        var globalIndex = 0;
        foreach (var spec in buildingSpecs)
        {
            var building = new Building
            {
                Id = Guid.CreateVersion7(),
                Name = spec.Name,
                Address = "Làng Đại học Thủ Đức, TP.HCM",
                TotalRooms = spec.Count,
                ManagerId = ownerId
            };
            buildings.Add(building);

            for (var i = 1; i <= spec.Count; i++)
            {
                globalIndex++;
                var floor = ((i - 1) / 8) + 1;
                var slot = ((i - 1) % 8) + 1;
                var roomNumber = $"{spec.Prefix}{floor}{slot:D2}";
                var room = new Room
                {
                    Id = Guid.CreateVersion7(),
                    BuildingId = building.Id,
                    RoomNumber = roomNumber,
                    RoomType = i % 3 == 0 ? RoomType.Family : (i % 2 == 0 ? RoomType.Double : RoomType.Single),
                    AreaSquareMeters = 20 + (i % 6),
                    BasePrice = 2200000m + ((i % 4) * 300000m),
                    MaxOccupants = i % 3 == 0 ? 4 : (i % 2 == 0 ? 2 : 1),
                    Status = RoomStatus.Occupied
                };
                rooms.Add(room);

                roomImages.Add(new RoomImage
                {
                    Id = Guid.CreateVersion7(),
                    RoomId = room.Id,
                    ImageKey = $"rooms/{roomNumber}.jpg",
                    IsPrimary = true,
                    DisplayOrder = 1
                });

                var tenant = new Tenant
                {
                    Id = Guid.CreateVersion7(),
                    FullName = $"Sinh viên {globalIndex:D2}",
                    IdentityNumber = $"07920400{globalIndex:D4}",
                    PhoneNumber = $"098800{globalIndex:D4}",
                    Email = $"sv{globalIndex:D2}@sv.vn"
                };
                tenants.Add(tenant);

                var contract = new Contract
                {
                    Id = Guid.CreateVersion7(),
                    ContractCode = $"HD-{roomNumber}-202601",
                    RoomId = room.Id,
                    RepresentativeTenantId = tenant.Id,
                    StartDate = new DateOnly(2026, 1, 1),
                    EndDate = new DateOnly(2027, 12, 31),
                    MonthlyRent = room.BasePrice,
                    DepositAmount = room.BasePrice,
                    VehicleCount = 1,
                    Status = ContractStatus.Active
                };
                contracts.Add(contract);

                if (includeCurrentMonthReadings)
                {
                    readings.Add(new ElectricityReading
                    {
                        Id = Guid.CreateVersion7(),
                        RoomId = room.Id,
                        BillingMonth = "2027-01",
                        OldIndex = 1000,
                        NewIndex = 1080 + (i % 40),
                        UsageKwh = 80 + (i % 40),
                        RecordedByUserId = ownerId,
                        ClientSyncId = Guid.CreateVersion7()
                    });
                }

                if (include12MonthHistory)
                {
                    // 12 tháng hóa đơn (2026-02 .. 2027-01) -> 64 * 12 = 768 hóa đơn
                    for (var m = 0; m < 12; m++)
                    {
                        var monthDate = new DateOnly(2026, 2, 1).AddMonths(m);
                        var billingMonth = monthDate.ToString("yyyy-MM");
                        var isOverdue = m == 11 && (globalIndex % 8 == 0); // 8 hóa đơn quá hạn tháng gần nhất
                        invoices.Add(new Invoice
                        {
                            Id = Guid.CreateVersion7(),
                            InvoiceCode = $"HD{monthDate:yyyyMM}{roomNumber}",
                            ContractId = contract.Id,
                            RoomId = room.Id,
                            BillingMonth = billingMonth,
                            DueDate = monthDate.AddMonths(1).AddDays(4),
                            RoomPriceSnapshot = room.BasePrice,
                            TotalAmount = room.BasePrice + 650000m,
                            Status = isOverdue ? InvoiceStatus.Overdue : InvoiceStatus.Paid,
                            PaymentMethod = isOverdue ? null : PaymentMethod.SePayVietQR,
                            PaidAt = isOverdue ? null : new DateTimeOffset(monthDate.Year, monthDate.Month, 28, 18, 0, 0, TimeSpan.FromHours(7))
                        });
                    }
                }

                if (globalIndex <= 18)
                {
                    tickets.Add(new Ticket
                    {
                        Id = Guid.CreateVersion7(),
                        TicketCode = $"TK-202701-{globalIndex:D3}",
                        RoomId = room.Id,
                        TenantId = tenant.Id,
                        Title = $"Sự cố phòng {roomNumber}",
                        Description = "Kiểm tra thiết bị định kỳ.",
                        Severity = globalIndex % 3 == 0 ? TicketSeverity.Urgent : TicketSeverity.Medium,
                        Status = globalIndex % 2 == 0 ? TicketStatus.New : TicketStatus.InProgress
                    });
                }
            }
        }

        db.Buildings.AddRange(buildings);
        db.Rooms.AddRange(rooms);
        db.RoomImages.AddRange(roomImages);
        db.Tenants.AddRange(tenants);
        db.Contracts.AddRange(contracts);
        db.ElectricityReadings.AddRange(readings);
        db.Invoices.AddRange(invoices);
        db.Tickets.AddRange(tickets);
        await db.SaveChangesAsync();

        return ownerId;
    }

    private static string ResolveRepoRoot()
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir is not null)
        {
            if (File.Exists(Path.Combine(dir.FullName, "backend", "MBHMS.sln")))
            {
                return dir.FullName;
            }
            dir = dir.Parent;
        }
        throw new DirectoryNotFoundException("Không tìm thấy thư mục gốc MBHMS.");
    }

    // 1. NFR-01: Dashboard 4 KPI trên quy mô 64 phòng / 3 dãy / 768 hóa đơn hoàn tất < 3 giây
    [Fact]
    public async Task TC_NFR_01_DashboardSummary_64Rooms3Buildings768Invoices_CompletesUnder3Seconds()
    {
        var dbName = nameof(TC_NFR_01_DashboardSummary_64Rooms3Buildings768Invoices_CompletesUnder3Seconds);
        var clock = new FakeClock();
        var ownerId = await SeedFull64RoomScaleAsync(dbName, clock, include12MonthHistory: true, includeCurrentMonthReadings: false);

        var user = new OwnerContext { UserId = ownerId };
        await using var db = CreateDb(dbName, clock, user);
        var dashboard = new DashboardService(db, user, clock);

        var sw = Stopwatch.StartNew();
        var summary = await dashboard.GetSummaryAsync(new DashboardSummaryQueryDto { BillingMonth = "2027-01" });
        sw.Stop();

        Assert.True(sw.ElapsedMilliseconds < 3000, $"Dashboard 64 phòng mất {sw.ElapsedMilliseconds}ms (vượt ngưỡng 3000ms NFR-01).");
        Assert.Equal(64, summary.Kpis.TotalRooms);
        Assert.Equal(64, summary.Kpis.OccupiedRooms);
        Assert.Equal(100.0m, summary.Kpis.OccupancyRatePercent);
        Assert.Equal(8, summary.Kpis.OverdueInvoicesCount);
        Assert.Equal(18, summary.Kpis.OpenTicketsCount);
        Assert.Equal(3, summary.Buildings.Count);
    }

    // 2. NFR-01 / FR-05: Sơ đồ phòng Grid 64 phòng / 3 dãy tải hoàn tất < 3 giây
    [Fact]
    public async Task TC_NFR_01_RoomGrid_64Rooms3Buildings_CompletesUnder3Seconds()
    {
        var dbName = nameof(TC_NFR_01_RoomGrid_64Rooms3Buildings_CompletesUnder3Seconds);
        var clock = new FakeClock();
        var ownerId = await SeedFull64RoomScaleAsync(dbName, clock, include12MonthHistory: false, includeCurrentMonthReadings: false);

        var user = new OwnerContext { UserId = ownerId };
        await using var db = CreateDb(dbName, clock, user);
        var roomService = new RoomService(
            db, user, new NoOpStorageService(), clock, CreateConfig(),
            new CreateRoomRequestValidator(), new UpdateRoomRequestValidator(), new UpdateRoomStatusRequestValidator());

        var sw = Stopwatch.StartNew();
        var grid = await roomService.GetRoomGridAsync(new RoomGridQueryDto());
        sw.Stop();

        Assert.True(sw.ElapsedMilliseconds < 3000, $"Room Grid 64 phòng mất {sw.ElapsedMilliseconds}ms (vượt ngưỡng 3000ms NFR-01).");
        Assert.Equal(64, grid.Summary.TotalRooms);
        Assert.Equal(64, grid.Summary.OccupiedCount);
        Assert.Equal(3, grid.Buildings.Count);
        Assert.Equal(64, grid.Buildings.Sum(b => b.Rooms.Count));
    }

    // 3. NFR-02 / FR-21: Tự động sinh hóa đơn hàng loạt cho trọn 64 phòng ACTIVE < 30 giây
    [Fact]
    public async Task TC_NFR_02_MonthlyInvoiceGeneration_64ActiveRooms_CompletesUnder30Seconds()
    {
        var dbName = nameof(TC_NFR_02_MonthlyInvoiceGeneration_64ActiveRooms_CompletesUnder30Seconds);
        var clock = new FakeClock();
        var ownerId = await SeedFull64RoomScaleAsync(dbName, clock, include12MonthHistory: false, includeCurrentMonthReadings: true);

        var user = new OwnerContext { UserId = ownerId };
        await using var db = CreateDb(dbName, clock, user);
        var utilityPriceService = new UtilityPriceService(db, user, new UpdateUtilityPricesRequestValidator());
        var invoiceService = new InvoiceService(
            db, user, clock, utilityPriceService, new NoOpEmailService(), CreateConfig(),
            NullLogger<InvoiceService>.Instance,
            new GenerateMonthlyInvoicesRequestValidator(),
            new UpsertInvoiceExtraFeeRequestValidator(),
            new SendInvoicesBatchRequestValidator(),
            new MarkCashPaidRequestValidator());

        var sw = Stopwatch.StartNew();
        var res = await invoiceService.GenerateMonthlyInvoicesAsync(
            new GenerateMonthlyInvoicesRequestDto { BillingMonth = "2027-01" },
            isSystemCronjob: true);
        sw.Stop();

        Assert.True(sw.ElapsedMilliseconds < 30000, $"Sinh 64 hóa đơn mất {sw.ElapsedMilliseconds}ms (vượt ngưỡng 30000ms NFR-02).");
        Assert.Equal(64, res.GeneratedCount);
        Assert.Equal(64, await db.Invoices.CountAsync(i => i.BillingMonth == "2027-01"));
    }

    // 4. FR-40..FR-43: Cả 3 Báo cáo & Xuất 3 tệp Excel .xlsx trên 64 phòng / 768 hóa đơn hoàn tất < 3 giây
    [Fact]
    public async Task TC_NFR_01_All3ReportsAndOpenXmlExcelExports_64RoomsScale_CompletesUnder3Seconds()
    {
        var dbName = nameof(TC_NFR_01_All3ReportsAndOpenXmlExcelExports_64RoomsScale_CompletesUnder3Seconds);
        var clock = new FakeClock { Current = new DateTimeOffset(2027, 2, 10, 9, 0, 0, TimeSpan.FromHours(7)) };
        var ownerId = await SeedFull64RoomScaleAsync(dbName, clock, include12MonthHistory: true, includeCurrentMonthReadings: false);

        var user = new OwnerContext { UserId = ownerId };
        await using var db = CreateDb(dbName, clock, user);
        var reportService = new ReportService(db, user, clock);

        var sw = Stopwatch.StartNew();
        var revenue = await reportService.GetRevenueReportAsync(new RevenueReportQueryDto { Months = 12 });
        var overdue = await reportService.GetOverdueDebtsReportAsync(null);
        var occupancy = await reportService.GetOccupancyReportAsync(new OccupancyReportQueryDto { Months = 12 });

        foreach (var type in new[] { "revenue", "overdue-debts", "occupancy" })
        {
            var xlsx = await reportService.ExportReportExcelAsync(new ExportReportExcelQueryDto { ReportType = type, Months = 12 });
            using var zip = new ZipArchive(new MemoryStream(xlsx.Content), ZipArchiveMode.Read);
            Assert.NotNull(zip.GetEntry("xl/worksheets/sheet1.xml"));
        }
        sw.Stop();

        Assert.True(sw.ElapsedMilliseconds < 3000, $"Toàn bộ 3 báo cáo + 3 file Excel (64 phòng / 768 HĐ) mất {sw.ElapsedMilliseconds}ms.");
        Assert.Equal(12, revenue.Series.Count);
        Assert.Equal(8, overdue.TotalOverdueCount);
        Assert.Equal(64, occupancy.TotalRooms);
    }

    // 5. Xác minh cấu hình ResponseCompression (Brotli + Gzip) trong Program.cs & tối ưu Next.js/Safari
    [Fact]
    public void ResponseCompression_ConfiguredWithBrotliAndGzip_InWebApiProgram()
    {
        var root = ResolveRepoRoot();
        var programCs = File.ReadAllText(Path.Combine(root, "backend", "src", "MBHMS.WebApi", "Program.cs"));
        Assert.Contains("AddResponseCompression", programCs);
        Assert.Contains("BrotliCompressionProvider", programCs);
        Assert.Contains("GzipCompressionProvider", programCs);
        Assert.Contains("UseResponseCompression", programCs);

        var nextConfig = File.ReadAllText(Path.Combine(root, "frontend", "next.config.ts"));
        Assert.Contains("compress: true", nextConfig);
        Assert.Contains("optimizePackageImports", nextConfig);
        Assert.Contains("lucide-react", nextConfig);
        Assert.Contains("recharts", nextConfig);

        var layoutTsx = File.ReadAllText(Path.Combine(root, "frontend", "src", "app", "layout.tsx"));
        Assert.Contains("viewportFit: \"cover\"", layoutTsx);
        Assert.DoesNotContain("userScalable: false", layoutTsx);
        Assert.DoesNotContain("maximumScale: 1", layoutTsx);
    }

    // 6. NFR-08 / NFR-12 / NFR-13: Kiểm chứng cấu hình tương thích Safari CSS, ngôn ngữ Việt & UTC+7
    [Fact]
    public void TC_NFR_08_09_12_VietnamCurrencyAndTimezoneContract_VerifiedAcrossFormattersAndClock()
    {
        var root = ResolveRepoRoot();
        var globalsCss = File.ReadAllText(Path.Combine(root, "frontend", "src", "app", "globals.css"));
        Assert.Contains("-webkit-text-size-adjust: 100%", globalsCss);
        Assert.Contains("min-height: 100dvh", globalsCss);
        Assert.Contains("overflow-x: clip", globalsCss);

        var formattersTs = File.ReadAllText(Path.Combine(root, "frontend", "src", "lib", "formatters.ts"));
        Assert.Contains("vi-VN", formattersTs);
        Assert.Contains("Asia/Ho_Chi_Minh", formattersTs);

        var provider = new DateTimeProvider();
        Assert.Equal(TimeSpan.FromHours(7), provider.NowOffset.Offset);
    }
}
