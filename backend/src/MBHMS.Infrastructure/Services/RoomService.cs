using FluentValidation;
using MBHMS.Application.Common.Interfaces;
using MBHMS.Application.Common.Models;
using MBHMS.Application.Features.Rooms.DTOs;
using MBHMS.Application.Features.Rooms.Interfaces;
using MBHMS.Domain.Constants;
using MBHMS.Domain.Entities;
using MBHMS.Domain.Enums;
using MBHMS.Domain.Exceptions;
using Microsoft.EntityFrameworkCore;
using DomainValidationException = MBHMS.Domain.Exceptions.ValidationException;

namespace MBHMS.Infrastructure.Services;

public class RoomService : IRoomService
{
    private readonly IApplicationDbContext _dbContext;
    private readonly ICurrentUserService _currentUserService;
    private readonly IValidator<CreateRoomRequestDto> _createValidator;
    private readonly IValidator<UpdateRoomRequestDto> _updateValidator;
    private readonly IValidator<UpdateRoomStatusRequestDto> _statusValidator;

    public RoomService(
        IApplicationDbContext dbContext,
        ICurrentUserService currentUserService,
        IValidator<CreateRoomRequestDto> createValidator,
        IValidator<UpdateRoomRequestDto> updateValidator,
        IValidator<UpdateRoomStatusRequestDto> statusValidator)
    {
        _dbContext = dbContext;
        _currentUserService = currentUserService;
        _createValidator = createValidator;
        _updateValidator = updateValidator;
        _statusValidator = statusValidator;
    }

    public async Task<PagedResponse<RoomDto>> GetRoomsAsync(
        RoomFilterQueryDto query,
        CancellationToken cancellationToken = default)
    {
        if (query.BuildingId.HasValue)
        {
            await EnsureBuildingScopeAsync(query.BuildingId.Value, cancellationToken);
        }

        var page = query.Page < 1 ? 1 : query.Page;
        var pageSize = query.PageSize is < 1 or > 100 ? 20 : query.PageSize;

        // Giữ EF Core Global Query Filter để tự động cô lập dữ liệu Manager (BR-14)
        var roomsQuery = _dbContext.Rooms
            .AsNoTracking()
            .Include(r => r.Building)
            .Include(r => r.Images)
            .Include(r => r.Contracts.Where(c => !c.IsDeleted && c.Status == ContractStatus.Active))
                .ThenInclude(c => c.RepresentativeTenant)
            .AsQueryable();

        if (query.BuildingId.HasValue)
        {
            roomsQuery = roomsQuery.Where(r => r.BuildingId == query.BuildingId.Value);
        }

        if (!string.IsNullOrWhiteSpace(query.RoomType))
        {
            if (!Enum.TryParse<RoomType>(query.RoomType.Trim(), ignoreCase: true, out var parsedType))
            {
                throw new BusinessRuleException("Giá trị bộ lọc loại phòng không hợp lệ.", "FR-03");
            }
            roomsQuery = roomsQuery.Where(r => r.RoomType == parsedType);
        }

        if (!string.IsNullOrWhiteSpace(query.Status))
        {
            if (!Enum.TryParse<RoomStatus>(query.Status.Trim(), ignoreCase: true, out var parsedStatus))
            {
                throw new BusinessRuleException("Giá trị bộ lọc trạng thái phòng không hợp lệ.", "FR-04");
            }
            roomsQuery = roomsQuery.Where(r => r.Status == parsedStatus);
        }

        if (!string.IsNullOrWhiteSpace(query.Search))
        {
            var term = query.Search.Trim().ToLowerInvariant();
            roomsQuery = roomsQuery.Where(r =>
                r.RoomNumber.ToLower().Contains(term) ||
                r.Building.Name.ToLower().Contains(term));
        }

        var totalCount = await roomsQuery.CountAsync(cancellationToken);

        var items = await roomsQuery
            .OrderBy(r => r.Building.Name)
            .ThenBy(r => r.RoomNumber)
            .Skip((page - 1) * pageSize)
            .Take(pageSize)
            .ToListAsync(cancellationToken);

        var dtos = items.Select(MapRoomDto).ToList();
        return new PagedResponse<RoomDto>(dtos, totalCount, page, pageSize);
    }

