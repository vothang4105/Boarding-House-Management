using MBHMS.Application.Features.Reports.DTOs;

namespace MBHMS.Application.Features.Reports.Interfaces;

public interface IReportService
{
    Task<RevenueReportDto> GetRevenueReportAsync(
        RevenueReportQueryDto query,
        CancellationToken cancellationToken = default);

    Task<OverdueDebtsReportDto> GetOverdueDebtsReportAsync(
        Guid? buildingId,
        CancellationToken cancellationToken = default);

    Task<OccupancyReportDto> GetOccupancyReportAsync(
        OccupancyReportQueryDto query,
        CancellationToken cancellationToken = default);

    Task<ExportedExcelFileDto> ExportReportExcelAsync(
        ExportReportExcelQueryDto query,
        CancellationToken cancellationToken = default);
}
