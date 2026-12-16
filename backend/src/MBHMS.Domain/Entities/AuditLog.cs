using MBHMS.Domain.Common;
using MBHMS.Domain.Enums;

namespace MBHMS.Domain.Entities;

public class AuditLog : BaseEntity
{
    public string EntityName { get; set; } = string.Empty;
    public Guid EntityId { get; set; }
    public AuditAction Action { get; set; } = AuditAction.Insert;
    public string? OldValues { get; set; }
    public string? NewValues { get; set; }
    public Guid? PerformedByUserId { get; set; }
    public DateTimeOffset Timestamp { get; set; }

    // Navigation Properties
    public User? PerformedByUser { get; set; }
}