    public async Task<RoomDetailDto> GetRoomByIdAsync(Guid roomId, CancellationToken cancellationToken = default)
    {
        var room = await _dbContext.Rooms
            .IgnoreQueryFilters()
            .AsNoTracking()
            .Include(r => r.Building)
            .Include(r => r.Images)
            .Include(r => r.Contracts.Where(c => !c.IsDeleted && c.Status == ContractStatus.Active))
                .ThenInclude(c => c.RepresentativeTenant)
            .Include(r => r.Contracts.Where(c => !c.IsDeleted && c.Status == ContractStatus.Active))
                .ThenInclude(c => c.Members)
            .FirstOrDefaultAsync(r => !r.IsDeleted && r.Id == roomId, cancellationToken);

        if (room is null)
        {
            throw new NotFoundException("Phòng trọ", roomId);
        }

        EnsureManagerBuildingAccess(room.BuildingId);
        return MapRoomDetailDto(room);
    }

    public async Task<RoomDetailDto> CreateRoomAsync(
        CreateRoomRequestDto request,
        CancellationToken cancellationToken = default)
    {
        await ValidateOrThrowAsync(_createValidator, request, cancellationToken);

        var building = await EnsureBuildingScopeAsync(request.BuildingId, cancellationToken);

        var roomType = Enum.Parse<RoomType>(request.RoomType.Trim(), ignoreCase: true);
        var roomStatus = Enum.Parse<RoomStatus>(request.Status.Trim(), ignoreCase: true);

        ValidateRoomTypeCapacity(roomType, request.MaxOccupants);

        if (roomStatus == RoomStatus.Occupied)
        {
            throw new BusinessRuleException(
                "Không thể tạo phòng mới trực tiếp ở trạng thái Đang thuê. Trạng thái này được cập nhật tự động khi lập hợp đồng.",
                "BR-10");
        }

        var normalizedRoomNumber = request.RoomNumber.Trim().ToUpperInvariant();
        var duplicateExists = await _dbContext.Rooms
            .IgnoreQueryFilters()
            .AnyAsync(
                r => !r.IsDeleted
                     && r.BuildingId == request.BuildingId
                     && r.RoomNumber.ToLower() == normalizedRoomNumber.ToLower(),
                cancellationToken);

        if (duplicateExists)
        {
            throw new ConflictException($"Mã phòng \"{normalizedRoomNumber}\" đã tồn tại trong {building.Name}.");
        }

        var room = new Room
        {
            Id = Guid.CreateVersion7(),
            BuildingId = building.Id,
            RoomNumber = normalizedRoomNumber,
            RoomType = roomType,
            AreaSquareMeters = request.AreaSquareMeters,
            BasePrice = request.BasePrice,
            MaxOccupants = request.MaxOccupants,
            Status = roomStatus
        };

        await _dbContext.Rooms.AddAsync(room, cancellationToken);
        await _dbContext.SaveChangesAsync(cancellationToken);

        room.Building = building;
        return MapRoomDetailDto(room);
    }

    public async Task<RoomDetailDto> UpdateRoomAsync(
        Guid roomId,
        UpdateRoomRequestDto request,
        CancellationToken cancellationToken = default)
    {
        await ValidateOrThrowAsync(_updateValidator, request, cancellationToken);

        var room = await _dbContext.Rooms
            .IgnoreQueryFilters()
            .Include(r => r.Building)
            .Include(r => r.Images)
            .Include(r => r.Contracts.Where(c => !c.IsDeleted && c.Status == ContractStatus.Active))
                .ThenInclude(c => c.RepresentativeTenant)
            .Include(r => r.Contracts.Where(c => !c.IsDeleted && c.Status == ContractStatus.Active))
                .ThenInclude(c => c.Members)
            .FirstOrDefaultAsync(r => !r.IsDeleted && r.Id == roomId, cancellationToken);

        if (room is null)
        {
            throw new NotFoundException("Phòng trọ", roomId);
        }

        EnsureManagerBuildingAccess(room.BuildingId);
        var targetBuilding = await EnsureBuildingScopeAsync(request.BuildingId, cancellationToken);

        var roomType = Enum.Parse<RoomType>(request.RoomType.Trim(), ignoreCase: true);
        var targetStatus = Enum.Parse<RoomStatus>(request.Status.Trim(), ignoreCase: true);

        ValidateRoomTypeCapacity(roomType, request.MaxOccupants);

        var hasActiveContract = room.Contracts.Any(c => !c.IsDeleted && c.Status == ContractStatus.Active);
        ValidateStatusTransition(room.Status, targetStatus, hasActiveContract);

        var normalizedRoomNumber = request.RoomNumber.Trim().ToUpperInvariant();
        var duplicateExists = await _dbContext.Rooms
            .IgnoreQueryFilters()
            .AnyAsync(
                r => !r.IsDeleted
                     && r.Id != roomId
                     && r.BuildingId == targetBuilding.Id
                     && r.RoomNumber.ToLower() == normalizedRoomNumber.ToLower(),
                cancellationToken);

        if (duplicateExists)
        {
            throw new ConflictException($"Mã phòng \"{normalizedRoomNumber}\" đã tồn tại trong {targetBuilding.Name}.");
        }

        room.BuildingId = targetBuilding.Id;
        room.Building = targetBuilding;
        room.RoomNumber = normalizedRoomNumber;
        room.RoomType = roomType;
        room.AreaSquareMeters = request.AreaSquareMeters;
        room.BasePrice = request.BasePrice;
        room.MaxOccupants = request.MaxOccupants;
        room.Status = targetStatus;

        await _dbContext.SaveChangesAsync(cancellationToken);
        return MapRoomDetailDto(room);
    }

