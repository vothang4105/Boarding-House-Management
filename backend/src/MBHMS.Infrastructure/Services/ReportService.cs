using System.Globalization;
using MBHMS.Application.Common.Interfaces;
using MBHMS.Application.Features.Reports.DTOs;
using MBHMS.Application.Features.Reports.Interfaces;
using MBHMS.Domain.Common;
using MBHMS.Domain.Enums;
using MBHMS.Domain.Exceptions;
using Microsoft.EntityFrameworkCore;

namespace MBHMS.Infrastructure.Services;

public class ReportService : IReportService
{
    private const int MinMonths = 1;
    private const int MaxMonths = 24;

    private readonly IApplicationDbContext _dbContext;
    private readonly ICurrentUserService _currentUserService;
    private readonly IDateTimeProvider _dateTimeProvider;

    public ReportService(
        IApplicationDbContext dbContext,
        ICurrentUserService currentUserService,
        IDateTimeProvider dateTimeProvider)
    {
        _dbContext = dbContext;
        _currentUserService = currentUserService;
        _dateTimeProvider = dateTimeProvider;
    }

    public async Task<RevenueReportDto> GetRevenueReportAsync(
        RevenueReportQueryDto query,
        CancellationToken cancellationToken = default)
    {
        if (!_currentUserService.IsAuthenticated || !_currentUserService.UserId.HasValue)
        {
            throw new UnauthorizedAccessException("Vui lòng đăng nhập để xem báo cáo doanh thu.");
        }

        if (!_currentUserService.IsOwner)
        {
            throw new ForbiddenAccessException("Chỉ Chủ trọ mới có quyền xem báo cáo doanh thu theo tháng.");
        }

        if (query.Months < MinMonths || query.Months > MaxMonths)
        {
            throw new BusinessRuleException(
                "FR-40",
                $"Số tháng báo cáo phải nằm trong khoảng từ {MinMonths} đến {MaxMonths} tháng.");
        }

        string? buildingName = null;
        if (query.BuildingId.HasValue)
        {
            var building = await _dbContext.Buildings
                .IgnoreQueryFilters()
                .AsNoTracking()
                .Where(b => b.Id == query.BuildingId.Value && !b.IsDeleted)
                .Select(b => new { b.Id, b.Name })
                .FirstOrDefaultAsync(cancellationToken);

            if (building is null)
            {
                throw new NotFoundException("Dãy trọ", query.BuildingId.Value);
            }

            buildingName = building.Name;
        }

        // Xây dựng danh sách liên tục `months` tháng gần nhất theo UTC+7 (tăng dần theo thời gian)
        var today = _dateTimeProvider.Today;
        var currentMonthStart = new DateOnly(today.Year, today.Month, 1);
        var monthWindow = new List<(string Key, string Label)>(query.Months);
        for (var offset = query.Months - 1; offset >= 0; offset--)
        {
            var monthDate = currentMonthStart.AddMonths(-offset);
            monthWindow.Add((
                monthDate.ToString("yyyy-MM", CultureInfo.InvariantCulture),
                monthDate.ToString("MM/yyyy", CultureInfo.InvariantCulture)));
        }

        var monthKeys = monthWindow.Select(m => m.Key).ToList();

        var invoicesQuery = _dbContext.Invoices
            .IgnoreQueryFilters()
            .AsNoTracking()
            .Where(i => !i.IsDeleted
                && !i.Room.IsDeleted
                && !i.Room.Building.IsDeleted
                && monthKeys.Contains(i.BillingMonth)
                && (i.Status == InvoiceStatus.Paid
                    || i.Status == InvoiceStatus.Sent
                    || i.Status == InvoiceStatus.Overdue));

        if (query.BuildingId.HasValue)
        {
            invoicesQuery = invoicesQuery.Where(i => i.Room.BuildingId == query.BuildingId.Value);
        }

        var rawInvoices = await invoicesQuery
            .Select(i => new { i.BillingMonth, i.Status, i.TotalAmount })
            .ToListAsync(cancellationToken);

        var groupedByMonth = rawInvoices
            .GroupBy(i => i.BillingMonth)
            .ToDictionary(g => g.Key, g => g.ToList());

        var series = new List<RevenueMonthPointDto>(query.Months);
        foreach (var (key, label) in monthWindow)
        {
            var bucket = groupedByMonth.GetValueOrDefault(key);
            if (bucket is null || bucket.Count == 0)
            {
                series.Add(new RevenueMonthPointDto
                {
                    BillingMonth = key,
                    MonthLabel = label,
                    PaidAmount = 0m,
                    PendingAmount = 0m,
                    OverdueAmount = 0m,
                    ExpectedAmount = 0m,
                    PaidCount = 0,
                    UnpaidCount = 0
                });
                continue;
            }

            var paidAmount = bucket.Where(x => x.Status == InvoiceStatus.Paid).Sum(x => x.TotalAmount);
            var pendingAmount = bucket.Where(x => x.Status == InvoiceStatus.Sent).Sum(x => x.TotalAmount);
            var overdueAmount = bucket.Where(x => x.Status == InvoiceStatus.Overdue).Sum(x => x.TotalAmount);
            var paidCount = bucket.Count(x => x.Status == InvoiceStatus.Paid);
            var unpaidCount = bucket.Count(x => x.Status == InvoiceStatus.Sent || x.Status == InvoiceStatus.Overdue);

            series.Add(new RevenueMonthPointDto
            {
                BillingMonth = key,
                MonthLabel = label,
                PaidAmount = paidAmount,
                PendingAmount = pendingAmount,
                OverdueAmount = overdueAmount,
                ExpectedAmount = paidAmount + pendingAmount + overdueAmount,
                PaidCount = paidCount,
                UnpaidCount = unpaidCount
            });
        }

        var totalCollected = series.Sum(s => s.PaidAmount);
        var totalExpected = series.Sum(s => s.ExpectedAmount);
        var totalOverdue = series.Sum(s => s.OverdueAmount);
        var averageMonthly = Math.Round(totalCollected / query.Months, 0, MidpointRounding.AwayFromZero);

        var topPoint = series
            .Where(s => s.PaidAmount > 0)
            .OrderByDescending(s => s.PaidAmount)
            .ThenByDescending(s => s.BillingMonth, StringComparer.Ordinal)
            .FirstOrDefault();

        var bestMonth = topPoint is null
            ? null
            : new RevenueBestMonthDto
            {
                BillingMonth = topPoint.BillingMonth,
                MonthLabel = topPoint.MonthLabel,
                PaidAmount = topPoint.PaidAmount
            };

        return new RevenueReportDto
        {
            Currency = "VND",
            Months = query.Months,
            BuildingId = query.BuildingId,
            BuildingName = buildingName,
            TotalCollected12Months = totalCollected,
            TotalExpected12Months = totalExpected,
            TotalOverdue12Months = totalOverdue,
            AverageMonthlyRevenue = averageMonthly,
            BestMonth = bestMonth,
            Series = series
        };
    }

