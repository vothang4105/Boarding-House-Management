using MBHMS.Domain.Common;
using MBHMS.Domain.Constants;

namespace MBHMS.Domain.Entities;

/// <summary>
/// Cấu hình đơn giá dịch vụ hiện hành do Chủ nhà (OWNER) tùy chỉnh (BR-01 -> BR-05, NOTE-07).
/// Các hóa đơn đã phát hành vẫn giữ nguyên 17 cột Snapshot bất biến.
/// </summary>
public class UtilityPriceSetting : AuditableEntity
{
    public decimal ElectricityUnitPrice { get; set; } = BusinessRulesConstants.ElectricityUnitPrice;
    public decimal WaterUnitPricePerPerson { get; set; } = BusinessRulesConstants.WaterUnitPricePerPerson;
    public decimal InternetUnitPricePerPerson { get; set; } = BusinessRulesConstants.InternetUnitPricePerPerson;
    public decimal WasteUnitPricePerRoom { get; set; } = BusinessRulesConstants.WasteUnitPricePerRoom;
    public decimal ParkingUnitPricePerVehicle { get; set; } = BusinessRulesConstants.ParkingUnitPricePerVehicle;
}
