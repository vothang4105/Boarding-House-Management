using MBHMS.Domain.Common;

namespace MBHMS.Domain.Entities;

public class InvoiceExtraFee : BaseEntity
{
    public Guid InvoiceId { get; set; }
    public string FeeName { get; set; } = string.Empty;
    public decimal Amount { get; set; }
    public string? Description { get; set; }
    public DateTimeOffset CreatedAt { get; set; }

    // Navigation Properties
    public Invoice Invoice { get; set; } = null!;
}
