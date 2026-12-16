using MBHMS.Domain.Common;
using MBHMS.Domain.Enums;

namespace MBHMS.Domain.Entities;

public class Contract : AuditableEntity
{
    public string ContractCode { get; set; } = string.Empty;
    public Guid RoomId { get; set; }
    public Guid RepresentativeTenantId { get; set; }
    public Guid? PreviousContractId { get; set; }
    public DateOnly StartDate { get; set; }
    public DateOnly EndDate { get; set; }
    public DateOnly? ActualEndDate { get; set; }
    public decimal MonthlyRent { get; set; }
    public decimal DepositAmount { get; set; }
    public int VehicleCount { get; set; }
    public string? SignedPdfKey { get; set; }
    public ContractStatus Status { get; set; } = ContractStatus.Draft;
    public string? TerminationReason { get; set; }
    public decimal? RefundedDepositAmount { get; set; }

    // Navigation Properties
    public Room Room { get; set; } = null!;
    public Tenant RepresentativeTenant { get; set; } = null!;
    public Contract? PreviousContract { get; set; }
    public Contract? RenewedContract { get; set; }
    public ICollection<ContractMember> Members { get; set; } = new List<ContractMember>();
    public ICollection<Invoice> Invoices { get; set; } = new List<Invoice>();
}
