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
