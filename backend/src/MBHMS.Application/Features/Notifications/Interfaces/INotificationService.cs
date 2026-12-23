using MBHMS.Application.Features.Notifications.DTOs;

namespace MBHMS.Application.Features.Notifications.Interfaces;

public interface INotificationService
{
    Task<NotificationInboxDto> GetMyNotificationsAsync(
        NotificationListQueryDto query,
        CancellationToken cancellationToken = default);

    Task<MarkNotificationsReadResultDto> MarkAsReadAsync(
        Guid notificationId,
        CancellationToken cancellationToken = default);

    Task<MarkNotificationsReadResultDto> MarkAllAsReadAsync(
        CancellationToken cancellationToken = default);

    Task<BroadcastNotificationResultDto> BroadcastToBuildingAsync(
        BroadcastBuildingNotificationRequestDto request,
        CancellationToken cancellationToken = default);
}
