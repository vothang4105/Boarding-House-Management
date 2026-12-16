using MBHMS.Domain.Common;

namespace MBHMS.Domain.Entities;

public class ElectricityReading : BaseEntity
{
    public Guid RoomId { get; set; }
    public string BillingMonth { get; set; } = string.Empty;
    public int OldIndex { get; set; }
    public int NewIndex { get; set; }
    public int UsageKwh { get; set; }
    public string? MeterPhotoKey { get; set; }
    public bool IsAbnormal { get; set; }
    public Guid ClientSyncId { get; set; }
    public Guid RecordedByUserId { get; set; }
    public DateTimeOffset RecordedAt { get; set; }
    public DateTimeOffset CreatedAt { get; set; }

    // Navigation Properties
    public Room Room { get; set; } = null!;
    public User RecordedByUser { get; set; } = null!;
}