    public async Task<OverdueDebtsReportDto> GetOverdueDebtsReportAsync(
        Guid? buildingId,
        CancellationToken cancellationToken = default)
    {
        if (!_currentUserService.IsAuthenticated || !_currentUserService.UserId.HasValue)
        {
            throw new UnauthorizedAccessException("Vui lòng đăng nhập để xem báo cáo công nợ.");
        }

        if (!_currentUserService.IsOwner && !_currentUserService.IsManager)
        {
            throw new ForbiddenAccessException("Chỉ Chủ trọ hoặc Quản lý dãy mới có quyền xem báo cáo công nợ quá hạn.");
        }

        string? buildingName = null;
        HashSet<Guid>? allowedBuildingIds = null;

        if (_currentUserService.IsManager)
        {
            var managerUserId = _currentUserService.UserId.Value;
            allowedBuildingIds = new HashSet<Guid>(_currentUserService.AssignedBuildingIds);

            var dbManagedIds = await _dbContext.Buildings
                .IgnoreQueryFilters()
                .AsNoTracking()
                .Where(b => !b.IsDeleted && b.ManagerId == managerUserId)
                .Select(b => b.Id)
                .ToListAsync(cancellationToken);

            foreach (var id in dbManagedIds)
            {
                allowedBuildingIds.Add(id);
            }

            if (buildingId.HasValue && !allowedBuildingIds.Contains(buildingId.Value))
            {
                throw new ForbiddenAccessException("Bạn chỉ có quyền xem công nợ quá hạn thuộc dãy trọ được phân công.");
            }
        }

        if (buildingId.HasValue)
        {
            var building = await _dbContext.Buildings
                .IgnoreQueryFilters()
                .AsNoTracking()
                .Where(b => b.Id == buildingId.Value && !b.IsDeleted)
                .Select(b => new { b.Id, b.Name })
                .FirstOrDefaultAsync(cancellationToken);

            if (building is null)
            {
                throw new NotFoundException("Dãy trọ", buildingId.Value);
            }

            buildingName = building.Name;
        }

        var overdueQuery = _dbContext.Invoices
            .IgnoreQueryFilters()
            .AsNoTracking()
            .Where(i => !i.IsDeleted
                && !i.Room.IsDeleted
                && !i.Room.Building.IsDeleted
                && i.Status == InvoiceStatus.Overdue);

        if (buildingId.HasValue)
        {
            overdueQuery = overdueQuery.Where(i => i.Room.BuildingId == buildingId.Value);
        }
        else if (allowedBuildingIds is not null)
        {
            overdueQuery = overdueQuery.Where(i => allowedBuildingIds.Contains(i.Room.BuildingId));
        }

        var rawItems = await overdueQuery
            .Select(i => new
            {
                i.Id,
                i.InvoiceCode,
                i.BillingMonth,
                i.Room.BuildingId,
                BuildingName = i.Room.Building.Name,
                i.Room.RoomNumber,
                TenantName = i.Contract.RepresentativeTenant.FullName,
                TenantPhone = i.Contract.RepresentativeTenant.PhoneNumber,
                i.DueDate,
                i.TotalAmount
            })
            .ToListAsync(cancellationToken);

        var today = _dateTimeProvider.Today;

        var items = rawItems
            .Select(i => new OverdueDebtItemDto
            {
                InvoiceId = i.Id,
                InvoiceCode = i.InvoiceCode,
                BillingMonth = i.BillingMonth,
                BuildingId = i.BuildingId,
                BuildingName = i.BuildingName,
                RoomNumber = i.RoomNumber,
                TenantName = i.TenantName,
                TenantPhone = i.TenantPhone,
                DueDate = i.DueDate,
                OverdueDays = Math.Max(1, today.DayNumber - i.DueDate.DayNumber),
                TotalAmount = i.TotalAmount
            })
            .OrderByDescending(i => i.OverdueDays)
            .ThenByDescending(i => i.TotalAmount)
            .ThenBy(i => i.InvoiceCode, StringComparer.Ordinal)
            .ToList();

        var totalAmount = items.Sum(i => i.TotalAmount);
        var avgDays = items.Count == 0
            ? 0m
            : Math.Round((decimal)items.Average(i => i.OverdueDays), 1, MidpointRounding.AwayFromZero);
        var maxDays = items.Count == 0 ? 0 : items[0].OverdueDays;

        return new OverdueDebtsReportDto
        {
            BuildingId = buildingId,
            BuildingName = buildingName,
            TotalOverdueCount = items.Count,
            TotalOverdueAmount = totalAmount,
            AverageOverdueDays = avgDays,
            MaxOverdueDays = maxDays,
            Items = items
        };
    }

