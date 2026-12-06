using MBHMS.Domain.Common;
using MBHMS.Domain.Enums;

namespace MBHMS.Domain.Entities;

public class Invoice : AuditableEntity
{
    public string InvoiceCode { get; set; } = string.Empty;
    public Guid ContractId { get; set; }
    public Guid RoomId { get; set; }
    public string BillingMonth { get; set; } = string.Empty;

    // 17 Price & Quantity Snapshot Columns (BR-01 -> BR-05, FR-22)
    public decimal RoomPriceSnapshot { get; set; }
    public int ElectricityUsageKwh { get; set; }
    public decimal ElectricityPriceSnapshot { get; set; }
    public decimal ElectricityAmount { get; set; }
    public int WaterOccupantsCount { get; set; }
    public decimal WaterPriceSnapshot { get; set; }
    public decimal WaterAmount { get; set; }
    public int InternetOccupantsCount { get; set; }
    public decimal InternetPriceSnapshot { get; set; }
    public decimal InternetAmount { get; set; }
    public decimal WastePriceSnapshot { get; set; }
    public decimal WasteAmount { get; set; }
    public int VehicleCountSnapshot { get; set; }
    public decimal ParkingPriceSnapshot { get; set; }
    public decimal ParkingAmount { get; set; }
    public decimal ExtraFeesAmount { get; set; }
    public decimal TotalAmount { get; set; }

    public InvoiceStatus Status { get; set; } = InvoiceStatus.Draft;
    public DateOnly DueDate { get; set; }
    public PaymentMethod? PaymentMethod { get; set; }
    public DateTimeOffset? PaidAt { get; set; }

    // Navigation Properties
    public Contract Contract { get; set; } = null!;
    public Room Room { get; set; } = null!;
    public ICollection<InvoiceExtraFee> ExtraFees { get; set; } = new List<InvoiceExtraFee>();
    public ICollection<PaymentTransaction> PaymentTransactions { get; set; } = new List<PaymentTransaction>();
}
