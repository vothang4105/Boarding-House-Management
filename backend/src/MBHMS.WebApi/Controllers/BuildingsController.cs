using MBHMS.Application.Common.Interfaces;
using MBHMS.Application.Common.Models;
using MBHMS.Application.Features.Buildings.DTOs;
using MBHMS.Application.Features.Buildings.Interfaces;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace MBHMS.WebApi.Controllers;

public class BuildingsController : BaseApiController
{
    private readonly IBuildingService _buildingService;
    private readonly ICurrentUserService _currentUserService;

    public BuildingsController(IBuildingService buildingService, ICurrentUserService currentUserService)
    {
        _buildingService = buildingService;
        _currentUserService = currentUserService;
    }

    /// <summary>
    /// Lấy danh sách Dãy trọ (Owner thấy toàn bộ; Manager tự động lọc theo dãy phụ trách BR-14) (FR-01).
    /// </summary>
    [HttpGet]
    [Authorize(Policy = "OwnerOrManager")]
    [ProducesResponseType(typeof(ApiResponse<IReadOnlyList<BuildingDto>>), StatusCodes.Status200OK)]
    public async Task<IActionResult> GetBuildings(CancellationToken cancellationToken)
    {
        var items = await _buildingService.GetBuildingsAsync(cancellationToken);
        return Ok(ApiResponse<IReadOnlyList<BuildingDto>>.SuccessResult(
            items,
            "Lấy danh sách dãy trọ thành công."));
    }

    /// <summary>
    /// Lấy thông tin chi tiết một Dãy trọ theo ID (FR-01, BR-14).
    /// </summary>
    [HttpGet("{id:guid}")]
    [Authorize(Policy = "OwnerOrManager")]
    [ProducesResponseType(typeof(ApiResponse<BuildingDto>), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ApiResponse), StatusCodes.Status404NotFound)]
    public async Task<IActionResult> GetBuildingById(Guid id, CancellationToken cancellationToken)
    {
        var item = await _buildingService.GetBuildingByIdAsync(id, cancellationToken);
        return Ok(ApiResponse<BuildingDto>.SuccessResult(item, "Lấy thông tin dãy trọ thành công."));
    }

    /// <summary>
    /// Tạo Dãy trọ mới (FR-01). Chỉ Owner được phép thao tác.
    /// </summary>
    [HttpPost]
    [Authorize(Policy = "OwnerOnly")]
    [ProducesResponseType(typeof(ApiResponse<BuildingDto>), StatusCodes.Status201Created)]
    [ProducesResponseType(typeof(ApiResponse), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ApiResponse), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ApiResponse), StatusCodes.Status409Conflict)]
    public async Task<IActionResult> CreateBuilding(
        [FromBody] CreateBuildingRequestDto request,
        CancellationToken cancellationToken)
    {
        var ownerId = RequireCurrentUserId();
        var created = await _buildingService.CreateBuildingAsync(ownerId, request, cancellationToken);
        return StatusCode(
            StatusCodes.Status201Created,
            ApiResponse<BuildingDto>.SuccessResult(created, "Tạo dãy trọ thành công."));
    }

    /// <summary>
    /// Cập nhật thông tin Dãy trọ (FR-01). Chỉ Owner được phép thao tác.
    /// </summary>
    [HttpPut("{id:guid}")]
    [Authorize(Policy = "OwnerOnly")]
    [ProducesResponseType(typeof(ApiResponse<BuildingDto>), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ApiResponse), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ApiResponse), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ApiResponse), StatusCodes.Status404NotFound)]
    public async Task<IActionResult> UpdateBuilding(
        Guid id,
        [FromBody] UpdateBuildingRequestDto request,
        CancellationToken cancellationToken)
    {
        var ownerId = RequireCurrentUserId();
        var updated = await _buildingService.UpdateBuildingAsync(ownerId, id, request, cancellationToken);
        return Ok(ApiResponse<BuildingDto>.SuccessResult(updated, "Cập nhật dãy trọ thành công."));
    }

    /// <summary>
    /// Xóa mềm Dãy trọ (chặn nếu đang có phòng Đang thuê hoặc Hợp đồng Active) (FR-01).
    /// </summary>
    [HttpDelete("{id:guid}")]
    [Authorize(Policy = "OwnerOnly")]
    [ProducesResponseType(typeof(ApiResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ApiResponse), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ApiResponse), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ApiResponse), StatusCodes.Status404NotFound)]
    public async Task<IActionResult> DeleteBuilding(Guid id, CancellationToken cancellationToken)
    {
        await _buildingService.DeleteBuildingAsync(id, cancellationToken);
        return Ok(ApiResponse.SuccessResult("Xóa dãy trọ thành công."));
    }

    private Guid RequireCurrentUserId()
    {
        if (!_currentUserService.UserId.HasValue)
        {
            throw new UnauthorizedAccessException("Yêu cầu xác thực tài khoản để thực hiện thao tác này.");
        }

        return _currentUserService.UserId.Value;
    }
}
