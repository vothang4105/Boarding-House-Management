namespace MBHMS.Application.Features.ElectricityReadings.DTOs;

public class ElectricityReadingsQueryDto
{
    public Guid? BuildingId { get; set; }
    public string? BillingMonth { get; set; }
}

public class ElectricityReadingCurrentDto
{
    public Guid Id { get; set; }
    public int NewIndex { get; set; }
    public int UsageKwh { get; set; }
    public decimal EstimatedAmount { get; set; }
    public bool IsAbnormal { get; set; }
    public decimal? AbnormalPercentage { get; set; }
    public string? AbnormalWarningMessage { get; set; }
    public bool HasMeterPhoto { get; set; }
    public Guid ClientSyncId { get; set; }
    public DateTimeOffset RecordedAt { get; set; }
}

public class ElectricityRoomReadingRowDto
{
    public Guid RoomId { get; set; }
    public string RoomNumber { get; set; } = string.Empty;
    public string RoomStatus { get; set; } = string.Empty;
    public string RoomStatusLabel { get; set; } = string.Empty;
    public string? RepresentativeName { get; set; }
    public int OldIndex { get; set; }
    public bool HasPreviousReading { get; set; }
    public decimal? AvgUsageLast3MonthsKwh { get; set; }
    public bool IsLockedByInvoice { get; set; }
    public string? LockedInvoiceStatus { get; set; }
    public ElectricityReadingCurrentDto? CurrentReading { get; set; }
}

public class ElectricityBuildingSheetDto
{
    public Guid BuildingId { get; set; }
    public string BuildingName { get; set; } = string.Empty;
    public string BillingMonth { get; set; } = string.Empty;
    public decimal UnitPricePerKwh { get; set; }
    public int TotalRooms { get; set; }
    public int RecordedRoomsCount { get; set; }
    public int AbnormalRoomsCount { get; set; }
    public int TotalUsageKwh { get; set; }
    public decimal TotalEstimatedAmount { get; set; }
    public IReadOnlyList<ElectricityRoomReadingRowDto> Rooms { get; set; } = Array.Empty<ElectricityRoomReadingRowDto>();
}

public class UpsertElectricityReadingRequestDto
{
    public Guid RoomId { get; set; }
    public string BillingMonth { get; set; } = string.Empty;
    public int NewIndex { get; set; }
    public int? OldIndexOverride { get; set; }
    public Guid? ClientSyncId { get; set; }
    public DateTimeOffset? RecordedAt { get; set; }
}

public class MeterPhotoUploadItem
{
    public string FileName { get; set; } = string.Empty;
    public string ContentType { get; set; } = string.Empty;
    public long Length { get; set; }
    public Stream Content { get; set; } = Stream.Null;
}

public class UpsertElectricityReadingResponseDto
{
    public Guid Id { get; set; }
    public Guid RoomId { get; set; }
    public string RoomNumber { get; set; } = string.Empty;
    public string BillingMonth { get; set; } = string.Empty;
    public int OldIndex { get; set; }
    public int NewIndex { get; set; }
    public int UsageKwh { get; set; }
    public decimal EstimatedAmount { get; set; }
    public bool IsAbnormal { get; set; }
    public decimal? AbnormalPercentage { get; set; }
    public string? AbnormalWarningMessage { get; set; }
    public bool HasMeterPhoto { get; set; }
    public Guid ClientSyncId { get; set; }
    public DateTimeOffset RecordedAt { get; set; }
}

public class MeterPhotoSignedUrlDto
{
    public Guid ReadingId { get; set; }
    public string RoomNumber { get; set; } = string.Empty;
    public string BillingMonth { get; set; } = string.Empty;
    public string SignedPhotoUrl { get; set; } = string.Empty;
    public int ExpiresInSeconds { get; set; }
}

public class SyncElectricityReadingItemDto
{
    public Guid ClientSyncId { get; set; }
    public Guid RoomId { get; set; }
    public string BillingMonth { get; set; } = string.Empty;
    public int NewIndex { get; set; }
    public int? OldIndexOverride { get; set; }
    public DateTimeOffset? RecordedAt { get; set; }
}

public class SyncElectricityReadingsBatchRequestDto
{
    public List<SyncElectricityReadingItemDto> Readings { get; set; } = new();
}

public class SyncBatchFailedItemDto
{
    public Guid ClientSyncId { get; set; }
    public Guid RoomId { get; set; }
    public string? RoomNumber { get; set; }
    public string BillingMonth { get; set; } = string.Empty;
    public string ErrorCode { get; set; } = string.Empty;
    public string ErrorMessage { get; set; } = string.Empty;
}

