using MBHMS.Application.Common.Models;
using MBHMS.Application.Features.Notifications.DTOs;
using MBHMS.Application.Features.Notifications.Interfaces;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace MBHMS.WebApi.Controllers;

[Authorize]
[Route("api/notifications")]
public class NotificationsController : BaseApiController
{
    private readonly INotificationService _notificationService;

    public NotificationsController(INotificationService notificationService)
    {
        _notificationService = notificationService;
    }

    /// <summary>
    /// Lấy danh sách thông báo In-app và số lượng chưa đọc của người dùng hiện tại (FR-36).
    /// </summary>
    [HttpGet]
    [ProducesResponseType(typeof(ApiResponse<NotificationInboxDto>), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ApiResponse), StatusCodes.Status400BadRequest)]
    public async Task<IActionResult> GetMyNotifications(
        [FromQuery] bool unreadOnly = false,
        [FromQuery] string? type = null,
        [FromQuery] int page = 1,
        [FromQuery] int pageSize = 20,
        CancellationToken cancellationToken = default)
    {
        var result = await _notificationService.GetMyNotificationsAsync(
            new NotificationListQueryDto
            {
                UnreadOnly = unreadOnly,
                Type = type,
                Page = page,
                PageSize = pageSize
            },
            cancellationToken);

        return Ok(ApiResponse<NotificationInboxDto>.SuccessResult(
            result,
            "Lấy danh sách thông báo thành công."));
    }

    /// <summary>
    /// Đánh dấu một thông báo là đã đọc (Idempotent, FR-36).
    /// </summary>
    [HttpPatch("{id:guid}/read")]
    [ProducesResponseType(typeof(ApiResponse<MarkNotificationsReadResultDto>), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ApiResponse), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ApiResponse), StatusCodes.Status404NotFound)]
    public async Task<IActionResult> MarkAsRead(Guid id, CancellationToken cancellationToken = default)
    {
        var result = await _notificationService.MarkAsReadAsync(id, cancellationToken);
        return Ok(ApiResponse<MarkNotificationsReadResultDto>.SuccessResult(
            result,
            "Đã đánh dấu thông báo là đã đọc."));
    }

    /// <summary>
    /// Đánh dấu toàn bộ thông báo chưa đọc của người dùng hiện tại là đã đọc (FR-36).
    /// </summary>
    [HttpPatch("read-all")]
    [ProducesResponseType(typeof(ApiResponse<MarkNotificationsReadResultDto>), StatusCodes.Status200OK)]
    public async Task<IActionResult> MarkAllAsRead(CancellationToken cancellationToken = default)
    {
        var result = await _notificationService.MarkAllAsReadAsync(cancellationToken);
        return Ok(ApiResponse<MarkNotificationsReadResultDto>.SuccessResult(
            result,
            "Đã đánh dấu tất cả thông báo là đã đọc."));
    }

    /// <summary>
    /// Chủ trọ gửi thông báo chung In-app và Email tới toàn bộ khách đang thuê trong một dãy trọ (FR-38).
    /// </summary>
    [HttpPost("broadcast")]
    [Authorize(Policy = "OwnerOnly")]
    [ProducesResponseType(typeof(ApiResponse<BroadcastNotificationResultDto>), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ApiResponse), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ApiResponse), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ApiResponse), StatusCodes.Status404NotFound)]
    public async Task<IActionResult> BroadcastToBuilding(
        [FromBody] BroadcastBuildingNotificationRequestDto request,
        CancellationToken cancellationToken = default)
    {
        var result = await _notificationService.BroadcastToBuildingAsync(request, cancellationToken);
        return Ok(ApiResponse<BroadcastNotificationResultDto>.SuccessResult(
            result,
            $"Đã gửi thông báo chung tới {result.RecipientCount} khách thuê thuộc {result.BuildingName}."));
    }
}
