using MBHMS.Application.Features.Dashboard.DTOs;

namespace MBHMS.Application.Features.Dashboard.Interfaces;

public interface IDashboardService
{
    Task<DashboardSummaryDto> GetSummaryAsync(
        DashboardSummaryQueryDto query,
        CancellationToken cancellationToken = default);
}
