using MBHMS.Domain.Common;
using MBHMS.Domain.Enums;

namespace MBHMS.Domain.Entities;

public class User : AuditableEntity
{
    public string Email { get; set; } = string.Empty;
    public string PasswordHash { get; set; } = string.Empty;
    public string FullName { get; set; } = string.Empty;
    public string PhoneNumber { get; set; } = string.Empty;
    public UserRole Role { get; set; } = UserRole.Tenant;
    public string? ActivationToken { get; set; }
    public string? ResetPasswordToken { get; set; }
    public bool IsActive { get; set; } = true;

    // Navigation Properties
    public ICollection<Building> ManagedBuildings { get; set; } = new List<Building>();
    public Tenant? TenantProfile { get; set; }
    public ICollection<ElectricityReading> RecordedReadings { get; set; } = new List<ElectricityReading>();
    public ICollection<TicketComment> TicketComments { get; set; } = new List<TicketComment>();
    public ICollection<Notification> Notifications { get; set; } = new List<Notification>();
    public ICollection<AuditLog> PerformedAuditLogs { get; set; } = new List<AuditLog>();
}
