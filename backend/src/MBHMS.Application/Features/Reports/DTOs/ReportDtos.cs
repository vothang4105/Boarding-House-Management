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

public class OverdueDebtItemDto
{
    public Guid InvoiceId { get; set; }
    public string InvoiceCode { get; set; } = string.Empty;
    public string BillingMonth { get; set; } = string.Empty;
    public Guid BuildingId { get; set; }
    public string BuildingName { get; set; } = string.Empty;
    public string RoomNumber { get; set; } = string.Empty;
    public string TenantName { get; set; } = string.Empty;
    public string TenantPhone { get; set; } = string.Empty;
    public DateOnly DueDate { get; set; }
    public int OverdueDays { get; set; }
    public decimal TotalAmount { get; set; }
}

public class OverdueDebtsReportDto
{
    public Guid? BuildingId { get; set; }
    public string? BuildingName { get; set; }
    public int TotalOverdueCount { get; set; }
    public decimal TotalOverdueAmount { get; set; }
    public decimal AverageOverdueDays { get; set; }
    public int MaxOverdueDays { get; set; }
    public IReadOnlyList<OverdueDebtItemDto> Items { get; set; } =
        Array.Empty<OverdueDebtItemDto>();
}

public class OccupancyReportQueryDto
{
    public int Months { get; set; } = 12;
    public Guid? BuildingId { get; set; }
}

public class BuildingOccupancyItemDto
{
    public Guid BuildingId { get; set; }
    public string BuildingName { get; set; } = string.Empty;
    public int TotalRooms { get; set; }
    public int OccupiedRooms { get; set; }
    public int EmptyRooms { get; set; }
    public int DepositedRooms { get; set; }
    public int MaintenanceRooms { get; set; }
    public decimal OccupancyRatePercent { get; set; }
}

public class MonthlyOccupancyPointDto
{
    public string BillingMonth { get; set; } = string.Empty;
    public string MonthLabel { get; set; } = string.Empty;
    public int TotalRooms { get; set; }
    public int OccupiedRooms { get; set; }
    public decimal OccupancyRatePercent { get; set; }
}

public class OccupancyReportDto
{
    public int Months { get; set; }
    public Guid? BuildingId { get; set; }
    public string? BuildingName { get; set; }
    public int TotalRooms { get; set; }
    public int OccupiedRooms { get; set; }
    public int EmptyRooms { get; set; }
    public decimal CurrentOccupancyRatePercent { get; set; }
    public IReadOnlyList<BuildingOccupancyItemDto> Buildings { get; set; } =
        Array.Empty<BuildingOccupancyItemDto>();
    public IReadOnlyList<MonthlyOccupancyPointDto> MonthlySeries { get; set; } =
        Array.Empty<MonthlyOccupancyPointDto>();
}

public class ExportReportExcelQueryDto
{
    public string ReportType { get; set; } = "revenue";
    public int Months { get; set; } = 12;
    public Guid? BuildingId { get; set; }
}

public class ExportedExcelFileDto
{
    public string FileName { get; set; } = string.Empty;
    public string ContentType { get; set; } =
        "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet";
    public byte[] Content { get; set; } = Array.Empty<byte>();
}