    public async Task<OccupancyReportDto> GetOccupancyReportAsync(
        OccupancyReportQueryDto query,
        CancellationToken cancellationToken = default)
    {
        if (!_currentUserService.IsAuthenticated || !_currentUserService.UserId.HasValue)
        {
            throw new UnauthorizedAccessException("Vui lòng đăng nhập để xem báo cáo tỷ lệ lấp đầy.");
        }

        if (!_currentUserService.IsOwner)
        {
            throw new ForbiddenAccessException("Chỉ Chủ trọ mới có quyền xem báo cáo tỷ lệ lấp đầy.");
        }

        if (query.Months < MinMonths || query.Months > MaxMonths)
        {
            throw new BusinessRuleException(
                "FR-42",
                $"Số tháng báo cáo phải nằm trong khoảng từ {MinMonths} đến {MaxMonths} tháng.");
        }

        string? buildingName = null;
        var buildingsQuery = _dbContext.Buildings
            .IgnoreQueryFilters()
            .AsNoTracking()
            .Where(b => !b.IsDeleted);

        if (query.BuildingId.HasValue)
        {
            var found = await buildingsQuery
                .Where(b => b.Id == query.BuildingId.Value)
                .Select(b => new { b.Id, b.Name })
                .FirstOrDefaultAsync(cancellationToken);

            if (found is null)
            {
                throw new NotFoundException("Dãy trọ", query.BuildingId.Value);
            }

            buildingName = found.Name;
            buildingsQuery = buildingsQuery.Where(b => b.Id == query.BuildingId.Value);
        }

        var buildings = await buildingsQuery
            .OrderBy(b => b.Name)
            .Select(b => new { b.Id, b.Name })
            .ToListAsync(cancellationToken);

        var roomsQuery = _dbContext.Rooms
            .IgnoreQueryFilters()
            .AsNoTracking()
            .Where(r => !r.IsDeleted && !r.Building.IsDeleted);

        if (query.BuildingId.HasValue)
        {
            roomsQuery = roomsQuery.Where(r => r.BuildingId == query.BuildingId.Value);
        }

        var rooms = await roomsQuery
            .Select(r => new { r.Id, r.BuildingId, r.Status })
            .ToListAsync(cancellationToken);

        var roomsByBuilding = rooms.GroupBy(r => r.BuildingId).ToDictionary(g => g.Key, g => g.ToList());
        var buildingItems = buildings.Select(b =>
        {
            var bRooms = roomsByBuilding.GetValueOrDefault(b.Id);
            var total = bRooms?.Count ?? 0;
            var occupied = bRooms?.Count(r => r.Status == RoomStatus.Occupied) ?? 0;
            var empty = bRooms?.Count(r => r.Status == RoomStatus.Empty) ?? 0;
            var deposited = bRooms?.Count(r => r.Status == RoomStatus.Deposited) ?? 0;
            var maintenance = bRooms?.Count(r => r.Status == RoomStatus.Maintenance) ?? 0;

            return new BuildingOccupancyItemDto
            {
                BuildingId = b.Id,
                BuildingName = b.Name,
                TotalRooms = total,
                OccupiedRooms = occupied,
                EmptyRooms = empty,
                DepositedRooms = deposited,
                MaintenanceRooms = maintenance,
                OccupancyRatePercent = CalculatePercent(occupied, total)
            };
        }).ToList();

        var totalRooms = rooms.Count;
        var currentOccupied = rooms.Count(r => r.Status == RoomStatus.Occupied);
        var currentEmpty = rooms.Count(r => r.Status == RoomStatus.Empty);

        // Chuỗi tỷ lệ lấp đầy liên tục theo tháng
        var today = _dateTimeProvider.Today;
        var currentMonthStart = new DateOnly(today.Year, today.Month, 1);
        var windowStart = currentMonthStart.AddMonths(-(query.Months - 1));

        var contractsQuery = _dbContext.Contracts
            .IgnoreQueryFilters()
            .AsNoTracking()
            .Where(c => !c.IsDeleted
                && !c.Room.IsDeleted
                && !c.Room.Building.IsDeleted
                && c.Status != ContractStatus.Draft
                && c.EndDate >= windowStart);

        if (query.BuildingId.HasValue)
        {
            contractsQuery = contractsQuery.Where(c => c.Room.BuildingId == query.BuildingId.Value);
        }

        var contracts = await contractsQuery
            .Select(c => new { c.RoomId, c.StartDate, c.EndDate, c.Status })
            .ToListAsync(cancellationToken);

        var monthlySeries = new List<MonthlyOccupancyPointDto>(query.Months);
        for (var offset = query.Months - 1; offset >= 0; offset--)
        {
            var monthStart = currentMonthStart.AddMonths(-offset);
            var monthEnd = monthStart.AddMonths(1).AddDays(-1);
            var effectiveEnd = monthEnd > today ? today : monthEnd;

            int occupiedInMonth;
            if (offset == 0)
            {
                // Tháng hiện tại phản ánh chính xác số phòng đang thuê thực tế
                occupiedInMonth = currentOccupied;
            }
            else
            {
                occupiedInMonth = contracts
                    .Where(c => c.StartDate <= effectiveEnd && c.EndDate >= monthStart)
                    .Select(c => c.RoomId)
                    .Distinct()
                    .Count();

                if (occupiedInMonth > totalRooms)
                {
                    occupiedInMonth = totalRooms;
                }
            }

            monthlySeries.Add(new MonthlyOccupancyPointDto
            {
                BillingMonth = monthStart.ToString("yyyy-MM", CultureInfo.InvariantCulture),
                MonthLabel = monthStart.ToString("MM/yyyy", CultureInfo.InvariantCulture),
                TotalRooms = totalRooms,
                OccupiedRooms = occupiedInMonth,
                OccupancyRatePercent = CalculatePercent(occupiedInMonth, totalRooms)
            });
        }

        return new OccupancyReportDto
        {
            Months = query.Months,
            BuildingId = query.BuildingId,
            BuildingName = buildingName,
            TotalRooms = totalRooms,
            OccupiedRooms = currentOccupied,
            EmptyRooms = currentEmpty,
            CurrentOccupancyRatePercent = CalculatePercent(currentOccupied, totalRooms),
            Buildings = buildingItems,
            MonthlySeries = monthlySeries
        };
    }

