using MBHMS.Application.Common.Models;
using MBHMS.Application.Features.Reports.DTOs;
using MBHMS.Application.Features.Reports.Interfaces;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace MBHMS.WebApi.Controllers;

[Authorize(Policy = "OwnerOnly")]
[Route("api/reports")]
public class ReportsController : BaseApiController
{
    private readonly IReportService _reportService;

    public ReportsController(IReportService reportService)
    {
        _reportService = reportService;
    }

    /// <summary>
    /// Báo cáo doanh thu theo tháng trong 12 tháng gần nhất phục vụ biểu đồ cột Recharts (FR-40).
    /// </summary>
    [HttpGet("revenue")]
    [ProducesResponseType(typeof(ApiResponse<RevenueReportDto>), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ApiResponse), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ApiResponse), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ApiResponse), StatusCodes.Status404NotFound)]
    public async Task<IActionResult> GetRevenueReport(
        [FromQuery] int months = 12,
        [FromQuery] Guid? buildingId = null,
        CancellationToken cancellationToken = default)
    {
        var report = await _reportService.GetRevenueReportAsync(
            new RevenueReportQueryDto
            {
                Months = months,
                BuildingId = buildingId
            },
            cancellationToken);

        return Ok(ApiResponse<RevenueReportDto>.SuccessResult(
            report,
            "Lấy báo cáo doanh thu theo tháng thành công."));
    }
}
