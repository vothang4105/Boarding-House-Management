using MBHMS.Application.Features.Buildings.DTOs;

namespace MBHMS.Application.Features.Buildings.Interfaces;

public interface IBuildingService
{
    Task<IReadOnlyList<BuildingDto>> GetBuildingsAsync(CancellationToken cancellationToken = default);
    Task<BuildingDto> GetBuildingByIdAsync(Guid buildingId, CancellationToken cancellationToken = default);
    Task<BuildingDto> CreateBuildingAsync(Guid ownerUserId, CreateBuildingRequestDto request, CancellationToken cancellationToken = default);
    Task<BuildingDto> UpdateBuildingAsync(Guid ownerUserId, Guid buildingId, UpdateBuildingRequestDto request, CancellationToken cancellationToken = default);
    Task DeleteBuildingAsync(Guid buildingId, CancellationToken cancellationToken = default);
}
