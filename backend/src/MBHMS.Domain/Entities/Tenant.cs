using MBHMS.Domain.Common;

namespace MBHMS.Domain.Entities;

public class Tenant : AuditableEntity
{
    public Guid? UserId { get; set; }
    public string FullName { get; set; } = string.Empty;
    public string PhoneNumber { get; set; } = string.Empty;
    public string? Email { get; set; }
    public DateOnly? DateOfBirth { get; set; }
    public string IdentityNumber { get; set; } = string.Empty;
    public string? IdentityCardFrontKey { get; set; }
    public string? IdentityCardBackKey { get; set; }
    public string? PermanentAddress { get; set; }

    // Navigation Properties
    public User? User { get; set; }
    public ICollection<Contract> RepresentativeContracts { get; set; } = new List<Contract>();
    public ICollection<ContractMember> ContractMemberships { get; set; } = new List<ContractMember>();
    public ICollection<Ticket> Tickets { get; set; } = new List<Ticket>();
}
