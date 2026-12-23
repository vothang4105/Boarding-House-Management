using MBHMS.Application.Common.Models;
using MBHMS.Application.Features.Reports.DTOs;
using MBHMS.Application.Features.Reports.Interfaces;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace MBHMS.WebApi.Controllers;

[Authorize]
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
    [Authorize(Policy = "OwnerOnly")]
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

    /// <summary>
    /// Báo cáo công nợ hóa đơn quá hạn kèm số ngày trễ sắp xếp giảm dần (FR-41, BR-14).
    /// </summary>
    [HttpGet("overdue-debts")]
    [Authorize(Policy = "OwnerOrManager")]
    [ProducesResponseType(typeof(ApiResponse<OverdueDebtsReportDto>), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ApiResponse), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ApiResponse), StatusCodes.Status404NotFound)]
    public async Task<IActionResult> GetOverdueDebtsReport(
        [FromQuery] Guid? buildingId = null,
        CancellationToken cancellationToken = default)
    {
        var report = await _reportService.GetOverdueDebtsReportAsync(buildingId, cancellationToken);
        return Ok(ApiResponse<OverdueDebtsReportDto>.SuccessResult(
            report,
            "Lấy báo cáo công nợ quá hạn thành công."));
    }

    /// <summary>
    /// Báo cáo tỷ lệ lấp đầy theo từng dãy và theo từng tháng gần nhất (FR-42).
    /// </summary>
    [HttpGet("occupancy")]
    [Authorize(Policy = "OwnerOnly")]
    [ProducesResponseType(typeof(ApiResponse<OccupancyReportDto>), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ApiResponse), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ApiResponse), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ApiResponse), StatusCodes.Status404NotFound)]
    public async Task<IActionResult> GetOccupancyReport(
        [FromQuery] int months = 12,
        [FromQuery] Guid? buildingId = null,
        CancellationToken cancellationToken = default)
    {
        var report = await _reportService.GetOccupancyReportAsync(
            new OccupancyReportQueryDto
            {
                Months = months,
                BuildingId = buildingId
            },
            cancellationToken);

        return Ok(ApiResponse<OccupancyReportDto>.SuccessResult(
            report,
            "Lấy báo cáo tỷ lệ lấp đầy thành công."));
    }

    /// <summary>
    /// Xuất báo cáo doanh thu, công nợ quá hạn hoặc tỷ lệ lấp đầy ra tệp Excel .xlsx (FR-43).
    /// </summary>
    [HttpGet("export-excel")]
    [Authorize(Policy = "OwnerOnly")]
    [ProducesResponseType(typeof(FileContentResult), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ApiResponse), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ApiResponse), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ApiResponse), StatusCodes.Status404NotFound)]
    public async Task<IActionResult> ExportReportExcel(
        [FromQuery] string reportType = "revenue",
        [FromQuery] int months = 12,
        [FromQuery] Guid? buildingId = null,
        CancellationToken cancellationToken = default)
    {
        var exported = await _reportService.ExportReportExcelAsync(
            new ExportReportExcelQueryDto
            {
                ReportType = reportType,
                Months = months,
                BuildingId = buildingId
            },
            cancellationToken);

        return File(exported.Content, exported.ContentType, exported.FileName);
    }
}
