using MBHMS.Domain.Constants;
using MBHMS.Domain.Exceptions;

namespace MBHMS.Application.Features.ElectricityReadings.Services;

public sealed record UtilityPriceRates
{
    public decimal ElectricityUnitPrice { get; init; } = BusinessRulesConstants.ElectricityUnitPrice;
    public decimal WaterUnitPricePerPerson { get; init; } = BusinessRulesConstants.WaterUnitPricePerPerson;
    public decimal InternetUnitPricePerPerson { get; init; } = BusinessRulesConstants.InternetUnitPricePerPerson;
    public decimal WasteUnitPricePerRoom { get; init; } = BusinessRulesConstants.WasteUnitPricePerRoom;
    public decimal ParkingUnitPricePerVehicle { get; init; } = BusinessRulesConstants.ParkingUnitPricePerVehicle;

    public static UtilityPriceRates Default { get; } = new();
}

public sealed record UtilityFeeCalculationInput
{
    public decimal RoomPrice { get; init; }
    public int ElectricityUsageKwh { get; init; }
    public int OccupantsCount { get; init; }
    public int VehicleCount { get; init; }
    public decimal ExtraFeesAmount { get; init; }
}

public sealed record UtilityFeeBreakdown
{
    public decimal RoomPriceSnapshot { get; init; }
    public int ElectricityUsageKwh { get; init; }
    public decimal ElectricityPriceSnapshot { get; init; }
    public decimal ElectricityAmount { get; init; }
    public int WaterOccupantsCount { get; init; }
    public decimal WaterPriceSnapshot { get; init; }
    public decimal WaterAmount { get; init; }
    public int InternetOccupantsCount { get; init; }
    public decimal InternetPriceSnapshot { get; init; }
    public decimal InternetAmount { get; init; }
    public decimal WastePriceSnapshot { get; init; }
    public decimal WasteAmount { get; init; }
    public int VehicleCountSnapshot { get; init; }
    public decimal ParkingPriceSnapshot { get; init; }
    public decimal ParkingAmount { get; init; }
    public decimal ExtraFeesAmount { get; init; }
    public decimal TotalUtilitiesAmount { get; init; }
    public decimal TotalAmount { get; init; }
}

/// <summary>
/// Bộ tính toán tiền phòng & dịch vụ dùng chung cho Dự toán phòng (FR-19) và Cronjob sinh hóa đơn (FR-21, FR-22).
/// </summary>
public static class UtilityFeeCalculator
{
    public static UtilityFeeBreakdown Calculate(
        UtilityFeeCalculationInput input,
        UtilityPriceRates? prices = null)
    {
        var effectivePrices = prices ?? UtilityPriceRates.Default;

        if (input.RoomPrice < 0)
        {
            throw new BusinessRuleException("FR-19", "Giá phòng hàng tháng không được âm.");
        }
        if (input.ElectricityUsageKwh < 0)
        {
            throw new BusinessRuleException("BR-01", "Sản lượng điện tiêu thụ (kWh) không được âm.");
        }
        if (input.OccupantsCount < 0)
        {
            throw new BusinessRuleException("BR-02", "Số người lưu trú trong hợp đồng không được âm.");
        }
        if (input.VehicleCount < 0)
        {
            throw new BusinessRuleException("BR-05", "Số lượng xe máy không được âm.");
        }
        if (effectivePrices.ElectricityUnitPrice < 0
            || effectivePrices.WaterUnitPricePerPerson < 0
            || effectivePrices.InternetUnitPricePerPerson < 0
            || effectivePrices.WasteUnitPricePerRoom < 0
            || effectivePrices.ParkingUnitPricePerVehicle < 0)
        {
            throw new BusinessRuleException("FR-19", "Đơn giá dịch vụ không được âm.");
        }

        var electricityAmount = input.ElectricityUsageKwh * effectivePrices.ElectricityUnitPrice;
        var waterAmount = input.OccupantsCount * effectivePrices.WaterUnitPricePerPerson;
        var internetAmount = input.OccupantsCount * effectivePrices.InternetUnitPricePerPerson;
        var wasteAmount = effectivePrices.WasteUnitPricePerRoom;
        var parkingAmount = input.VehicleCount * effectivePrices.ParkingUnitPricePerVehicle;
        var totalUtilities = electricityAmount + waterAmount + internetAmount + wasteAmount + parkingAmount;
        var totalAmount = input.RoomPrice + totalUtilities + input.ExtraFeesAmount;

        return new UtilityFeeBreakdown
        {
            RoomPriceSnapshot = input.RoomPrice,
            ElectricityUsageKwh = input.ElectricityUsageKwh,
            ElectricityPriceSnapshot = effectivePrices.ElectricityUnitPrice,
            ElectricityAmount = electricityAmount,
            WaterOccupantsCount = input.OccupantsCount,
            WaterPriceSnapshot = effectivePrices.WaterUnitPricePerPerson,
            WaterAmount = waterAmount,
            InternetOccupantsCount = input.OccupantsCount,
            InternetPriceSnapshot = effectivePrices.InternetUnitPricePerPerson,
            InternetAmount = internetAmount,
            WastePriceSnapshot = effectivePrices.WasteUnitPricePerRoom,
            WasteAmount = wasteAmount,
            VehicleCountSnapshot = input.VehicleCount,
            ParkingPriceSnapshot = effectivePrices.ParkingUnitPricePerVehicle,
            ParkingAmount = parkingAmount,
            ExtraFeesAmount = input.ExtraFeesAmount,
            TotalUtilitiesAmount = totalUtilities,
            TotalAmount = totalAmount
        };
    }
}
