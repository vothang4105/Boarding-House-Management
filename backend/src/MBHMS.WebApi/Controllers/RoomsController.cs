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
