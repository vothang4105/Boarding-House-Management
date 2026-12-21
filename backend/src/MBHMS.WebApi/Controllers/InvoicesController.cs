using MBHMS.Application.Common.Models;
using MBHMS.Application.Features.Invoices.DTOs;
using MBHMS.Application.Features.Invoices.Interfaces;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace MBHMS.WebApi.Controllers;

[Authorize]
[Route("api/invoices")]
public class InvoicesController : BaseApiController
{
    private readonly IInvoiceService _invoiceService;

    public InvoicesController(IInvoiceService invoiceService)
    {
        _invoiceService = invoiceService;
    }

    /// <summary>
    /// Lấy danh sách hóa đơn phân trang kèm thống kê KPI theo phạm vi vai trò (FR-22, FR-27, BR-14).
    /// </summary>
    [HttpGet]
    [ProducesResponseType(typeof(ApiResponse<InvoiceListResponseDto>), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ApiResponse), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ApiResponse), StatusCodes.Status403Forbidden)]
    public async Task<IActionResult> GetInvoices(
        [FromQuery] string? billingMonth,
        [FromQuery] Guid? buildingId,
        [FromQuery] string? status,
        [FromQuery] string? search,
        [FromQuery] int page = 1,
        [FromQuery] int pageSize = 20,
        CancellationToken cancellationToken = default)
    {
        var result = await _invoiceService.GetInvoicesAsync(
            new InvoiceListFilterDto
            {
                BillingMonth = billingMonth,
                BuildingId = buildingId,
                Status = status,
                Search = search,
                Page = page,
                PageSize = pageSize
            },
            cancellationToken);

        return Ok(ApiResponse<InvoiceListResponseDto>.SuccessResult(
            result,
            "Lấy danh sách hóa đơn thành công."));
    }

    /// <summary>
    /// Xem chi tiết hóa đơn đầy đủ 7 khoản mục Snapshot bất biến (FR-22, FR-27, BR-14).
    /// </summary>
    [HttpGet("{id:guid}")]
    [ProducesResponseType(typeof(ApiResponse<InvoiceDetailDto>), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ApiResponse), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ApiResponse), StatusCodes.Status404NotFound)]
    public async Task<IActionResult> GetInvoiceById(Guid id, CancellationToken cancellationToken = default)
    {
        var detail = await _invoiceService.GetInvoiceByIdAsync(id, cancellationToken);
        return Ok(ApiResponse<InvoiceDetailDto>.SuccessResult(
            detail,
            "Lấy chi tiết hóa đơn thành công."));
    }

    /// <summary>
    /// Chủ nhà kích hoạt sinh hóa đơn hàng loạt cho kỳ tháng theo đơn giá dịch vụ hiện hành (FR-21, FR-22, BR-07, NFR-02).
    /// </summary>
    [HttpPost("generate-monthly")]
    [Authorize(Policy = "OwnerOnly")]
    [ProducesResponseType(typeof(ApiResponse<GenerateMonthlyInvoicesResultDto>), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ApiResponse), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ApiResponse), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ApiResponse), StatusCodes.Status404NotFound)]
    public async Task<IActionResult> GenerateMonthlyInvoices(
        [FromBody] GenerateMonthlyInvoicesRequestDto request,
        CancellationToken cancellationToken = default)
    {
        var result = await _invoiceService.GenerateMonthlyInvoicesAsync(
            request,
            isSystemCronjob: false,
            cancellationToken: cancellationToken);

        var message = result.GeneratedCount > 0
            ? $"Đã sinh thành công {result.GeneratedCount} hóa đơn kỳ {result.BillingMonth}."
            : $"Không có hóa đơn mới được tạo cho kỳ {result.BillingMonth} ({result.SkippedExistingCount} phòng đã có hóa đơn).";

        return Ok(ApiResponse<GenerateMonthlyInvoicesResultDto>.SuccessResult(result, message));
    }
}
