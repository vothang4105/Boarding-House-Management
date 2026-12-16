using MBHMS.Domain.Common;
using MBHMS.Domain.Enums;

namespace MBHMS.Domain.Entities;

public class PaymentTransaction : BaseEntity
{
    public Guid InvoiceId { get; set; }
    public string ExternalTransactionId { get; set; } = string.Empty;
    public decimal Amount { get; set; }
    public PaymentMethod PaymentMethod { get; set; } = PaymentMethod.SePayVietQR;
    public DateTimeOffset TransactionDate { get; set; }
    public string? GatewayResponsePayload { get; set; }
    public DateTimeOffset CreatedAt { get; set; }

    // Navigation Properties
    public Invoice Invoice { get; set; } = null!;
}
