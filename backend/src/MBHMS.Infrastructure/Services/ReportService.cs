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
}
