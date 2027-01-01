using MBHMS.Application.Common.Models;
using MBHMS.Application.Features.ElectricityReadings.DTOs;
using MBHMS.Application.Features.ElectricityReadings.Interfaces;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace MBHMS.WebApi.Controllers;

[Authorize]
[Route("api/electricity-readings")]
public class ElectricityReadingsController : BaseApiController
{
    private readonly IElectricityReadingService _electricityReadingService;

    public ElectricityReadingsController(IElectricityReadingService electricityReadingService)
    {
        _electricityReadingService = electricityReadingService;
    }

    /// <summary>
    /// Lấy bảng ghi chỉ số điện theo dãy trọ và kỳ tháng (FR-15, FR-17, BR-14).
    /// </summary>
    [HttpGet]
    [Authorize(Policy = "OwnerOrManager")]
    [ProducesResponseType(typeof(ApiResponse<ElectricityBuildingSheetDto>), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ApiResponse), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ApiResponse), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ApiResponse), StatusCodes.Status404NotFound)]
    public async Task<IActionResult> GetBuildingReadings(
        [FromQuery] Guid? buildingId,
        [FromQuery] string? billingMonth,
        CancellationToken cancellationToken = default)
    {
        var sheet = await _electricityReadingService.GetBuildingReadingsAsync(
            new ElectricityReadingsQueryDto
            {
                BuildingId = buildingId,
                BillingMonth = billingMonth
            },
            cancellationToken);

        return Ok(ApiResponse<ElectricityBuildingSheetDto>.SuccessResult(
            sheet,
            "Lấy danh sách chỉ số điện theo dãy thành công."));
    }

    /// <summary>
    /// Ghi hoặc cập nhật chỉ số điện của phòng (JSON), tự tính kWh và cảnh báo vượt 200% TB 3 tháng (FR-15, FR-16, FR-17, BR-01).
    /// </summary>
    [HttpPost]
    [Authorize(Policy = "OwnerOrManager")]
    [ProducesResponseType(typeof(ApiResponse<UpsertElectricityReadingResponseDto>), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ApiResponse), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ApiResponse), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ApiResponse), StatusCodes.Status404NotFound)]
    public async Task<IActionResult> UpsertReading(
        [FromBody] UpsertElectricityReadingRequestDto request,
        CancellationToken cancellationToken = default)
    {
        var saved = await _electricityReadingService.UpsertReadingAsync(request, meterPhoto: null, cancellationToken);
        var message = saved.IsAbnormal && !string.IsNullOrWhiteSpace(saved.AbnormalWarningMessage)
            ? $"Đã lưu chỉ số điện phòng {saved.RoomNumber}. {saved.AbnormalWarningMessage}"
            : $"Đã lưu chỉ số điện phòng {saved.RoomNumber} ({saved.UsageKwh} kWh).";

        return Ok(ApiResponse<UpsertElectricityReadingResponseDto>.SuccessResult(saved, message));
    }

    /// <summary>
    /// Ghi hoặc cập nhật chỉ số điện kèm ảnh chụp công tơ (tối đa 5MB, FR-15, FR-16, FR-17, BR-01, NOTE-06).
    /// </summary>
    [HttpPost("with-photo")]
    [Authorize(Policy = "OwnerOrManager")]
    [RequestSizeLimit(7_000_000)]
    [Consumes("multipart/form-data")]
    [ProducesResponseType(typeof(ApiResponse<UpsertElectricityReadingResponseDto>), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ApiResponse), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ApiResponse), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ApiResponse), StatusCodes.Status404NotFound)]
    public async Task<IActionResult> UpsertReadingWithPhoto(
        [FromForm] UpsertElectricityReadingWithPhotoFormRequest request,
        CancellationToken cancellationToken = default)
    {
        var meterPhoto = request.MeterPhoto;
        await using var stream = meterPhoto?.OpenReadStream();
        MeterPhotoUploadItem? uploadItem = meterPhoto is not null && stream is not null && meterPhoto.Length > 0
            ? new MeterPhotoUploadItem
            {
                FileName = meterPhoto.FileName,
                ContentType = meterPhoto.ContentType,
                Length = meterPhoto.Length,
                Content = stream
            }
            : null;

        var saved = await _electricityReadingService.UpsertReadingAsync(
            new UpsertElectricityReadingRequestDto
            {
                RoomId = request.RoomId,
                BillingMonth = request.BillingMonth,
                NewIndex = request.NewIndex,
                OldIndexOverride = request.OldIndexOverride,
                ClientSyncId = request.ClientSyncId,
                RecordedAt = request.RecordedAt
            },
            uploadItem,
            cancellationToken);

        var message = saved.IsAbnormal && !string.IsNullOrWhiteSpace(saved.AbnormalWarningMessage)
            ? $"Đã lưu chỉ số điện phòng {saved.RoomNumber}. {saved.AbnormalWarningMessage}"
            : $"Đã lưu chỉ số điện phòng {saved.RoomNumber} ({saved.UsageKwh} kWh).";

        return Ok(ApiResponse<UpsertElectricityReadingResponseDto>.SuccessResult(saved, message));
    }

    /// <summary>
    /// Lấy Signed URL thời hạn 15 phút để xem trực tiếp ảnh công tơ điện (NFR-06, NOTE-06).
    /// </summary>
    [HttpGet("{id:guid}/photo-url")]
    [ProducesResponseType(typeof(ApiResponse<MeterPhotoSignedUrlDto>), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ApiResponse), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ApiResponse), StatusCodes.Status404NotFound)]
    public async Task<IActionResult> GetMeterPhotoUrl(Guid id, CancellationToken cancellationToken = default)
    {
        var result = await _electricityReadingService.GetMeterPhotoSignedUrlAsync(id, cancellationToken);
        return Ok(ApiResponse<MeterPhotoSignedUrlDto>.SuccessResult(
            result,
            "Tạo liên kết bảo mật xem ảnh công tơ điện thành công."));
    }

    /// <summary>
    /// Đồng bộ lô chỉ số điện ghi ngoại tuyến theo cơ chế chống trùng Idempotent qua ClientSyncId (FR-18, NFR-09, BR-14).
    /// </summary>
    [HttpPost("sync-batch")]
    [Authorize(Policy = "OwnerOrManager")]
    [ProducesResponseType(typeof(ApiResponse<SyncElectricityReadingsBatchResponseDto>), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ApiResponse), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ApiResponse), StatusCodes.Status403Forbidden)]
    public async Task<IActionResult> SyncBatch(
        [FromBody] SyncElectricityReadingsBatchRequestDto request,
        CancellationToken cancellationToken = default)
    {
        var result = await _electricityReadingService.SyncBatchAsync(request, cancellationToken);
        var message = result.FailedItems.Count > 0
            ? $"Đã đồng bộ {result.SyncedCount}/{result.TotalReceived} bản ghi chỉ số điện ({result.FailedItems.Count} bản ghi cần kiểm tra lại)."
            : $"Đã đồng bộ thành công {result.SyncedCount} bản ghi chỉ số điện.";

        return Ok(ApiResponse<SyncElectricityReadingsBatchResponseDto>.SuccessResult(result, message));
    }

    /// <summary>
    /// Lấy lịch sử tiêu thụ điện 12 tháng gần nhất của một phòng phục vụ biểu đồ đối chiếu (FR-20, BR-14).
    /// </summary>
    [HttpGet("/api/rooms/{id:guid}/electricity-history")]
    [ProducesResponseType(typeof(ApiResponse<RoomElectricityHistoryDto>), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ApiResponse), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ApiResponse), StatusCodes.Status404NotFound)]
    public async Task<IActionResult> GetRoomElectricityHistory(
        Guid id,
        [FromQuery] int months = 12,
        CancellationToken cancellationToken = default)
    {
        var history = await _electricityReadingService.GetRoomElectricityHistoryAsync(id, months, cancellationToken);
        return Ok(ApiResponse<RoomElectricityHistoryDto>.SuccessResult(
            history,
            "Lấy lịch sử tiêu thụ điện của phòng thành công."));
    }

    /// <summary>
    /// Xem trước bảng phân rã chi phí phòng và dịch vụ (Điện, Nước, Internet, Rác, Giữ xe) theo đơn giá hiện hành (FR-19, BR-01..BR-05).
    /// </summary>
    [HttpGet("rooms/{roomId:guid}/utility-preview")]
    [ProducesResponseType(typeof(ApiResponse<RoomUtilityPreviewDto>), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ApiResponse), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ApiResponse), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ApiResponse), StatusCodes.Status404NotFound)]
    public async Task<IActionResult> GetRoomUtilityPreview(
        Guid roomId,
        [FromQuery] string? billingMonth,
        CancellationToken cancellationToken = default)
    {
        var preview = await _electricityReadingService.GetRoomUtilityPreviewAsync(roomId, billingMonth, cancellationToken);
        return Ok(ApiResponse<RoomUtilityPreviewDto>.SuccessResult(
            preview,
            "Tính dự toán chi phí dịch vụ thành công."));
    }
}

public sealed class UpsertElectricityReadingWithPhotoFormRequest
{
    public Guid RoomId { get; set; }
    public string BillingMonth { get; set; } = string.Empty;
    public int NewIndex { get; set; }
    public int? OldIndexOverride { get; set; }
    public Guid? ClientSyncId { get; set; }
    public DateTimeOffset? RecordedAt { get; set; }
    public IFormFile? MeterPhoto { get; set; }
}
