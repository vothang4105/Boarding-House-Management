using MBHMS.Application.Features.Reports.DTOs;

namespace MBHMS.Application.Features.Reports.Interfaces;

public interface IReportService
{
    Task<RevenueReportDto> GetRevenueReportAsync(
        RevenueReportQueryDto query,
        CancellationToken cancellationToken = default);
}
