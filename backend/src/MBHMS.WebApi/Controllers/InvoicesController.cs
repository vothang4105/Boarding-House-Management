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
    private readonly IInvoiceOverdueService _invoiceOverdueService;
    private readonly IInvoicePdfService _invoicePdfService;

    public InvoicesController(
        IInvoiceService invoiceService,
        IInvoiceOverdueService invoiceOverdueService,
        IInvoicePdfService invoicePdfService)
    {
        _invoiceService = invoiceService;
        _invoiceOverdueService = invoiceOverdueService;
        _invoicePdfService = invoicePdfService;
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

    /// <summary>
    /// Thêm khoản phụ thu hoặc giảm trừ trên hóa đơn nháp DRAFT (FR-23, BR-14, NFR-11).
    /// </summary>
    [HttpPost("{id:guid}/extra-fees")]
    [Authorize(Policy = "OwnerOrManager")]
    [ProducesResponseType(typeof(ApiResponse<InvoiceExtraFeesMutationResponseDto>), StatusCodes.Status201Created)]
    [ProducesResponseType(typeof(ApiResponse), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ApiResponse), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ApiResponse), StatusCodes.Status404NotFound)]
    public async Task<IActionResult> AddExtraFee(
        Guid id,
        [FromBody] UpsertInvoiceExtraFeeRequestDto request,
        CancellationToken cancellationToken = default)
    {
        var result = await _invoiceService.AddExtraFeeAsync(id, request, cancellationToken);
        return StatusCode(
            StatusCodes.Status201Created,
            ApiResponse<InvoiceExtraFeesMutationResponseDto>.SuccessResult(
                result,
                "Thêm khoản phụ thu vào hóa đơn thành công."));
    }

    /// <summary>
    /// Cập nhật khoản phụ thu hoặc giảm trừ trên hóa đơn nháp DRAFT (FR-23, BR-14, NFR-11).
    /// </summary>
    [HttpPut("{id:guid}/extra-fees/{feeId:guid}")]
    [Authorize(Policy = "OwnerOrManager")]
    [ProducesResponseType(typeof(ApiResponse<InvoiceExtraFeesMutationResponseDto>), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ApiResponse), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ApiResponse), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ApiResponse), StatusCodes.Status404NotFound)]
    public async Task<IActionResult> UpdateExtraFee(
        Guid id,
        Guid feeId,
        [FromBody] UpsertInvoiceExtraFeeRequestDto request,
        CancellationToken cancellationToken = default)
    {
        var result = await _invoiceService.UpdateExtraFeeAsync(id, feeId, request, cancellationToken);
        return Ok(ApiResponse<InvoiceExtraFeesMutationResponseDto>.SuccessResult(
            result,
            "Cập nhật khoản phụ thu thành công."));
    }

    /// <summary>
    /// Xóa khoản phụ thu hoặc giảm trừ trên hóa đơn nháp DRAFT (FR-23, BR-14, NFR-11).
    /// </summary>
    [HttpDelete("{id:guid}/extra-fees/{feeId:guid}")]
    [Authorize(Policy = "OwnerOrManager")]
    [ProducesResponseType(typeof(ApiResponse<InvoiceExtraFeesMutationResponseDto>), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ApiResponse), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ApiResponse), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ApiResponse), StatusCodes.Status404NotFound)]
    public async Task<IActionResult> DeleteExtraFee(
        Guid id,
        Guid feeId,
        CancellationToken cancellationToken = default)
    {
        var result = await _invoiceService.DeleteExtraFeeAsync(id, feeId, cancellationToken);
        return Ok(ApiResponse<InvoiceExtraFeesMutationResponseDto>.SuccessResult(
            result,
            "Xóa khoản phụ thu thành công."));
    }

    /// <summary>
    /// Phát hành một hóa đơn nháp (DRAFT -> SENT), tạo thông báo In-app và gửi Email HTML (FR-24, FR-37, BR-14).
    /// </summary>
    [HttpPost("{id:guid}/send")]
    [Authorize(Policy = "OwnerOrManager")]
    [ProducesResponseType(typeof(ApiResponse<SendInvoiceResponseDto>), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ApiResponse), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ApiResponse), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ApiResponse), StatusCodes.Status404NotFound)]
    public async Task<IActionResult> SendInvoice(
        Guid id,
        CancellationToken cancellationToken = default)
    {
        var result = await _invoiceService.SendInvoiceAsync(id, cancellationToken);
        var message = result.EmailSent
            ? $"Đã phát hành hóa đơn {result.InvoiceCode} và gửi email tới khách thuê."
            : $"Đã phát hành hóa đơn {result.InvoiceCode}. {result.EmailWarning}".Trim();

        return Ok(ApiResponse<SendInvoiceResponseDto>.SuccessResult(result, message));
    }

    /// <summary>
    /// Phát hành hàng loạt toàn bộ hóa đơn nháp trong kỳ theo phạm vi dãy (FR-24, FR-37, BR-14).
    /// </summary>
    [HttpPost("send-batch")]
    [Authorize(Policy = "OwnerOrManager")]
    [ProducesResponseType(typeof(ApiResponse<SendInvoicesBatchResponseDto>), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ApiResponse), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ApiResponse), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ApiResponse), StatusCodes.Status404NotFound)]
    public async Task<IActionResult> SendInvoicesBatch(
        [FromBody] SendInvoicesBatchRequestDto request,
        CancellationToken cancellationToken = default)
    {
        var result = await _invoiceService.SendInvoicesBatchAsync(request, cancellationToken);
        var message = result.SentCount > 0
            ? $"Đã phát hành {result.SentCount} hóa đơn kỳ {result.BillingMonth} ({result.EmailsSent} email đã gửi)."
            : $"Không có hóa đơn nháp nào cần phát hành trong kỳ {result.BillingMonth}.";

        return Ok(ApiResponse<SendInvoicesBatchResponseDto>.SuccessResult(result, message));
    }

    /// <summary>
    /// Lấy thông tin và URL ảnh mã QR động SePay VietQR cho hóa đơn (FR-25, CR-01, BR-14).
    /// </summary>
    [HttpGet("{id:guid}/qr")]
    [ProducesResponseType(typeof(ApiResponse<InvoiceQrPaymentDto>), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ApiResponse), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ApiResponse), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ApiResponse), StatusCodes.Status404NotFound)]
    public async Task<IActionResult> GetInvoiceQr(
        Guid id,
        CancellationToken cancellationToken = default)
    {
        var qr = await _invoiceService.GetInvoiceQrAsync(id, cancellationToken);
        return Ok(ApiResponse<InvoiceQrPaymentDto>.SuccessResult(
            qr,
            "Lấy mã thanh toán VietQR thành công."));
    }

    /// <summary>
    /// Xác nhận thu tiền mặt trực tiếp cho hóa đơn SENT hoặc OVERDUE (FR-25, BR-14, NFR-11).
    /// </summary>
    [HttpPost("{id:guid}/mark-cash-paid")]
    [Authorize(Policy = "OwnerOrManager")]
    [ProducesResponseType(typeof(ApiResponse<MarkCashPaidResponseDto>), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ApiResponse), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ApiResponse), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ApiResponse), StatusCodes.Status404NotFound)]
    public async Task<IActionResult> MarkCashPaid(
        Guid id,
        [FromBody] MarkCashPaidRequestDto? request,
        CancellationToken cancellationToken = default)
    {
        var result = await _invoiceService.MarkCashPaidAsync(
            id,
            request ?? new MarkCashPaidRequestDto(),
            cancellationToken);

        return Ok(ApiResponse<MarkCashPaidResponseDto>.SuccessResult(
            result,
            $"Đã xác nhận thu tiền mặt cho hóa đơn {result.InvoiceCode}."));
    }

    /// <summary>
    /// Lấy danh sách hóa đơn quá hạn sắp xếp theo số ngày trễ giảm dần theo phạm vi vai trò (FR-27, FR-28, BR-14, NOTE-05).
    /// </summary>
    [HttpGet("overdue")]
    [ProducesResponseType(typeof(ApiResponse<IReadOnlyList<OverdueInvoiceSummaryDto>>), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ApiResponse), StatusCodes.Status403Forbidden)]
    public async Task<IActionResult> GetOverdueInvoices(
        [FromQuery] Guid? buildingId,
        CancellationToken cancellationToken = default)
    {
        var items = await _invoiceOverdueService.GetOverdueInvoicesAsync(buildingId, cancellationToken);
        return Ok(ApiResponse<IReadOnlyList<OverdueInvoiceSummaryDto>>.SuccessResult(
            items,
            "Lấy danh sách hóa đơn quá hạn thành công."));
    }

    /// <summary>
    /// Chủ nhà kích hoạt quét chuyển quá hạn hóa đơn (SENT -> OVERDUE) và gửi nhắc nợ mốc >= 3 ngày ngay lập tức (FR-28, FR-37, BR-08).
    /// </summary>
    [HttpPost("run-overdue-check")]
    [Authorize(Policy = "OwnerOnly")]
    [ProducesResponseType(typeof(ApiResponse<ProcessOverdueInvoicesResultDto>), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ApiResponse), StatusCodes.Status403Forbidden)]
    public async Task<IActionResult> RunOverdueCheck(CancellationToken cancellationToken = default)
    {
        var result = await _invoiceOverdueService.ProcessOverdueInvoicesAsync(cancellationToken);
        var message = result.TransitionedToOverdueCount > 0 || result.Overdue3DayRemindersSentCount > 0
            ? $"Đã chuyển {result.TransitionedToOverdueCount} hóa đơn sang quá hạn và gửi {result.Overdue3DayRemindersSentCount} nhắc nợ."
            : "Không có hóa đơn mới nào cần chuyển quá hạn hoặc nhắc nợ.";

        return Ok(ApiResponse<ProcessOverdueInvoicesResultDto>.SuccessResult(result, message));
    }

    /// <summary>
    /// Xuất và hiển thị trực tiếp tệp PDF hóa đơn chuẩn A4 định dạng VNĐ (FR-29, NOTE-06, NFR-12, BR-14).
    /// </summary>
    [HttpGet("{id:guid}/pdf")]
    [ProducesResponseType(typeof(FileContentResult), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ApiResponse), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ApiResponse), StatusCodes.Status404NotFound)]
    public async Task<IActionResult> GetInvoicePdf(
        Guid id,
        CancellationToken cancellationToken = default)
    {
        var pdf = await _invoicePdfService.GenerateInvoicePdfAsync(id, cancellationToken);
        Response.Headers.ContentDisposition = $"inline; filename=\"{pdf.FileName}\"";
        return File(pdf.Content, pdf.ContentType);
    }
}
