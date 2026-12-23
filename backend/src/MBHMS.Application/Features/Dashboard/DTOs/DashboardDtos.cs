namespace MBHMS.Application.Features.Dashboard.DTOs;

public class DashboardSummaryQueryDto
{
    public Guid? BuildingId { get; set; }
    public string? BillingMonth { get; set; }
}

public class DashboardKpisDto
{
    public int TotalRooms { get; set; }
    public int OccupiedRooms { get; set; }
    public int EmptyRooms { get; set; }
    public int DepositedRooms { get; set; }
    public int MaintenanceRooms { get; set; }
    public decimal OccupancyRatePercent { get; set; }

    public decimal MonthlyCollectedRevenue { get; set; }
    public decimal MonthlyExpectedRevenue { get; set; }
    public decimal CollectionRatePercent { get; set; }

    public int OverdueInvoicesCount { get; set; }
    public decimal OverdueTotalAmount { get; set; }

    public int OpenTicketsCount { get; set; }
    public int UrgentTicketsCount { get; set; }
}

public class DashboardBuildingBreakdownDto
{
    public Guid BuildingId { get; set; }
    public string BuildingName { get; set; } = string.Empty;
    public int TotalRooms { get; set; }
    public int OccupiedRooms { get; set; }
    public int EmptyRooms { get; set; }
    public decimal OccupancyRatePercent { get; set; }
    public decimal MonthlyCollectedRevenue { get; set; }
    public int OverdueInvoicesCount { get; set; }
    public int OpenTicketsCount { get; set; }
}

public class DashboardSummaryDto
{
    public string BillingMonth { get; set; } = string.Empty;
    public Guid? BuildingId { get; set; }
    public DashboardKpisDto Kpis { get; set; } = new();
    public int ExpiringContractsIn30DaysCount { get; set; }
    public int PendingViewingRequestsCount { get; set; }
    public IReadOnlyList<DashboardBuildingBreakdownDto> Buildings { get; set; } =
        Array.Empty<DashboardBuildingBreakdownDto>();
    public DateTimeOffset GeneratedAt { get; set; }
    public long QueryExecutionMs { get; set; }
}
