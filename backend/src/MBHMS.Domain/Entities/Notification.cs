using MBHMS.Domain.Common;
using MBHMS.Domain.Enums;

namespace MBHMS.Domain.Entities;

public class Notification : BaseEntity
{
    public Guid UserId { get; set; }
    public string Title { get; set; } = string.Empty;
    public string Content { get; set; } = string.Empty;
    public NotificationType Type { get; set; } = NotificationType.System;
    public bool IsRead { get; set; }
    public DateTimeOffset CreatedAt { get; set; }

    // Navigation Properties
    public User User { get; set; } = null!;
}