    public async Task<ExportedExcelFileDto> ExportReportExcelAsync(
        ExportReportExcelQueryDto query,
        CancellationToken cancellationToken = default)
    {
        if (!_currentUserService.IsAuthenticated || !_currentUserService.UserId.HasValue)
        {
            throw new UnauthorizedAccessException("Vui lòng đăng nhập để xuất báo cáo Excel.");
        }

        if (!_currentUserService.IsOwner)
        {
            throw new ForbiddenAccessException("Chỉ Chủ trọ mới có quyền xuất báo cáo tài chính ra tệp Excel.");
        }

        var normalizedType = (query.ReportType ?? string.Empty).Trim().ToLowerInvariant();
        var stamp = _dateTimeProvider.Today.ToString("yyyyMM", CultureInfo.InvariantCulture);

        return normalizedType switch
        {
            "revenue" => await BuildRevenueExcelAsync(query.Months, query.BuildingId, stamp, cancellationToken),
            "overdue-debts" => await BuildOverdueDebtsExcelAsync(query.BuildingId, stamp, cancellationToken),
            "occupancy" => await BuildOccupancyExcelAsync(query.Months, query.BuildingId, stamp, cancellationToken),
            _ => throw new BusinessRuleException(
                "FR-43",
                "Loại báo cáo xuất Excel không hợp lệ. Chỉ chấp nhận: revenue, overdue-debts hoặc occupancy.")
        };
    }

