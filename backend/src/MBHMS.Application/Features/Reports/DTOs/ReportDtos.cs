namespace MBHMS.Application.Features.Reports.DTOs;

public class RevenueReportQueryDto
{
    public int Months { get; set; } = 12;
    public Guid? BuildingId { get; set; }
}

public class RevenueMonthPointDto
{
    public string BillingMonth { get; set; } = string.Empty;
    public string MonthLabel { get; set; } = string.Empty;
    public decimal PaidAmount { get; set; }
    public decimal PendingAmount { get; set; }
    public decimal OverdueAmount { get; set; }
    public decimal ExpectedAmount { get; set; }
    public int PaidCount { get; set; }
    public int UnpaidCount { get; set; }
}

public class RevenueBestMonthDto
{
    public string BillingMonth { get; set; } = string.Empty;
    public string MonthLabel { get; set; } = string.Empty;
    public decimal PaidAmount { get; set; }
}

public class RevenueReportDto
{
    public string Currency { get; set; } = "VND";
    public int Months { get; set; }
    public Guid? BuildingId { get; set; }
    public string? BuildingName { get; set; }
    public decimal TotalCollected12Months { get; set; }
    public decimal TotalExpected12Months { get; set; }
    public decimal TotalOverdue12Months { get; set; }
    public decimal AverageMonthlyRevenue { get; set; }
    public RevenueBestMonthDto? BestMonth { get; set; }
    public IReadOnlyList<RevenueMonthPointDto> Series { get; set; } =
        Array.Empty<RevenueMonthPointDto>();
}
