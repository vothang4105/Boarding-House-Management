using MBHMS.Domain.Common;
using MBHMS.Domain.Enums;

namespace MBHMS.Domain.Entities;

public class Ticket : BaseEntity
{
    public string TicketCode { get; set; } = string.Empty;
    public Guid RoomId { get; set; }
    public Guid TenantId { get; set; }
    public string Title { get; set; } = string.Empty;
    public string Description { get; set; } = string.Empty;
    public TicketSeverity Severity { get; set; } = TicketSeverity.Medium;
    public TicketStatus Status { get; set; } = TicketStatus.New;
    public string? ImageKey1 { get; set; }
    public string? ImageKey2 { get; set; }
    public string? ImageKey3 { get; set; }
    public short? Rating { get; set; }
    public string? RatingComment { get; set; }
    public DateTimeOffset? ResolvedAt { get; set; }
    public DateTimeOffset CreatedAt { get; set; }
    public DateTimeOffset UpdatedAt { get; set; }

    // Navigation Properties
    public Room Room { get; set; } = null!;
    public Tenant Tenant { get; set; } = null!;
    public ICollection<TicketComment> Comments { get; set; } = new List<TicketComment>();
}
