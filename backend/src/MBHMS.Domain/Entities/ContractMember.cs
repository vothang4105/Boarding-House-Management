using MBHMS.Domain.Common;

namespace MBHMS.Domain.Entities;

public class ContractMember : BaseEntity
{
    public Guid ContractId { get; set; }
    public Guid? TenantId { get; set; }
    public string FullName { get; set; } = string.Empty;
    public string? IdentityNumber { get; set; }
    public string? PhoneNumber { get; set; }
    public string? Relationship { get; set; }
    public DateOnly JoinedAt { get; set; }

    // Navigation Properties
    public Contract Contract { get; set; } = null!;
    public Tenant? Tenant { get; set; }
}
