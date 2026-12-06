using MBHMS.Domain.Common;
using MBHMS.Domain.Enums;

namespace MBHMS.Domain.Entities;

public class ViewingRequest : BaseEntity
{
    public Guid RoomId { get; set; }
    public string GuestName { get; set; } = string.Empty;
    public string GuestPhoneNumber { get; set; } = string.Empty;
    public string? GuestEmail { get; set; }
    public DateTimeOffset PreferredTime { get; set; }
    public ViewingRequestStatus Status { get; set; } = ViewingRequestStatus.Pending;
    public string? CancelReason { get; set; }
    public string? Note { get; set; }
    public DateTimeOffset CreatedAt { get; set; }
    public DateTimeOffset UpdatedAt { get; set; }

    // Navigation Properties
    public Room Room { get; set; } = null!;
}
