using MBHMS.Application.Common.Models;
using MBHMS.Application.Features.Contracts.DTOs;
using MBHMS.Application.Features.Contracts.Interfaces;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace MBHMS.WebApi.Controllers;

[Authorize]
public class ContractsController : BaseApiController
{
    private readonly IContractService _contractService;
    private readonly IContractExpiryReminderService _expiryReminderService;

    public ContractsController(
        IContractService contractService,
        IContractExpiryReminderService expiryReminderService)
    {
        _contractService = contractService;
        _expiryReminderService = expiryReminderService;
    }

    /// <summary>
    /// Lấy danh sách hợp đồng thuê phòng có lọc và phân trang (FR-08, FR-14, BR-14).
    /// Owner xem tất cả, Manager chỉ xem dãy được phân công, Tenant chỉ đọc hợp đồng của mình.
    /// </summary>
    [HttpGet]
    [ProducesResponseType(typeof(ApiResponse<PagedResponse<ContractListItemDto>>), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ApiResponse), StatusCodes.Status403Forbidden)]
    public async Task<IActionResult> GetContracts(
        [FromQuery] Guid? buildingId,
        [FromQuery] Guid? roomId,
        [FromQuery] string? status,
        [FromQuery] string? search,
        [FromQuery] int page = 1,
        [FromQuery] int pageSize = 20,
        CancellationToken cancellationToken = default)
    {
        var result = await _contractService.GetContractsAsync(
            new ContractListQueryDto
            {
                BuildingId = buildingId,
                RoomId = roomId,
                Status = status,
                Search = search,
                Page = page,
                PageSize = pageSize
            },
            cancellationToken);

        return Ok(ApiResponse<PagedResponse<ContractListItemDto>>.SuccessResult(
            result,
            "Lấy danh sách hợp đồng thuê phòng thành công."));
    }

    /// <summary>
    /// Lấy chi tiết hợp đồng thuê phòng kèm danh sách thành viên ở cùng (FR-08, FR-14, BR-14).
    /// </summary>
    [HttpGet("{id:guid}")]
    [ProducesResponseType(typeof(ApiResponse<ContractDetailDto>), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ApiResponse), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ApiResponse), StatusCodes.Status404NotFound)]
    public async Task<IActionResult> GetContractById(Guid id, CancellationToken cancellationToken)
    {
        var detail = await _contractService.GetContractByIdAsync(id, cancellationToken);
        return Ok(ApiResponse<ContractDetailDto>.SuccessResult(detail, "Lấy chi tiết hợp đồng thành công."));
    }

    /// <summary>
    /// Lập hợp đồng thuê phòng mới, kiểm tra sức chứa phòng và tự động chuyển trạng thái phòng Đang thuê (FR-08, FR-12, BR-10, BR-12).
    /// </summary>
    [HttpPost]
    [Authorize(Policy = "OwnerOrManager")]
    [ProducesResponseType(typeof(ApiResponse<ContractDetailDto>), StatusCodes.Status201Created)]
    [ProducesResponseType(typeof(ApiResponse), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ApiResponse), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ApiResponse), StatusCodes.Status404NotFound)]
    [ProducesResponseType(typeof(ApiResponse), StatusCodes.Status409Conflict)]
    public async Task<IActionResult> CreateContract(
        [FromBody] CreateContractRequestDto request,
        CancellationToken cancellationToken)
    {
        var created = await _contractService.CreateContractAsync(request, cancellationToken);
        var message = created.Status == "ACTIVE"
            ? $"Lập và kích hoạt hợp đồng {created.ContractCode} thành công. Phòng {created.Room.RoomNumber} đã chuyển sang Đang thuê."
            : $"Đã lưu bản nháp hợp đồng {created.ContractCode} thành công.";

        return CreatedAtAction(
            nameof(GetContractById),
            new { id = created.Id },
            ApiResponse<ContractDetailDto>.SuccessResult(created, message));
    }

    /// <summary>
    /// Kích hoạt hợp đồng đang ở trạng thái Bản nháp và tự động chuyển phòng sang Đang thuê (FR-12).
    /// </summary>
    [HttpPost("{id:guid}/activate")]
    [Authorize(Policy = "OwnerOrManager")]
    [ProducesResponseType(typeof(ApiResponse<ContractDetailDto>), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ApiResponse), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ApiResponse), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ApiResponse), StatusCodes.Status404NotFound)]
    [ProducesResponseType(typeof(ApiResponse), StatusCodes.Status409Conflict)]
    public async Task<IActionResult> ActivateContract(Guid id, CancellationToken cancellationToken)
    {
        var activated = await _contractService.ActivateContractAsync(id, cancellationToken);
        return Ok(ApiResponse<ContractDetailDto>.SuccessResult(
            activated,
            $"Đã kích hoạt hợp đồng {activated.ContractCode}. Phòng {activated.Room.RoomNumber} đã chuyển sang Đang thuê."));
    }

    /// <summary>
    /// Tải lên bản scan PDF hợp đồng đã ký (tối đa 10MB) vào Private Bucket private-documents (FR-09, NFR-06, NFR-11).
    /// </summary>
    [HttpPost("{id:guid}/upload-pdf")]
    [Authorize(Policy = "OwnerOrManager")]
    [RequestSizeLimit(12_000_000)]
    [Consumes("multipart/form-data")]
    [ProducesResponseType(typeof(ApiResponse<ContractPdfStatusDto>), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ApiResponse), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ApiResponse), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ApiResponse), StatusCodes.Status404NotFound)]
    public async Task<IActionResult> UploadContractPdf(
        Guid id,
        [FromForm] UploadContractPdfFormRequest request,
        CancellationToken cancellationToken)
    {
        var file = request.File;
        await using var stream = file?.OpenReadStream();
        var uploadItem = file is not null && stream is not null
            ? new ContractPdfUploadItem
            {
                FileName = file.FileName,
                ContentType = file.ContentType,
                Length = file.Length,
                Content = stream
            }
            : new ContractPdfUploadItem();

        var result = await _contractService.UploadContractPdfAsync(id, uploadItem, cancellationToken);
        return Ok(ApiResponse<ContractPdfStatusDto>.SuccessResult(
            result,
            $"Đã tải lên bản PDF hợp đồng {result.ContractCode} thành công."));
    }

    /// <summary>
    /// Lấy Signed URL thời hạn ngắn (15 phút) để xem trực tiếp bản PDF hợp đồng đã ký (FR-09, FR-14, NFR-06, NOTE-06).
    /// </summary>
    [HttpGet("{id:guid}/pdf-url")]
    [ProducesResponseType(typeof(ApiResponse<ContractPdfSignedUrlDto>), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ApiResponse), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ApiResponse), StatusCodes.Status404NotFound)]
    public async Task<IActionResult> GetContractPdfUrl(Guid id, CancellationToken cancellationToken)
    {
        var result = await _contractService.GetContractPdfSignedUrlAsync(id, cancellationToken);
        return Ok(ApiResponse<ContractPdfSignedUrlDto>.SuccessResult(
            result,
            "Tạo liên kết bảo mật xem bản PDF hợp đồng thành công."));
    }

    /// <summary>
    /// Gia hạn hợp đồng nối tiếp giữ nguyên lịch sử liên kết PreviousContractId và sao chép thành viên (FR-10, BR-14, NFR-11).
    /// </summary>
    [HttpPost("{id:guid}/renew")]
    [Authorize(Policy = "OwnerOrManager")]
    [ProducesResponseType(typeof(ApiResponse<ContractDetailDto>), StatusCodes.Status201Created)]
    [ProducesResponseType(typeof(ApiResponse), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ApiResponse), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ApiResponse), StatusCodes.Status404NotFound)]
    [ProducesResponseType(typeof(ApiResponse), StatusCodes.Status409Conflict)]
    public async Task<IActionResult> RenewContract(
        Guid id,
        [FromBody] RenewContractRequestDto request,
        CancellationToken cancellationToken)
    {
        var renewed = await _contractService.RenewContractAsync(id, request, cancellationToken);
        return CreatedAtAction(
            nameof(GetContractById),
            new { id = renewed.Id },
            ApiResponse<ContractDetailDto>.SuccessResult(
                renewed,
                $"Gia hạn hợp đồng thành công. Mã hợp đồng kỳ mới: {renewed.ContractCode}."));
    }

    /// <summary>
    /// Chấm dứt hợp đồng trước hạn, tự động quyết toán tiền cọc theo quy tắc 30 ngày và cập nhật trạng thái phòng (FR-11, BR-11, BR-14, NFR-11).
    /// </summary>
    [HttpPost("{id:guid}/terminate")]
    [Authorize(Policy = "OwnerOrManager")]
    [ProducesResponseType(typeof(ApiResponse<TerminateContractResponseDto>), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ApiResponse), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ApiResponse), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ApiResponse), StatusCodes.Status404NotFound)]
    public async Task<IActionResult> TerminateContract(
        Guid id,
        [FromBody] TerminateContractRequestDto request,
        CancellationToken cancellationToken)
    {
        var result = await _contractService.TerminateContractAsync(id, request, cancellationToken);
        var message = result.PenaltyApplied
            ? $"Đã chấm dứt hợp đồng {result.ContractCode}. Khấu trừ 50% tiền cọc ({result.ForfeitedAmount:N0} VNĐ), hoàn trả {result.RefundedDepositAmount:N0} VNĐ."
            : $"Đã chấm dứt hợp đồng {result.ContractCode}. Hoàn đủ 100% tiền cọc ({result.RefundedDepositAmount:N0} VNĐ).";

        return Ok(ApiResponse<TerminateContractResponseDto>.SuccessResult(result, message));
    }

    /// <summary>
    /// Lấy danh sách hợp đồng đang hiệu lực sắp hết hạn trong vòng N ngày (mặc định 30 ngày) phục vụ hiển thị nhắc nhở trực tiếp trên màn hình (FR-13, NOTE-05, BR-14).
    /// </summary>
    [HttpGet("expiring-soon")]
    [ProducesResponseType(typeof(ApiResponse<IReadOnlyList<ExpiringContractSummaryDto>>), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ApiResponse), StatusCodes.Status403Forbidden)]
    public async Task<IActionResult> GetExpiringSoonContracts(
        [FromQuery] int withinDays = 30,
        CancellationToken cancellationToken = default)
    {
        var items = await _expiryReminderService.GetExpiringContractsAsync(withinDays, cancellationToken);
        return Ok(ApiResponse<IReadOnlyList<ExpiringContractSummaryDto>>.SuccessResult(
            items,
            "Lấy danh sách hợp đồng sắp hết hạn thành công."));
    }

    /// <summary>
    /// Kích hoạt kiểm tra và gửi nhắc nhở hợp đồng sắp hết hạn trước 30 ngày ngay lập tức (dành cho Owner kiểm thử/vận hành, FR-13).
    /// </summary>
    [HttpPost("run-expiry-reminders")]
    [Authorize(Policy = "OwnerOnly")]
    [ProducesResponseType(typeof(ApiResponse<ContractExpiryReminderRunResultDto>), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ApiResponse), StatusCodes.Status403Forbidden)]
    public async Task<IActionResult> RunExpiryReminders(CancellationToken cancellationToken = default)
    {
        var result = await _expiryReminderService.ProcessExpiringContractsAsync(cancellationToken);
        var message = result.ScannedContracts == 0
            ? "Không có hợp đồng nào sắp hết hạn trong vòng 30 ngày tới."
            : $"Đã quét {result.ScannedContracts} hợp đồng sắp hết hạn: tạo {result.NotificationsCreated} thông báo, gửi {result.EmailsSent} email.";

        return Ok(ApiResponse<ContractExpiryReminderRunResultDto>.SuccessResult(result, message));
    }
}

public sealed class UploadContractPdfFormRequest
{
    public IFormFile? File { get; set; }
}
