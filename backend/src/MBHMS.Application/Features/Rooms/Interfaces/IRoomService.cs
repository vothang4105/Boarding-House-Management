using MBHMS.Application.Common.Models;
using MBHMS.Application.Features.Rooms.DTOs;

namespace MBHMS.Application.Features.Rooms.Interfaces;

public interface IRoomService
{
    Task<PagedResponse<RoomDto>> GetRoomsAsync(RoomFilterQueryDto query, CancellationToken cancellationToken = default);
    Task<RoomDetailDto> GetRoomByIdAsync(Guid roomId, CancellationToken cancellationToken = default);
    Task<NextRoomCodeDto> GetNextRoomCodeAsync(Guid buildingId, int floor = 1, CancellationToken cancellationToken = default);
    Task<RoomDetailDto> CreateRoomAsync(CreateRoomRequestDto request, CancellationToken cancellationToken = default);
    Task<RoomDetailDto> UpdateRoomAsync(Guid roomId, UpdateRoomRequestDto request, CancellationToken cancellationToken = default);
    Task<RoomDetailDto> UpdateRoomStatusAsync(Guid roomId, UpdateRoomStatusRequestDto request, CancellationToken cancellationToken = default);
    Task DeleteRoomAsync(Guid roomId, CancellationToken cancellationToken = default);
    Task<RoomGridResponseDto> GetRoomGridAsync(RoomGridQueryDto query, CancellationToken cancellationToken = default);
    Task<IReadOnlyList<RoomImageDto>> UploadRoomImagesAsync(
        Guid roomId,
        IReadOnlyList<RoomImageUploadItem> files,
        int? primaryIndex = null,
        CancellationToken cancellationToken = default);
    Task<IReadOnlyList<RoomImageDto>> SetPrimaryRoomImageAsync(Guid roomId, Guid imageId, CancellationToken cancellationToken = default);
    Task<IReadOnlyList<RoomImageDto>> DeleteRoomImageAsync(Guid roomId, Guid imageId, CancellationToken cancellationToken = default);
}
