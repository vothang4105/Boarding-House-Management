using MBHMS.Application.Common.Interfaces;
using MBHMS.Application.Common.Models;
using MBHMS.Application.Features.Users.DTOs;
using MBHMS.Application.Features.Users.Interfaces;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace MBHMS.WebApi.Controllers;

public class UsersController : BaseApiController
{
    private readonly IUserService _userService;
    private readonly ICurrentUserService _currentUserService;

    public UsersController(IUserService userService, ICurrentUserService currentUserService)
    {
        _userService = userService;
        _currentUserService = currentUserService;
    }

    /// <summary>
    /// Lấy danh sách Quản lý dãy kèm dãy trọ đang phụ trách (FR-47, BR-14). Chỉ Owner được phép gọi.
    /// </summary>
    [HttpGet("managers")]
    [Authorize(Policy = "OwnerOnly")]
    [ProducesResponseType(typeof(ApiResponse<ManagerListResponseDto>), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ApiResponse), StatusCodes.Status403Forbidden)]
    public async Task<IActionResult> GetManagers(CancellationToken cancellationToken)
    {
        var data = await _userService.GetManagersAsync(cancellationToken);
        return Ok(ApiResponse<ManagerListResponseDto>.SuccessResult(
            data,
            "Lấy danh sách tài khoản quản lý thành công."));
    }

    /// <summary>
    /// Tạo tài khoản Quản lý và phân công dãy trọ phụ trách trong cùng giao dịch (FR-47, BR-14).
    /// </summary>
    [HttpPost("managers")]
    [Authorize(Policy = "OwnerOnly")]
    [ProducesResponseType(typeof(ApiResponse<ManagerDto>), StatusCodes.Status201Created)]
    [ProducesResponseType(typeof(ApiResponse), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ApiResponse), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ApiResponse), StatusCodes.Status409Conflict)]
    public async Task<IActionResult> CreateManager(
        [FromBody] CreateManagerRequestDto request,
        CancellationToken cancellationToken)
    {
        var ownerId = RequireCurrentUserId();
        var created = await _userService.CreateManagerAsync(ownerId, request, cancellationToken);

        return StatusCode(
            StatusCodes.Status201Created,
            ApiResponse<ManagerDto>.SuccessResult(created, "Tạo tài khoản quản lý và phân công dãy thành công."));
    }

    /// <summary>
    /// Cập nhật thông tin tài khoản Quản lý và danh sách dãy phụ trách (FR-47, BR-14).
    /// </summary>
    [HttpPut("managers/{id:guid}")]
    [Authorize(Policy = "OwnerOnly")]
    [ProducesResponseType(typeof(ApiResponse<ManagerDto>), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ApiResponse), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ApiResponse), StatusCodes.Status404NotFound)]
    public async Task<IActionResult> UpdateManager(
        Guid id,
        [FromBody] UpdateManagerRequestDto request,
        CancellationToken cancellationToken)
    {
        var ownerId = RequireCurrentUserId();
        var updated = await _userService.UpdateManagerAsync(ownerId, id, request, cancellationToken);
        return Ok(ApiResponse<ManagerDto>.SuccessResult(updated, "Cập nhật tài khoản quản lý thành công."));
    }

    /// <summary>
    /// Điều chỉnh nhanh danh sách dãy trọ phụ trách của Quản lý (FR-47, BR-14).
    /// </summary>
    [HttpPatch("managers/{id:guid}/buildings")]
    [Authorize(Policy = "OwnerOnly")]
    [ProducesResponseType(typeof(ApiResponse<ManagerDto>), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ApiResponse), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ApiResponse), StatusCodes.Status404NotFound)]
    public async Task<IActionResult> UpdateManagerBuildings(
        Guid id,
        [FromBody] UpdateManagerBuildingsRequestDto request,
        CancellationToken cancellationToken)
    {
        var ownerId = RequireCurrentUserId();
        var updated = await _userService.UpdateManagerBuildingsAsync(ownerId, id, request, cancellationToken);
        return Ok(ApiResponse<ManagerDto>.SuccessResult(updated, "Cập nhật dãy trọ phụ trách thành công."));
    }

    /// <summary>
    /// Cấp tài khoản cho Khách thuê và gửi liên kết kích hoạt qua Email Resend (FR-44, BR-14).
    /// </summary>
    [HttpPost("tenants")]
    [Authorize(Policy = "OwnerOrManager")]
    [ProducesResponseType(typeof(ApiResponse<ProvisionTenantAccountResponseDto>), StatusCodes.Status201Created)]
    [ProducesResponseType(typeof(ApiResponse), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ApiResponse), StatusCodes.Status404NotFound)]
    [ProducesResponseType(typeof(ApiResponse), StatusCodes.Status409Conflict)]
    public async Task<IActionResult> ProvisionTenantAccount(
        [FromBody] ProvisionTenantAccountRequestDto request,
        CancellationToken cancellationToken)
    {
        var result = await _userService.ProvisionTenantAccountAsync(request, cancellationToken);
        return StatusCode(
            StatusCodes.Status201Created,
            ApiResponse<ProvisionTenantAccountResponseDto>.SuccessResult(
                result,
                "Đã tạo tài khoản khách thuê và gửi email kích hoạt thành công."));
    }

    /// <summary>
    /// Lấy thông tin hồ sơ cá nhân của người dùng đang đăng nhập (FR-48).
    /// </summary>
    [HttpGet("me")]
    [Authorize]
    [ProducesResponseType(typeof(ApiResponse<UserProfileDto>), StatusCodes.Status200OK)]
    public async Task<IActionResult> GetMyProfile(CancellationToken cancellationToken)
    {
        var userId = RequireCurrentUserId();
        var profile = await _userService.GetProfileAsync(userId, cancellationToken);
        return Ok(ApiResponse<UserProfileDto>.SuccessResult(profile, "Lấy hồ sơ cá nhân thành công."));
    }

    /// <summary>
    /// Tự cập nhật họ tên và số điện thoại cá nhân (FR-48).
    /// </summary>
    [HttpPut("me")]
    [Authorize]
    [ProducesResponseType(typeof(ApiResponse<UserProfileDto>), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ApiResponse), StatusCodes.Status400BadRequest)]
    public async Task<IActionResult> UpdateMyProfile(
        [FromBody] UpdateProfileRequestDto request,
        CancellationToken cancellationToken)
    {
        var userId = RequireCurrentUserId();
        var updated = await _userService.UpdateProfileAsync(userId, request, cancellationToken);
        return Ok(ApiResponse<UserProfileDto>.SuccessResult(updated, "Cập nhật thông tin cá nhân thành công."));
    }

    /// <summary>
    /// Đổi mật khẩu cá nhân (bắt buộc xác thực mật khẩu cũ bằng BCrypt.Verify) (FR-48, NOTE-04).
    /// </summary>
    [HttpPut("me/password")]
    [Authorize]
    [ProducesResponseType(typeof(ApiResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ApiResponse), StatusCodes.Status400BadRequest)]
    public async Task<IActionResult> ChangeMyPassword(
        [FromBody] ChangePasswordRequestDto request,
        CancellationToken cancellationToken)
    {
        var userId = RequireCurrentUserId();
        await _userService.ChangePasswordAsync(userId, request, cancellationToken);
        return Ok(ApiResponse.SuccessResult("Đổi mật khẩu thành công."));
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