    public async Task<RoomDetailDto> UpdateRoomStatusAsync(
        Guid roomId,
        UpdateRoomStatusRequestDto request,
        CancellationToken cancellationToken = default)
    {
        await ValidateOrThrowAsync(_statusValidator, request, cancellationToken);

        var room = await _dbContext.Rooms
            .IgnoreQueryFilters()
            .Include(r => r.Building)
            .Include(r => r.Images)
            .Include(r => r.Contracts.Where(c => !c.IsDeleted && c.Status == ContractStatus.Active))
                .ThenInclude(c => c.RepresentativeTenant)
            .Include(r => r.Contracts.Where(c => !c.IsDeleted && c.Status == ContractStatus.Active))
                .ThenInclude(c => c.Members)
            .FirstOrDefaultAsync(r => !r.IsDeleted && r.Id == roomId, cancellationToken);

        if (room is null)
        {
            throw new NotFoundException("Phòng trọ", roomId);
        }

        EnsureManagerBuildingAccess(room.BuildingId);

        var targetStatus = Enum.Parse<RoomStatus>(request.Status.Trim(), ignoreCase: true);
        var hasActiveContract = room.Contracts.Any(c => !c.IsDeleted && c.Status == ContractStatus.Active);
        ValidateStatusTransition(room.Status, targetStatus, hasActiveContract);

        room.Status = targetStatus;
        await _dbContext.SaveChangesAsync(cancellationToken);

        return MapRoomDetailDto(room);
    }

    public async Task DeleteRoomAsync(Guid roomId, CancellationToken cancellationToken = default)
    {
        var room = await _dbContext.Rooms
            .IgnoreQueryFilters()
            .Include(r => r.Contracts.Where(c => !c.IsDeleted))
            .FirstOrDefaultAsync(r => !r.IsDeleted && r.Id == roomId, cancellationToken);

        if (room is null)
        {
            throw new NotFoundException("Phòng trọ", roomId);
        }

        EnsureManagerBuildingAccess(room.BuildingId);

        if (room.Status == RoomStatus.Occupied || room.Contracts.Any(c => c.Status == ContractStatus.Active))
        {
            throw new BusinessRuleException(
                "Không thể xóa phòng đang ở trạng thái Đang thuê hoặc đang có hợp đồng hiệu lực.",
                "BR-10");
        }

        _dbContext.Rooms.Remove(room);
        await _dbContext.SaveChangesAsync(cancellationToken);
    }

    private async Task<Building> EnsureBuildingScopeAsync(Guid buildingId, CancellationToken cancellationToken)
    {
        var building = await _dbContext.Buildings
            .IgnoreQueryFilters()
            .FirstOrDefaultAsync(b => !b.IsDeleted && b.Id == buildingId, cancellationToken);

        if (building is null)
        {
            throw new NotFoundException("Dãy trọ", buildingId);
        }

        EnsureManagerBuildingAccess(building.Id);
        return building;
    }

    private void EnsureManagerBuildingAccess(Guid buildingId)
    {
        if (_currentUserService.IsManager && !_currentUserService.AssignedBuildingIds.Contains(buildingId))
        {
            throw new ForbiddenAccessException(
                "Bạn không có quyền thao tác với phòng thuộc dãy trọ ngoài phạm vi phụ trách.");
        }
    }

    public static int GetExpectedCapacity(RoomType roomType) => roomType switch
    {
        RoomType.Single => BusinessRulesConstants.SingleRoomCapacity,
        RoomType.Double => BusinessRulesConstants.DoubleRoomCapacity,
        RoomType.Family => BusinessRulesConstants.FamilyRoomCapacity,
        _ => throw new BusinessRuleException("Loại phòng không hợp lệ.", "BR-10")
    };

    private static void ValidateRoomTypeCapacity(RoomType roomType, int maxOccupants)
    {
        var expected = GetExpectedCapacity(roomType);
        if (maxOccupants != expected)
        {
            throw new BusinessRuleException(
                $"Loại phòng {GetRoomTypeLabel(roomType)} phải có sức chứa tối đa đúng bằng {expected} người.",
                "BR-10");
        }
    }