    private async Task<ExportedExcelFileDto> BuildRevenueExcelAsync(
        int months,
        Guid? buildingId,
        string stamp,
        CancellationToken cancellationToken)
    {
        var report = await GetRevenueReportAsync(
            new RevenueReportQueryDto { Months = months, BuildingId = buildingId },
            cancellationToken);

        var headers = new[]
        {
            "Kỳ tháng",
            "Doanh thu đã thu (VNĐ)",
            "Chờ thanh toán (VNĐ)",
            "Quá hạn (VNĐ)",
            "Tổng dự thu (VNĐ)",
            "HĐ đã thu",
            "HĐ chưa thu"
        };

        var rows = new List<IReadOnlyList<SimpleXlsxWorkbookBuilder.XlsxCell>>();
        foreach (var item in report.Series)
        {
            rows.Add(new[]
            {
                new SimpleXlsxWorkbookBuilder.XlsxCell($"Tháng {item.MonthLabel}", SimpleXlsxWorkbookBuilder.CellKind.Text),
                new SimpleXlsxWorkbookBuilder.XlsxCell(item.PaidAmount, SimpleXlsxWorkbookBuilder.CellKind.CurrencyVnd),
                new SimpleXlsxWorkbookBuilder.XlsxCell(item.PendingAmount, SimpleXlsxWorkbookBuilder.CellKind.CurrencyVnd),
                new SimpleXlsxWorkbookBuilder.XlsxCell(item.OverdueAmount, SimpleXlsxWorkbookBuilder.CellKind.CurrencyVnd),
                new SimpleXlsxWorkbookBuilder.XlsxCell(item.ExpectedAmount, SimpleXlsxWorkbookBuilder.CellKind.CurrencyVnd),
                new SimpleXlsxWorkbookBuilder.XlsxCell(item.PaidCount, SimpleXlsxWorkbookBuilder.CellKind.Integer),
                new SimpleXlsxWorkbookBuilder.XlsxCell(item.UnpaidCount, SimpleXlsxWorkbookBuilder.CellKind.Integer)
            });
        }

        rows.Add(new[]
        {
            new SimpleXlsxWorkbookBuilder.XlsxCell("TỔNG CỘNG", SimpleXlsxWorkbookBuilder.CellKind.TotalText),
            new SimpleXlsxWorkbookBuilder.XlsxCell(report.TotalCollected12Months, SimpleXlsxWorkbookBuilder.CellKind.TotalCurrencyVnd),
            new SimpleXlsxWorkbookBuilder.XlsxCell(report.Series.Sum(s => s.PendingAmount), SimpleXlsxWorkbookBuilder.CellKind.TotalCurrencyVnd),
            new SimpleXlsxWorkbookBuilder.XlsxCell(report.TotalOverdue12Months, SimpleXlsxWorkbookBuilder.CellKind.TotalCurrencyVnd),
            new SimpleXlsxWorkbookBuilder.XlsxCell(report.TotalExpected12Months, SimpleXlsxWorkbookBuilder.CellKind.TotalCurrencyVnd),
            new SimpleXlsxWorkbookBuilder.XlsxCell(report.Series.Sum(s => s.PaidCount), SimpleXlsxWorkbookBuilder.CellKind.TotalInteger),
            new SimpleXlsxWorkbookBuilder.XlsxCell(report.Series.Sum(s => s.UnpaidCount), SimpleXlsxWorkbookBuilder.CellKind.TotalInteger)
        });

        var bytes = SimpleXlsxWorkbookBuilder.BuildSingleSheetWorkbook("DoanhThu", headers, rows);
        return new ExportedExcelFileDto
        {
            FileName = $"MBHMS_BaoCao_DoanhThu_{stamp}.xlsx",
            Content = bytes
        };
    }

