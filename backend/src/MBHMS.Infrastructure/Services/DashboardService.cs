using System.Diagnostics;
using System.Globalization;
using System.Text.RegularExpressions;
using MBHMS.Application.Common.Interfaces;
using MBHMS.Application.Features.Dashboard.DTOs;
using MBHMS.Application.Features.Dashboard.Interfaces;
using MBHMS.Domain.Common;
using MBHMS.Domain.Constants;
using MBHMS.Domain.Enums;
using MBHMS.Domain.Exceptions;
using Microsoft.EntityFrameworkCore;

namespace MBHMS.Infrastructure.Services;

public partial class DashboardService : IDashboardService
{
    private readonly IApplicationDbContext _dbContext;
    private readonly ICurrentUserService _currentUserService;
    private readonly IDateTimeProvider _dateTimeProvider;

    public DashboardService(
        IApplicationDbContext dbContext,
        ICurrentUserService currentUserService,
        IDateTimeProvider dateTimeProvider)
    {
        _dbContext = dbContext;
        _currentUserService = currentUserService;
        _dateTimeProvider = dateTimeProvider;
    }

    public async Task<DashboardSummaryDto> GetSummaryAsync(
        DashboardSummaryQueryDto query,
        CancellationToken cancellationToken = default)
    {
        if (!_currentUserService.IsAuthenticated || !_currentUserService.UserId.HasValue)
        {
            throw new UnauthorizedAccessException("Vui lòng đăng nhập để xem bảng điều khiển.");
        }

        if (!_currentUserService.IsOwner)
        {
            throw new ForbiddenAccessException("Chỉ Chủ trọ mới có quyền xem bảng điều khiển tổng hợp toàn hệ thống.");
        }

        var stopwatch = Stopwatch.StartNew();

        var today = _dateTimeProvider.Today;
        var billingMonth = NormalizeBillingMonth(query.BillingMonth, today);
        var buildingId = query.BuildingId;

        var buildingsQuery = _dbContext.Buildings
            .IgnoreQueryFilters()
            .AsNoTracking()
            .Where(b => !b.IsDeleted);

        if (buildingId.HasValue)
        {
            var exists = await buildingsQuery.AnyAsync(b => b.Id == buildingId.Value, cancellationToken);
            if (!exists)
            {
                throw new NotFoundException("Dãy trọ", buildingId.Value);
            }

            buildingsQuery = buildingsQuery.Where(b => b.Id == buildingId.Value);
        }

        var buildings = await buildingsQuery
            .OrderBy(b => b.Name)
            .Select(b => new { b.Id, b.Name })
            .ToListAsync(cancellationToken);

        var roomsQuery = _dbContext.Rooms
            .IgnoreQueryFilters()
            .AsNoTracking()
            .Where(r => !r.IsDeleted && !r.Building.IsDeleted);

        if (buildingId.HasValue)
        {
            roomsQuery = roomsQuery.Where(r => r.BuildingId == buildingId.Value);
        }

        var rooms = await roomsQuery
            .Select(r => new { r.BuildingId, r.Status })
            .ToListAsync(cancellationToken);

        // Một truy vấn duy nhất lấy cả hóa đơn kỳ đang xem lẫn hóa đơn OVERDUE hiện hữu (tối ưu NFR-01)
        var invoicesQuery = _dbContext.Invoices
            .IgnoreQueryFilters()
            .AsNoTracking()
            .Where(i => !i.IsDeleted
                && !i.Room.IsDeleted
                && !i.Room.Building.IsDeleted
                && (i.BillingMonth == billingMonth || i.Status == InvoiceStatus.Overdue));

        if (buildingId.HasValue)
        {
            invoicesQuery = invoicesQuery.Where(i => i.Room.BuildingId == buildingId.Value);
        }

        var invoices = await invoicesQuery
            .Select(i => new
            {
                i.Room.BuildingId,
                i.BillingMonth,
                i.Status,
                i.TotalAmount
            })
            .ToListAsync(cancellationToken);

        var openTicketsQuery = _dbContext.Tickets
            .IgnoreQueryFilters()
            .AsNoTracking()
            .Where(t => !t.Room.IsDeleted
                && !t.Room.Building.IsDeleted
                && !t.Tenant.IsDeleted
                && (t.Status == TicketStatus.New || t.Status == TicketStatus.InProgress));

        if (buildingId.HasValue)
        {
            openTicketsQuery = openTicketsQuery.Where(t => t.Room.BuildingId == buildingId.Value);
        }

        var openTickets = await openTicketsQuery
            .Select(t => new { t.Room.BuildingId, t.Severity })
            .ToListAsync(cancellationToken);

        var expiryCutoff = today.AddDays(BusinessRulesConstants.ContractExpiryReminderDays);
        var expiringContractsQuery = _dbContext.Contracts
            .IgnoreQueryFilters()
            .AsNoTracking()
            .Where(c => !c.IsDeleted
                && !c.Room.IsDeleted
                && !c.Room.Building.IsDeleted
                && c.Status == ContractStatus.Active
                && c.EndDate >= today
                && c.EndDate <= expiryCutoff);

        if (buildingId.HasValue)
        {
            expiringContractsQuery = expiringContractsQuery.Where(c => c.Room.BuildingId == buildingId.Value);
        }

        var expiringContractsCount = await expiringContractsQuery.CountAsync(cancellationToken);

        var viewingQuery = _dbContext.ViewingRequests
            .IgnoreQueryFilters()
            .AsNoTracking()
            .Where(v => !v.Room.IsDeleted
                && !v.Room.Building.IsDeleted
                && v.Status == ViewingRequestStatus.Pending);

        if (buildingId.HasValue)
        {
            viewingQuery = viewingQuery.Where(v => v.Room.BuildingId == buildingId.Value);
        }

        var pendingViewingCount = await viewingQuery.CountAsync(cancellationToken);

        // Tính 4 chỉ số KPI tổng hợp (FR-39)
        var totalRooms = rooms.Count;
        var occupiedRooms = rooms.Count(r => r.Status == RoomStatus.Occupied);
        var emptyRooms = rooms.Count(r => r.Status == RoomStatus.Empty);
        var depositedRooms = rooms.Count(r => r.Status == RoomStatus.Deposited);
        var maintenanceRooms = rooms.Count(r => r.Status == RoomStatus.Maintenance);
        var occupancyRate = CalculatePercent(occupiedRooms, totalRooms);

        var monthInvoices = invoices.Where(i => i.BillingMonth == billingMonth).ToList();
        var monthlyCollectedRevenue = monthInvoices
            .Where(i => i.Status == InvoiceStatus.Paid)
            .Sum(i => i.TotalAmount);
        var monthlyExpectedRevenue = monthInvoices
            .Where(i => i.Status == InvoiceStatus.Sent
                || i.Status == InvoiceStatus.Paid
                || i.Status == InvoiceStatus.Overdue)
            .Sum(i => i.TotalAmount);
        var collectionRate = CalculatePercent(monthlyCollectedRevenue, monthlyExpectedRevenue);

        var overdueInvoices = invoices.Where(i => i.Status == InvoiceStatus.Overdue).ToList();
        var overdueInvoicesCount = overdueInvoices.Count;
        var overdueTotalAmount = overdueInvoices.Sum(i => i.TotalAmount);

        var openTicketsCount = openTickets.Count;
        var urgentTicketsCount = openTickets.Count(t => t.Severity == TicketSeverity.Urgent);

        // Phân tách theo từng dãy trọ
        var roomsByBuilding = rooms.GroupBy(r => r.BuildingId).ToDictionary(g => g.Key, g => g.ToList());
        var monthInvoicesByBuilding = monthInvoices.GroupBy(i => i.BuildingId).ToDictionary(g => g.Key, g => g.ToList());
        var overdueByBuilding = overdueInvoices.GroupBy(i => i.BuildingId).ToDictionary(g => g.Key, g => g.Count());
        var ticketsByBuilding = openTickets.GroupBy(t => t.BuildingId).ToDictionary(g => g.Key, g => g.Count());

        var buildingBreakdowns = buildings.Select(b =>
        {
            var bRooms = roomsByBuilding.GetValueOrDefault(b.Id);
            var bTotal = bRooms?.Count ?? 0;
            var bOccupied = bRooms?.Count(r => r.Status == RoomStatus.Occupied) ?? 0;
            var bEmpty = bRooms?.Count(r => r.Status == RoomStatus.Empty) ?? 0;
            var bCollected = monthInvoicesByBuilding.GetValueOrDefault(b.Id)?
                .Where(i => i.Status == InvoiceStatus.Paid)
                .Sum(i => i.TotalAmount) ?? 0m;

            return new DashboardBuildingBreakdownDto
            {
                BuildingId = b.Id,
                BuildingName = b.Name,
                TotalRooms = bTotal,
                OccupiedRooms = bOccupied,
                EmptyRooms = bEmpty,
                OccupancyRatePercent = CalculatePercent(bOccupied, bTotal),
                MonthlyCollectedRevenue = bCollected,
                OverdueInvoicesCount = overdueByBuilding.GetValueOrDefault(b.Id, 0),
                OpenTicketsCount = ticketsByBuilding.GetValueOrDefault(b.Id, 0)
            };
        }).ToList();

        stopwatch.Stop();

        return new DashboardSummaryDto
        {
            BillingMonth = billingMonth,
            BuildingId = buildingId,
            Kpis = new DashboardKpisDto
            {
                TotalRooms = totalRooms,
                OccupiedRooms = occupiedRooms,
                EmptyRooms = emptyRooms,
                DepositedRooms = depositedRooms,
                MaintenanceRooms = maintenanceRooms,
                OccupancyRatePercent = occupancyRate,
                MonthlyCollectedRevenue = monthlyCollectedRevenue,
                MonthlyExpectedRevenue = monthlyExpectedRevenue,
                CollectionRatePercent = collectionRate,
                OverdueInvoicesCount = overdueInvoicesCount,
                OverdueTotalAmount = overdueTotalAmount,
                OpenTicketsCount = openTicketsCount,
                UrgentTicketsCount = urgentTicketsCount
            },
            ExpiringContractsIn30DaysCount = expiringContractsCount,
            PendingViewingRequestsCount = pendingViewingCount,
            Buildings = buildingBreakdowns,
            GeneratedAt = _dateTimeProvider.NowOffset,
            QueryExecutionMs = stopwatch.ElapsedMilliseconds
        };
    }

    private static string NormalizeBillingMonth(string? raw, DateOnly today)
    {
        if (string.IsNullOrWhiteSpace(raw))
        {
            return today.ToString("yyyy-MM", CultureInfo.InvariantCulture);
        }

        var trimmed = raw.Trim();
        if (!BillingMonthRegex().IsMatch(trimmed))
        {
            throw new BusinessRuleException(
                "FR-39",
                "Định dạng kỳ tháng không hợp lệ. Vui lòng sử dụng chuẩn YYYY-MM (ví dụ: 2026-11).");
        }

        return trimmed;
    }

    private static decimal CalculatePercent(decimal numerator, decimal denominator)
    {
        if (denominator <= 0)
        {
            return 0m;
        }

        return Math.Round((numerator / denominator) * 100m, 1, MidpointRounding.AwayFromZero);
    }

    [GeneratedRegex(@"^\d{4}-(0[1-9]|1[0-2])$")]
    private static partial Regex BillingMonthRegex();
}
