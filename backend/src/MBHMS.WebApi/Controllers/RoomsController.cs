using MBHMS.Application.Common.Models;
using MBHMS.Application.Features.Rooms.DTOs;
using MBHMS.Application.Features.Rooms.Interfaces;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace MBHMS.WebApi.Controllers;

public class RoomsController : BaseApiController
{
    private readonly IRoomService _roomService;

    public RoomsController(IRoomService roomService)
    {
        _roomService = roomService;
    }

    /// <summary>
    /// Lấy danh sách Phòng trọ có lọc & phân trang (FR-02, FR-03, FR-04, BR-14).
    /// </summary>
    [HttpGet]
    [Authorize(Policy = "OwnerOrManager")]
    [ProducesResponseType(typeof(ApiResponse<PagedResponse<RoomDto>>), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ApiResponse), StatusCodes.Status403Forbidden)]
    public async Task<IActionResult> GetRooms(
        [FromQuery] Guid? buildingId,
        [FromQuery] string? roomType,
        [FromQuery] string? status,
        [FromQuery] string? search,
        [FromQuery] int page = 1,
        [FromQuery] int pageSize = 20,
        CancellationToken cancellationToken = default)
    {
        var result = await _roomService.GetRoomsAsync(
            new RoomFilterQueryDto
            {
                BuildingId = buildingId,
                RoomType = roomType,
                Status = status,
                Search = search,
                Page = page,
                PageSize = pageSize
            },
            cancellationToken);

        return Ok(ApiResponse<PagedResponse<RoomDto>>.SuccessResult(
            result,
            "Lấy danh sách phòng trọ thành công."));
    }

    /// <summary>
    /// Lấy sơ đồ phòng dạng Grid 4 màu trạng thái tối ưu hiệu năng (FR-05, NFR-01, BR-14).
    /// </summary>
    [HttpGet("grid")]
    [Authorize(Policy = "OwnerOrManager")]
    [ProducesResponseType(typeof(ApiResponse<RoomGridResponseDto>), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ApiResponse), StatusCodes.Status403Forbidden)]
    public async Task<IActionResult> GetRoomGrid(
        [FromQuery] Guid? buildingId,
        [FromQuery] string? status,
        [FromQuery] string? search,
        CancellationToken cancellationToken = default)
    {
        var grid = await _roomService.GetRoomGridAsync(
            new RoomGridQueryDto
            {
                BuildingId = buildingId,
                Status = status,
                Search = search
            },
            cancellationToken);

        return Ok(ApiResponse<RoomGridResponseDto>.SuccessResult(grid, "Tải sơ đồ phòng trọ thành công."));
    }

    /// <summary>
    /// Xem trước mã phòng tự động kế tiếp theo dãy và số tầng (Ký tự dãy + tầng + 01..).
    /// </summary>
    [HttpGet("next-code")]
    [Authorize(Policy = "OwnerOrManager")]
    [ProducesResponseType(typeof(ApiResponse<NextRoomCodeDto>), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ApiResponse), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ApiResponse), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ApiResponse), StatusCodes.Status404NotFound)]
    public async Task<IActionResult> GetNextRoomCode(
        [FromQuery] Guid buildingId,
        [FromQuery] int floor = 1,
        CancellationToken cancellationToken = default)
    {
        var result = await _roomService.GetNextRoomCodeAsync(buildingId, floor, cancellationToken);
        return Ok(ApiResponse<NextRoomCodeDto>.SuccessResult(result, "Lấy mã phòng dự kiến thành công."));
    }

    /// <summary>
    /// Lấy chi tiết một Phòng trọ kèm ảnh và tóm tắt hợp đồng hiện tại (FR-02, BR-14).
    /// </summary>
    [HttpGet("{id:guid}")]
    [Authorize(Policy = "OwnerOrManager")]
    [ProducesResponseType(typeof(ApiResponse<RoomDetailDto>), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ApiResponse), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ApiResponse), StatusCodes.Status404NotFound)]
    public async Task<IActionResult> GetRoomById(Guid id, CancellationToken cancellationToken)
    {
        var detail = await _roomService.GetRoomByIdAsync(id, cancellationToken);
        return Ok(ApiResponse<RoomDetailDto>.SuccessResult(detail, "Lấy chi tiết phòng thành công."));
    }

    /// <summary>
    /// Tạo Phòng trọ mới với ràng buộc loại phòng / sức chứa (BR-10) và phạm vi dãy (BR-14) (FR-02..FR-04).
    /// </summary>
    [HttpPost]
    [Authorize(Policy = "OwnerOrManager")]
    [ProducesResponseType(typeof(ApiResponse<RoomDetailDto>), StatusCodes.Status201Created)]
    [ProducesResponseType(typeof(ApiResponse), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ApiResponse), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ApiResponse), StatusCodes.Status409Conflict)]
    public async Task<IActionResult> CreateRoom(
        [FromBody] CreateRoomRequestDto request,
        CancellationToken cancellationToken)
    {
        var created = await _roomService.CreateRoomAsync(request, cancellationToken);
        return StatusCode(
            StatusCodes.Status201Created,
            ApiResponse<RoomDetailDto>.SuccessResult(created, "Tạo phòng trọ thành công."));
    }

    /// <summary>
    /// Cập nhật thông tin Phòng trọ (FR-02..FR-04, BR-10, BR-14).
    /// </summary>
    [HttpPut("{id:guid}")]
    [Authorize(Policy = "OwnerOrManager")]
    [ProducesResponseType(typeof(ApiResponse<RoomDetailDto>), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ApiResponse), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ApiResponse), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ApiResponse), StatusCodes.Status404NotFound)]
    [ProducesResponseType(typeof(ApiResponse), StatusCodes.Status409Conflict)]
    public async Task<IActionResult> UpdateRoom(
        Guid id,
        [FromBody] UpdateRoomRequestDto request,
        CancellationToken cancellationToken)
    {
        var updated = await _roomService.UpdateRoomAsync(id, request, cancellationToken);
        return Ok(ApiResponse<RoomDetailDto>.SuccessResult(updated, "Cập nhật phòng trọ thành công."));
    }

    /// <summary>
    /// Chuyển đổi nhanh trạng thái phòng hợp lệ (Trống / Đặt cọc / Đang sửa) (FR-04, BR-10).
    /// </summary>
    [HttpPatch("{id:guid}/status")]
    [Authorize(Policy = "OwnerOrManager")]
    [ProducesResponseType(typeof(ApiResponse<RoomDetailDto>), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ApiResponse), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ApiResponse), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ApiResponse), StatusCodes.Status404NotFound)]
    public async Task<IActionResult> UpdateRoomStatus(
        Guid id,
        [FromBody] UpdateRoomStatusRequestDto request,
        CancellationToken cancellationToken)
    {
        var updated = await _roomService.UpdateRoomStatusAsync(id, request, cancellationToken);
        return Ok(ApiResponse<RoomDetailDto>.SuccessResult(updated, "Cập nhật trạng thái phòng thành công."));
    }

    /// <summary>
    /// Tải ảnh phòng lên Supabase Storage (tối đa 5 ảnh/phòng, mỗi ảnh &lt;= 5MB, JPG/PNG/WEBP) (FR-06, BR-14).
    /// </summary>
    [HttpPost("{id:guid}/images")]
    [Authorize(Policy = "OwnerOrManager")]
    [RequestSizeLimit(30_000_000)]
    [Consumes("multipart/form-data")]
    [ProducesResponseType(typeof(ApiResponse<IReadOnlyList<RoomImageDto>>), StatusCodes.Status201Created)]
    [ProducesResponseType(typeof(ApiResponse), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ApiResponse), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ApiResponse), StatusCodes.Status404NotFound)]
    public async Task<IActionResult> UploadRoomImages(
        Guid id,
        [FromForm] UploadRoomImagesFormRequest request,
        CancellationToken cancellationToken)
    {
        var files = request.Files ?? [];
        var primaryIndex = request.PrimaryIndex;
        var items = new List<RoomImageUploadItem>(files.Count);
        var openedStreams = new List<Stream>(files.Count);

        try
        {
            foreach (var file in files)
            {
                var stream = file.OpenReadStream();
                openedStreams.Add(stream);
                items.Add(new RoomImageUploadItem
                {
                    FileName = file.FileName,
                    ContentType = file.ContentType,
                    Length = file.Length,
                    Content = stream
                });
            }

            var uploaded = await _roomService.UploadRoomImagesAsync(id, items, primaryIndex, cancellationToken);
            return StatusCode(
                StatusCodes.Status201Created,
                ApiResponse<IReadOnlyList<RoomImageDto>>.SuccessResult(
                    uploaded,
                    "Tải ảnh phòng lên thành công."));
        }
        finally
        {
            foreach (var stream in openedStreams)
            {
                await stream.DisposeAsync();
            }
        }
    }

    /// <summary>
    /// Đặt một ảnh làm ảnh đại diện chính của phòng (FR-06, BR-14).
    /// </summary>
    [HttpPatch("{id:guid}/images/{imageId:guid}/primary")]
    [Authorize(Policy = "OwnerOrManager")]
    [ProducesResponseType(typeof(ApiResponse<IReadOnlyList<RoomImageDto>>), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ApiResponse), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ApiResponse), StatusCodes.Status404NotFound)]
    public async Task<IActionResult> SetPrimaryRoomImage(
        Guid id,
        Guid imageId,
        CancellationToken cancellationToken)
    {
        var images = await _roomService.SetPrimaryRoomImageAsync(id, imageId, cancellationToken);
        return Ok(ApiResponse<IReadOnlyList<RoomImageDto>>.SuccessResult(
            images,
            "Đã cập nhật ảnh đại diện phòng."));
    }

    /// <summary>
    /// Xóa một ảnh phòng khỏi Supabase Storage và cơ sở dữ liệu (FR-06, BR-14).
    /// </summary>
    [HttpDelete("{id:guid}/images/{imageId:guid}")]
    [Authorize(Policy = "OwnerOrManager")]
    [ProducesResponseType(typeof(ApiResponse<IReadOnlyList<RoomImageDto>>), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ApiResponse), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ApiResponse), StatusCodes.Status404NotFound)]
    public async Task<IActionResult> DeleteRoomImage(
        Guid id,
        Guid imageId,
        CancellationToken cancellationToken)
    {
        var remaining = await _roomService.DeleteRoomImageAsync(id, imageId, cancellationToken);
        return Ok(ApiResponse<IReadOnlyList<RoomImageDto>>.SuccessResult(
            remaining,
            "Đã xóa ảnh phòng thành công."));
    }

    /// <summary>
    /// Xóa mềm Phòng trọ (chặn nếu phòng Đang thuê hoặc đang có Hợp đồng hiệu lực) (FR-02, BR-10).
    /// </summary>
    [HttpDelete("{id:guid}")]
    [Authorize(Policy = "OwnerOrManager")]
    [ProducesResponseType(typeof(ApiResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ApiResponse), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ApiResponse), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ApiResponse), StatusCodes.Status404NotFound)]
    public async Task<IActionResult> DeleteRoom(Guid id, CancellationToken cancellationToken)
    {
        await _roomService.DeleteRoomAsync(id, cancellationToken);
        return Ok(ApiResponse.SuccessResult("Xóa phòng trọ thành công."));
    }
}

public sealed class UploadRoomImagesFormRequest
{
    public List<IFormFile> Files { get; set; } = [];
    public int? PrimaryIndex { get; set; }
}