    private async Task<ExportedExcelFileDto> BuildOverdueDebtsExcelAsync(
        Guid? buildingId,
        string stamp,
        CancellationToken cancellationToken)
    {
        var report = await GetOverdueDebtsReportAsync(buildingId, cancellationToken);

        var headers = new[]
        {
            "Mã hóa đơn",
            "Kỳ tháng",
            "Dãy trọ",
            "Phòng",
            "Khách thuê",
            "Số điện thoại",
            "Hạn thanh toán",
            "Số ngày trễ",
            "Tổng tiền (VNĐ)"
        };

        var rows = new List<IReadOnlyList<SimpleXlsxWorkbookBuilder.XlsxCell>>();
        foreach (var item in report.Items)
        {
            rows.Add(new[]
            {
                new SimpleXlsxWorkbookBuilder.XlsxCell(item.InvoiceCode, SimpleXlsxWorkbookBuilder.CellKind.Text),
                new SimpleXlsxWorkbookBuilder.XlsxCell(item.BillingMonth, SimpleXlsxWorkbookBuilder.CellKind.Text),
                new SimpleXlsxWorkbookBuilder.XlsxCell(item.BuildingName, SimpleXlsxWorkbookBuilder.CellKind.Text),
                new SimpleXlsxWorkbookBuilder.XlsxCell(item.RoomNumber, SimpleXlsxWorkbookBuilder.CellKind.Text),
                new SimpleXlsxWorkbookBuilder.XlsxCell(item.TenantName, SimpleXlsxWorkbookBuilder.CellKind.Text),
                new SimpleXlsxWorkbookBuilder.XlsxCell(item.TenantPhone, SimpleXlsxWorkbookBuilder.CellKind.Text),
                new SimpleXlsxWorkbookBuilder.XlsxCell(item.DueDate.ToString("dd/MM/yyyy", CultureInfo.InvariantCulture), SimpleXlsxWorkbookBuilder.CellKind.Text),
                new SimpleXlsxWorkbookBuilder.XlsxCell(item.OverdueDays, SimpleXlsxWorkbookBuilder.CellKind.Integer),
                new SimpleXlsxWorkbookBuilder.XlsxCell(item.TotalAmount, SimpleXlsxWorkbookBuilder.CellKind.CurrencyVnd)
            });
        }

        rows.Add(new[]
        {
            new SimpleXlsxWorkbookBuilder.XlsxCell("TỔNG CỘNG", SimpleXlsxWorkbookBuilder.CellKind.TotalText),
            new SimpleXlsxWorkbookBuilder.XlsxCell(string.Empty, SimpleXlsxWorkbookBuilder.CellKind.TotalText),
            new SimpleXlsxWorkbookBuilder.XlsxCell(string.Empty, SimpleXlsxWorkbookBuilder.CellKind.TotalText),
            new SimpleXlsxWorkbookBuilder.XlsxCell(string.Empty, SimpleXlsxWorkbookBuilder.CellKind.TotalText),
            new SimpleXlsxWorkbookBuilder.XlsxCell($"{report.TotalOverdueCount} hóa đơn quá hạn", SimpleXlsxWorkbookBuilder.CellKind.TotalText),
            new SimpleXlsxWorkbookBuilder.XlsxCell(string.Empty, SimpleXlsxWorkbookBuilder.CellKind.TotalText),
            new SimpleXlsxWorkbookBuilder.XlsxCell(string.Empty, SimpleXlsxWorkbookBuilder.CellKind.TotalText),
            new SimpleXlsxWorkbookBuilder.XlsxCell(report.MaxOverdueDays, SimpleXlsxWorkbookBuilder.CellKind.TotalInteger),
            new SimpleXlsxWorkbookBuilder.XlsxCell(report.TotalOverdueAmount, SimpleXlsxWorkbookBuilder.CellKind.TotalCurrencyVnd)
        });

        var bytes = SimpleXlsxWorkbookBuilder.BuildSingleSheetWorkbook("CongNoQuaHan", headers, rows);
        return new ExportedExcelFileDto
        {
            FileName = $"MBHMS_BaoCao_CongNo_{stamp}.xlsx",
            Content = bytes
        };
    }

