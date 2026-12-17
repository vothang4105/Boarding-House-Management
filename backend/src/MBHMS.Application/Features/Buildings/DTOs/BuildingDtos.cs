namespace MBHMS.Application.Features.Buildings.DTOs;

public sealed record BuildingDto
{
    public Guid Id { get; init; }
    public string Name { get; init; } = string.Empty;
    public string Address { get; init; } = string.Empty;
    public int TotalRooms { get; init; }
    public int ActiveRoomsCount { get; init; }
    public int OccupiedRoomsCount { get; init; }
    public int EmptyRoomsCount { get; init; }
    public int DepositedRoomsCount { get; init; }
    public int MaintenanceRoomsCount { get; init; }
    public Guid ManagerId { get; init; }
    public string ManagerName { get; init; } = string.Empty;
    public DateTimeOffset CreatedAt { get; init; }
    public DateTimeOffset UpdatedAt { get; init; }
}

public sealed record CreateBuildingRequestDto
{
    public string Name { get; init; } = string.Empty;
    public string Address { get; init; } = string.Empty;
    public int TotalRooms { get; init; }
    public Guid? ManagerId { get; init; }
}

public sealed record UpdateBuildingRequestDto
{
    public string Name { get; init; } = string.Empty;
    public string Address { get; init; } = string.Empty;
    public int TotalRooms { get; init; }
    public Guid? ManagerId { get; init; }
}
