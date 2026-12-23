using MBHMS.Application.Common.Models;
using MBHMS.Application.Features.Dashboard.DTOs;
using MBHMS.Application.Features.Dashboard.Interfaces;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace MBHMS.WebApi.Controllers;

[Authorize(Policy = "OwnerOnly")]
[Route("api/dashboard")]
public class DashboardController : BaseApiController
{
    private readonly IDashboardService _dashboardService;

    public DashboardController(IDashboardService dashboardService)
    {
        _dashboardService = dashboardService;
    }

    /// <summary>
    /// Tổng hợp 4 chỉ số KPI chính, việc cần xử lý ngay và hiệu suất từng dãy trong 1 request (FR-39, NFR-01).
    /// </summary>
    [HttpGet("summary")]
    [ProducesResponseType(typeof(ApiResponse<DashboardSummaryDto>), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ApiResponse), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ApiResponse), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ApiResponse), StatusCodes.Status404NotFound)]
    public async Task<IActionResult> GetSummary(
        [FromQuery] Guid? buildingId = null,
        [FromQuery] string? billingMonth = null,
        CancellationToken cancellationToken = default)
    {
        var summary = await _dashboardService.GetSummaryAsync(
            new DashboardSummaryQueryDto
            {
                BuildingId = buildingId,
                BillingMonth = billingMonth
            },
            cancellationToken);

        return Ok(ApiResponse<DashboardSummaryDto>.SuccessResult(
            summary,
            "Lấy dữ liệu tổng quan bảng điều khiển thành công."));
    }
}