    private async Task<ExportedExcelFileDto> BuildOccupancyExcelAsync(
        int months,
        Guid? buildingId,
        string stamp,
        CancellationToken cancellationToken)
    {
        var report = await GetOccupancyReportAsync(
            new OccupancyReportQueryDto { Months = months, BuildingId = buildingId },
            cancellationToken);

        var headers = new[]
        {
            "Dãy trọ",
            "Tổng số phòng",
            "Đang thuê",
            "Phòng trống",
            "Đặt cọc",
            "Bảo trì",
            "Tỷ lệ lấp đầy (%)"
        };

        var rows = new List<IReadOnlyList<SimpleXlsxWorkbookBuilder.XlsxCell>>();
        foreach (var b in report.Buildings)
        {
            rows.Add(new[]
            {
                new SimpleXlsxWorkbookBuilder.XlsxCell(b.BuildingName, SimpleXlsxWorkbookBuilder.CellKind.Text),
                new SimpleXlsxWorkbookBuilder.XlsxCell(b.TotalRooms, SimpleXlsxWorkbookBuilder.CellKind.Integer),
                new SimpleXlsxWorkbookBuilder.XlsxCell(b.OccupiedRooms, SimpleXlsxWorkbookBuilder.CellKind.Integer),
                new SimpleXlsxWorkbookBuilder.XlsxCell(b.EmptyRooms, SimpleXlsxWorkbookBuilder.CellKind.Integer),
                new SimpleXlsxWorkbookBuilder.XlsxCell(b.DepositedRooms, SimpleXlsxWorkbookBuilder.CellKind.Integer),
                new SimpleXlsxWorkbookBuilder.XlsxCell(b.MaintenanceRooms, SimpleXlsxWorkbookBuilder.CellKind.Integer),
                new SimpleXlsxWorkbookBuilder.XlsxCell(b.OccupancyRatePercent, SimpleXlsxWorkbookBuilder.CellKind.Percent)
            });
        }

        rows.Add(new[]
        {
            new SimpleXlsxWorkbookBuilder.XlsxCell("TỔNG CỘNG", SimpleXlsxWorkbookBuilder.CellKind.TotalText),
            new SimpleXlsxWorkbookBuilder.XlsxCell(report.TotalRooms, SimpleXlsxWorkbookBuilder.CellKind.TotalInteger),
            new SimpleXlsxWorkbookBuilder.XlsxCell(report.OccupiedRooms, SimpleXlsxWorkbookBuilder.CellKind.TotalInteger),
            new SimpleXlsxWorkbookBuilder.XlsxCell(report.EmptyRooms, SimpleXlsxWorkbookBuilder.CellKind.TotalInteger),
            new SimpleXlsxWorkbookBuilder.XlsxCell(report.Buildings.Sum(b => b.DepositedRooms), SimpleXlsxWorkbookBuilder.CellKind.TotalInteger),
            new SimpleXlsxWorkbookBuilder.XlsxCell(report.Buildings.Sum(b => b.MaintenanceRooms), SimpleXlsxWorkbookBuilder.CellKind.TotalInteger),
            new SimpleXlsxWorkbookBuilder.XlsxCell(report.CurrentOccupancyRatePercent, SimpleXlsxWorkbookBuilder.CellKind.Percent)
        });

        var bytes = SimpleXlsxWorkbookBuilder.BuildSingleSheetWorkbook("TyLeLapDay", headers, rows);
        return new ExportedExcelFileDto
        {
            FileName = $"MBHMS_BaoCao_LapDay_{stamp}.xlsx",
            Content = bytes
        };
    }

    private static decimal CalculatePercent(decimal numerator, decimal denominator)
    {
        if (denominator <= 0)
        {
            return 0m;
        }

        return Math.Round((numerator / denominator) * 100m, 1, MidpointRounding.AwayFromZero);
    }
}
