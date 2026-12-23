using MBHMS.Application.Common.Models;

namespace MBHMS.Application.Features.Notifications.DTOs;

public class NotificationListQueryDto
{
    public bool UnreadOnly { get; set; }
    public string? Type { get; set; }
    public int Page { get; set; } = 1;
    public int PageSize { get; set; } = 20;
}

public class NotificationItemDto
{
    public Guid Id { get; set; }
    public string Title { get; set; } = string.Empty;
    public string Content { get; set; } = string.Empty;
    public string Type { get; set; } = string.Empty;
    public string TypeLabel { get; set; } = string.Empty;
    public bool IsRead { get; set; }
    public string TargetUrl { get; set; } = string.Empty;
    public DateTimeOffset CreatedAt { get; set; }
}

public class NotificationInboxDto
{
    public int UnreadCount { get; set; }
    public PagedResponse<NotificationItemDto> Page { get; set; } = new();
}

public class MarkNotificationsReadResultDto
{
    public int UnreadCount { get; set; }
    public int MarkedCount { get; set; }
}

public class BroadcastBuildingNotificationRequestDto
{
    public Guid BuildingId { get; set; }
    public string Title { get; set; } = string.Empty;
    public string Content { get; set; } = string.Empty;
    public bool SendEmail { get; set; } = true;
}

public class BroadcastNotificationResultDto
{
    public Guid BuildingId { get; set; }
    public string BuildingName { get; set; } = string.Empty;
    public string Title { get; set; } = string.Empty;
    public int RecipientCount { get; set; }
    public int InAppSentCount { get; set; }
    public int EmailSentCount { get; set; }
    public int EmailFailedCount { get; set; }
    public DateTimeOffset SentAt { get; set; }
}