public class SyncBatchAbnormalAlertDto
{
    public Guid RoomId { get; set; }
    public string RoomNumber { get; set; } = string.Empty;
    public string BillingMonth { get; set; } = string.Empty;
    public int UsageKwh { get; set; }
    public decimal AvgLast3MonthsKwh { get; set; }
    public decimal AbnormalPercentage { get; set; }
}

public class SyncElectricityReadingsBatchResponseDto
{
    public int TotalReceived { get; set; }
    public int SyncedCount { get; set; }
    public IReadOnlyList<Guid> SyncedIds { get; set; } = Array.Empty<Guid>();
    public IReadOnlyList<Guid> AlreadySyncedIds { get; set; } = Array.Empty<Guid>();
    public IReadOnlyList<SyncBatchFailedItemDto> FailedItems { get; set; } = Array.Empty<SyncBatchFailedItemDto>();
    public IReadOnlyList<SyncBatchAbnormalAlertDto> AbnormalAlerts { get; set; } = Array.Empty<SyncBatchAbnormalAlertDto>();
}

public class UtilityPricesDto
{
    public decimal ElectricityUnitPrice { get; set; }
    public decimal WaterUnitPricePerPerson { get; set; }
    public decimal InternetUnitPricePerPerson { get; set; }
    public decimal WasteUnitPricePerRoom { get; set; }
    public decimal ParkingUnitPricePerVehicle { get; set; }
    public bool IsCustomized { get; set; }
    public DateTimeOffset? UpdatedAt { get; set; }
}

public class UpdateUtilityPricesRequestDto
{
    public decimal ElectricityUnitPrice { get; set; }
    public decimal WaterUnitPricePerPerson { get; set; }
    public decimal InternetUnitPricePerPerson { get; set; }
    public decimal WasteUnitPricePerRoom { get; set; }
    public decimal ParkingUnitPricePerVehicle { get; set; }
}

public class RoomElectricityHistoryItemDto
{
    public Guid ReadingId { get; set; }
    public string BillingMonth { get; set; } = string.Empty;
    public int OldIndex { get; set; }
    public int NewIndex { get; set; }
    public int UsageKwh { get; set; }
    public decimal UnitPricePerKwh { get; set; }
    public decimal Amount { get; set; }
    public bool IsAbnormal { get; set; }
    public bool HasMeterPhoto { get; set; }
    public DateTimeOffset RecordedAt { get; set; }
}

public class RoomElectricityHistoryDto
{
    public Guid RoomId { get; set; }
    public string RoomNumber { get; set; } = string.Empty;
    public string BuildingName { get; set; } = string.Empty;
    public int RequestedMonths { get; set; }
    public decimal CurrentElectricityUnitPrice { get; set; }
    public decimal AverageMonthlyKwh { get; set; }
    public int MaxMonthlyKwh { get; set; }
    public int TotalKwh { get; set; }
    public decimal TotalAmount { get; set; }
    public int AbnormalMonthsCount { get; set; }
    public IReadOnlyList<RoomElectricityHistoryItemDto> Items { get; set; } = Array.Empty<RoomElectricityHistoryItemDto>();
}

public class RoomUtilityPreviewDto
{
    public Guid RoomId { get; set; }
    public string RoomNumber { get; set; } = string.Empty;
    public string BuildingName { get; set; } = string.Empty;
    public string BillingMonth { get; set; } = string.Empty;
    public bool HasActiveContract { get; set; }
    public string? ContractCode { get; set; }
    public string? RepresentativeName { get; set; }
    public bool HasElectricityReading { get; set; }
    public int ElectricityOldIndex { get; set; }
    public int ElectricityNewIndex { get; set; }
    public decimal RoomPrice { get; set; }
    public int ElectricityUsageKwh { get; set; }
    public decimal ElectricityUnitPrice { get; set; }
    public decimal ElectricityAmount { get; set; }
    public int OccupantsCount { get; set; }
    public decimal WaterUnitPricePerPerson { get; set; }
    public decimal WaterAmount { get; set; }
    public decimal InternetUnitPricePerPerson { get; set; }
    public decimal InternetAmount { get; set; }
    public decimal WasteUnitPricePerRoom { get; set; }
    public decimal WasteAmount { get; set; }
    public int VehicleCount { get; set; }
    public decimal ParkingUnitPricePerVehicle { get; set; }
    public decimal ParkingAmount { get; set; }
    public decimal TotalUtilitiesAmount { get; set; }
    public decimal TotalMonthlyEstimate { get; set; }
}
