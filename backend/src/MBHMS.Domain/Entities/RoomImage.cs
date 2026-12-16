using MBHMS.Domain.Common;

namespace MBHMS.Domain.Entities;

public class RoomImage : BaseEntity
{
    public Guid RoomId { get; set; }
    public string ImageKey { get; set; } = string.Empty;
    public bool IsPrimary { get; set; }
    public int DisplayOrder { get; set; }
    public DateTimeOffset CreatedAt { get; set; }

    // Navigation Properties
    public Room Room { get; set; } = null!;
}