    private static void ValidateStatusTransition(RoomStatus currentStatus, RoomStatus targetStatus, bool hasActiveContract)
    {
        if (currentStatus == targetStatus)
        {
            return;
        }

        if (currentStatus == RoomStatus.Occupied || hasActiveContract)
        {
            throw new BusinessRuleException(
                "Không thể đổi thủ công trạng thái phòng đang thuê. Vui lòng chấm dứt hoặc tất toán hợp đồng trước.",
                "BR-10");
        }

        if (targetStatus == RoomStatus.Occupied)
        {
            throw new BusinessRuleException(
                "Không thể chuyển thủ công sang trạng thái Đang thuê. Trạng thái này chỉ cập nhật tự động khi kích hoạt hợp đồng.",
                "BR-10");
        }
    }

    private static string GetRoomTypeLabel(RoomType roomType) => roomType switch
    {
        RoomType.Single => "Phòng Đơn",
        RoomType.Double => "Phòng Đôi",
        RoomType.Family => "Phòng Gia đình",
        _ => roomType.ToString()
    };

    private static string GetRoomStatusLabel(RoomStatus status) => status switch
    {
        RoomStatus.Empty => "Trống",
        RoomStatus.Occupied => "Đang thuê",
        RoomStatus.Deposited => "Đặt cọc",
        RoomStatus.Maintenance => "Đang sửa",
        _ => status.ToString()
    };

    private static RoomDto MapRoomDto(Room room)
    {
        var activeContract = room.Contracts.FirstOrDefault(c => !c.IsDeleted && c.Status == ContractStatus.Active);

        return new RoomDto
        {
            Id = room.Id,
            BuildingId = room.BuildingId,
            BuildingName = room.Building?.Name ?? string.Empty,
            RoomNumber = room.RoomNumber,
            RoomType = room.RoomType.ToString().ToUpperInvariant(),
            RoomTypeLabel = GetRoomTypeLabel(room.RoomType),
            AreaSquareMeters = room.AreaSquareMeters,
            BasePrice = room.BasePrice,
            MaxOccupants = room.MaxOccupants,
            Status = room.Status.ToString().ToUpperInvariant(),
            StatusLabel = GetRoomStatusLabel(room.Status),
            ImagesCount = room.Images.Count,
            ActiveRepresentativeName = activeContract?.RepresentativeTenant?.FullName,
            UpdatedAt = room.UpdatedAt
        };
    }

    private static RoomDetailDto MapRoomDetailDto(Room room)
    {
        var activeContract = room.Contracts.FirstOrDefault(c => !c.IsDeleted && c.Status == ContractStatus.Active);

        return new RoomDetailDto
        {
            Id = room.Id,
            BuildingId = room.BuildingId,
            BuildingName = room.Building?.Name ?? string.Empty,
            RoomNumber = room.RoomNumber,
            RoomType = room.RoomType.ToString().ToUpperInvariant(),
            RoomTypeLabel = GetRoomTypeLabel(room.RoomType),
            AreaSquareMeters = room.AreaSquareMeters,
            BasePrice = room.BasePrice,
            MaxOccupants = room.MaxOccupants,
            Status = room.Status.ToString().ToUpperInvariant(),
            StatusLabel = GetRoomStatusLabel(room.Status),
            Images = room.Images
                .OrderBy(i => i.DisplayOrder)
                .Select(i => new RoomImageDto
                {
                    Id = i.Id,
                    ImageUrl = i.ImageKey,
                    IsPrimary = i.IsPrimary,
                    DisplayOrder = i.DisplayOrder
                })
                .ToList(),
            ActiveContract = activeContract is null
                ? null
                : new RoomActiveContractSummaryDto
                {
                    ContractId = activeContract.Id,
                    ContractCode = activeContract.ContractCode,
                    RepresentativeName = activeContract.RepresentativeTenant?.FullName ?? string.Empty,
                    CurrentOccupants = 1 + activeContract.Members.Count,
                    StartDate = activeContract.StartDate,
                    EndDate = activeContract.EndDate
                },
            CreatedAt = room.CreatedAt,
            UpdatedAt = room.UpdatedAt
        };
    }

    private static async Task ValidateOrThrowAsync<T>(
        IValidator<T> validator,
        T instance,
        CancellationToken cancellationToken)
    {
        var result = await validator.ValidateAsync(instance, cancellationToken);
        if (!result.IsValid)
        {
            var errors = result.Errors
                .GroupBy(e => e.PropertyName)
                .ToDictionary(g => g.Key, g => g.Select(e => e.ErrorMessage).ToArray());

            throw new DomainValidationException(errors);
        }
    }
}
