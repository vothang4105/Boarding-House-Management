namespace MBHMS.Application.Features.Rooms.DTOs;

public sealed record RoomFilterQueryDto
{
    public Guid? BuildingId { get; init; }
    public string? RoomType { get; init; }
    public string? Status { get; init; }
    public string? Search { get; init; }
    public int Page { get; init; } = 1;
    public int PageSize { get; init; } = 20;
}

public sealed record RoomImageDto
{
    public Guid Id { get; init; }
    public string ImageUrl { get; init; } = string.Empty;
    public bool IsPrimary { get; init; }
    public int DisplayOrder { get; init; }
}

public sealed record RoomActiveContractSummaryDto
{
    public Guid ContractId { get; init; }
    public string ContractCode { get; init; } = string.Empty;
    public string RepresentativeName { get; init; } = string.Empty;
    public int CurrentOccupants { get; init; }
    public DateOnly StartDate { get; init; }
    public DateOnly EndDate { get; init; }
}

public sealed record RoomDto
{
    public Guid Id { get; init; }
    public Guid BuildingId { get; init; }
    public string BuildingName { get; init; } = string.Empty;
    public string RoomNumber { get; init; } = string.Empty;
    public string RoomType { get; init; } = string.Empty;
    public string RoomTypeLabel { get; init; } = string.Empty;
    public decimal AreaSquareMeters { get; init; }
    public decimal BasePrice { get; init; }
    public int MaxOccupants { get; init; }
    public string Status { get; init; } = string.Empty;
    public string StatusLabel { get; init; } = string.Empty;
    public int ImagesCount { get; init; }
    public string? ActiveRepresentativeName { get; init; }
    public DateTimeOffset UpdatedAt { get; init; }
}

public sealed record RoomDetailDto
{
    public Guid Id { get; init; }
    public Guid BuildingId { get; init; }
    public string BuildingName { get; init; } = string.Empty;
    public string RoomNumber { get; init; } = string.Empty;
    public string RoomType { get; init; } = string.Empty;
    public string RoomTypeLabel { get; init; } = string.Empty;
    public decimal AreaSquareMeters { get; init; }
    public decimal BasePrice { get; init; }
    public int MaxOccupants { get; init; }
    public string Status { get; init; } = string.Empty;
    public string StatusLabel { get; init; } = string.Empty;
    public IReadOnlyList<RoomImageDto> Images { get; init; } = Array.Empty<RoomImageDto>();
    public RoomActiveContractSummaryDto? ActiveContract { get; init; }
    public DateTimeOffset CreatedAt { get; init; }
    public DateTimeOffset UpdatedAt { get; init; }
}

public sealed record CreateRoomRequestDto
{
    public Guid BuildingId { get; init; }
    public int? Floor { get; init; }
    public string? RoomNumber { get; init; }
    public string RoomType { get; init; } = "SINGLE";
    public decimal AreaSquareMeters { get; init; }
    public decimal BasePrice { get; init; }
    public int MaxOccupants { get; init; }
    public string Status { get; init; } = "EMPTY";
}

public sealed record NextRoomCodeDto
{
    public Guid BuildingId { get; init; }
    public string BuildingPrefix { get; init; } = string.Empty;
    public int Floor { get; init; }
    public string NextRoomNumber { get; init; } = string.Empty;
}

public sealed record UpdateRoomRequestDto
{
    public Guid BuildingId { get; init; }
    public string RoomNumber { get; init; } = string.Empty;
    public string RoomType { get; init; } = "SINGLE";
    public decimal AreaSquareMeters { get; init; }
    public decimal BasePrice { get; init; }
    public int MaxOccupants { get; init; }
    public string Status { get; init; } = "EMPTY";
}

public sealed record UpdateRoomStatusRequestDto
{
    public string Status { get; init; } = string.Empty;
}

public sealed record RoomGridQueryDto
{
    public Guid? BuildingId { get; init; }
    public string? Status { get; init; }
    public string? Search { get; init; }
}

public sealed record RoomGridSummaryDto
{
    public int TotalRooms { get; init; }
    public int EmptyCount { get; init; }
    public int OccupiedCount { get; init; }
    public int DepositedCount { get; init; }
    public int MaintenanceCount { get; init; }
}

public sealed record RoomGridCellDto
{
    public Guid Id { get; init; }
    public string RoomNumber { get; init; } = string.Empty;
    public string RoomType { get; init; } = string.Empty;
    public string RoomTypeLabel { get; init; } = string.Empty;
    public decimal AreaSquareMeters { get; init; }
    public decimal BasePrice { get; init; }
    public string Status { get; init; } = string.Empty;
    public string StatusLabel { get; init; } = string.Empty;
    public int CurrentOccupants { get; init; }
    public int MaxOccupants { get; init; }
    public string? RepresentativeName { get; init; }
    public DateOnly? ContractEndDate { get; init; }
    public string? PrimaryImageUrl { get; init; }
    public int ImagesCount { get; init; }
}

public sealed record RoomGridBuildingGroupDto
{
    public Guid BuildingId { get; init; }
    public string BuildingName { get; init; } = string.Empty;
    public string ManagerName { get; init; } = string.Empty;
    public int RoomsCount { get; init; }
    public IReadOnlyList<RoomGridCellDto> Rooms { get; init; } = Array.Empty<RoomGridCellDto>();
}

public sealed record RoomGridResponseDto
{
    public RoomGridSummaryDto Summary { get; init; } = new();
    public IReadOnlyList<RoomGridBuildingGroupDto> Buildings { get; init; } = Array.Empty<RoomGridBuildingGroupDto>();
}

public sealed record RoomImageUploadItem
{
    public string FileName { get; init; } = string.Empty;
    public string ContentType { get; init; } = string.Empty;
    public long Length { get; init; }
    public Stream Content { get; init; } = Stream.Null;
}
