using MBHMS.Domain.Common;
using MBHMS.Domain.Enums;

namespace MBHMS.Domain.Entities;

public class Room : AuditableEntity
{
    public Guid BuildingId { get; set; }
    public string RoomNumber { get; set; } = string.Empty;
    public decimal AreaSquareMeters { get; set; }
    public decimal BasePrice { get; set; }
    public RoomType RoomType { get; set; } = RoomType.Single;
    public int MaxOccupants { get; set; } = 1;
    public RoomStatus Status { get; set; } = RoomStatus.Empty;

    // Navigation Properties
    public Building Building { get; set; } = null!;
    public ICollection<RoomImage> Images { get; set; } = new List<RoomImage>();
    public ICollection<ViewingRequest> ViewingRequests { get; set; } = new List<ViewingRequest>();
    public ICollection<Contract> Contracts { get; set; } = new List<Contract>();
    public ICollection<ElectricityReading> ElectricityReadings { get; set; } = new List<ElectricityReading>();
    public ICollection<Invoice> Invoices { get; set; } = new List<Invoice>();
    public ICollection<Ticket> Tickets { get; set; } = new List<Ticket>();
}
