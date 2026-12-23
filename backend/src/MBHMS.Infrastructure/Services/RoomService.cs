using System.Globalization;
using System.Text;
using FluentValidation;
using MBHMS.Application.Common.Interfaces;
using MBHMS.Application.Common.Models;
using MBHMS.Application.Features.Rooms.DTOs;
using MBHMS.Application.Features.Rooms.Interfaces;
using MBHMS.Domain.Common;
using MBHMS.Domain.Constants;
using MBHMS.Domain.Entities;
using MBHMS.Domain.Enums;
using MBHMS.Domain.Exceptions;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using DomainValidationException = MBHMS.Domain.Exceptions.ValidationException;

namespace MBHMS.Infrastructure.Services;

public class RoomService : IRoomService
{
    private static readonly HashSet<string> AllowedImageContentTypes = new(StringComparer.OrdinalIgnoreCase)
    {
        "image/jpeg",
        "image/jpg",
        "image/png",
        "image/webp"
    };

    private static readonly HashSet<string> AllowedImageExtensions = new(StringComparer.OrdinalIgnoreCase)
    {
        ".jpg",
        ".jpeg",
        ".png",
        ".webp"
    };

    private readonly IApplicationDbContext _dbContext;
    private readonly ICurrentUserService _currentUserService;
    private readonly IStorageService _storageService;
    private readonly IDateTimeProvider _dateTimeProvider;
    private readonly IConfiguration _configuration;
    private readonly IValidator<CreateRoomRequestDto> _createValidator;
    private readonly IValidator<UpdateRoomRequestDto> _updateValidator;
    private readonly IValidator<UpdateRoomStatusRequestDto> _statusValidator;

    public RoomService(
        IApplicationDbContext dbContext,
        ICurrentUserService currentUserService,
        IStorageService storageService,
        IDateTimeProvider dateTimeProvider,
        IConfiguration configuration,
        IValidator<CreateRoomRequestDto> createValidator,
        IValidator<UpdateRoomRequestDto> updateValidator,
        IValidator<UpdateRoomStatusRequestDto> statusValidator)
    {
        _dbContext = dbContext;
        _currentUserService = currentUserService;
        _storageService = storageService;
        _dateTimeProvider = dateTimeProvider;
        _configuration = configuration;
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

    public async Task<NextRoomCodeDto> GetNextRoomCodeAsync(
        Guid buildingId,
        int floor = 1,
        CancellationToken cancellationToken = default)
    {
        if (floor is < 1 or > 99)
        {
            throw new DomainValidationException(new Dictionary<string, string[]>
            {
                ["Floor"] = new[] { "Số tầng hợp lệ từ 1 đến 99." }
            });
        }

        var building = await EnsureBuildingScopeAsync(buildingId, cancellationToken);
        var prefix = ExtractBuildingPrefix(building.Name);
        var nextRoomNumber = await GenerateNextRoomNumberAsync(building.Id, prefix, floor, cancellationToken);

        return new NextRoomCodeDto
        {
            BuildingId = building.Id,
            BuildingPrefix = prefix,
            Floor = floor,
            NextRoomNumber = nextRoomNumber
        };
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

        string normalizedRoomNumber;
        if (string.IsNullOrWhiteSpace(request.RoomNumber))
        {
            var floor = request.Floor ?? 1;
            var prefix = ExtractBuildingPrefix(building.Name);
            normalizedRoomNumber = await GenerateNextRoomNumberAsync(building.Id, prefix, floor, cancellationToken);
        }
        else
        {
            normalizedRoomNumber = request.RoomNumber.Trim().ToUpperInvariant();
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

    public async Task<RoomGridResponseDto> GetRoomGridAsync(
        RoomGridQueryDto query,
        CancellationToken cancellationToken = default)
    {
        if (query.BuildingId.HasValue)
        {
            await EnsureBuildingScopeAsync(query.BuildingId.Value, cancellationToken);
        }

        RoomStatus? parsedStatus = null;
        if (!string.IsNullOrWhiteSpace(query.Status))
        {
            if (!Enum.TryParse<RoomStatus>(query.Status.Trim(), ignoreCase: true, out var statusValue))
            {
                throw new BusinessRuleException("Giá trị bộ lọc trạng thái phòng không hợp lệ.", "FR-04");
            }
            parsedStatus = statusValue;
        }

        // Giữ EF Core Global Query Filter để cô lập chặt dãy của Manager (BR-14)
        var buildingsQuery = _dbContext.Buildings
            .AsNoTracking()
            .Include(b => b.Manager)
            .AsQueryable();

        if (query.BuildingId.HasValue)
        {
            buildingsQuery = buildingsQuery.Where(b => b.Id == query.BuildingId.Value);
        }

        var buildings = await buildingsQuery
            .OrderBy(b => b.Name)
            .ToListAsync(cancellationToken);

        var buildingIds = buildings.Select(b => b.Id).ToList();

        var allScopedRooms = buildingIds.Count == 0
            ? new List<Room>()
            : await _dbContext.Rooms
                .AsNoTracking()
                .Include(r => r.Images)
                .Include(r => r.Contracts.Where(c => !c.IsDeleted && c.Status == ContractStatus.Active))
                    .ThenInclude(c => c.RepresentativeTenant)
                .Include(r => r.Contracts.Where(c => !c.IsDeleted && c.Status == ContractStatus.Active))
                    .ThenInclude(c => c.Members)
                .Where(r => buildingIds.Contains(r.BuildingId))
                .OrderBy(r => r.RoomNumber)
                .ToListAsync(cancellationToken);

        // Tính Summary trên toàn bộ phòng thuộc phạm vi dãy đã chọn (để các pill lọc luôn hiện đúng số đếm)
        var summary = new RoomGridSummaryDto
        {
            TotalRooms = allScopedRooms.Count,
            EmptyCount = allScopedRooms.Count(r => r.Status == RoomStatus.Empty),
            OccupiedCount = allScopedRooms.Count(r => r.Status == RoomStatus.Occupied),
            DepositedCount = allScopedRooms.Count(r => r.Status == RoomStatus.Deposited),
            MaintenanceCount = allScopedRooms.Count(r => r.Status == RoomStatus.Maintenance)
        };

        var filteredRooms = allScopedRooms.AsEnumerable();
        if (parsedStatus.HasValue)
        {
            filteredRooms = filteredRooms.Where(r => r.Status == parsedStatus.Value);
        }

        if (!string.IsNullOrWhiteSpace(query.Search))
        {
            var keyword = query.Search.Trim().ToLowerInvariant();
            filteredRooms = filteredRooms.Where(r =>
            {
                var activeRep = r.Contracts
                    .FirstOrDefault(c => !c.IsDeleted && c.Status == ContractStatus.Active)
                    ?.RepresentativeTenant?.FullName;
                return r.RoomNumber.ToLowerInvariant().Contains(keyword)
                       || (!string.IsNullOrEmpty(activeRep) && activeRep.ToLowerInvariant().Contains(keyword));
            });
        }

        var roomsByBuilding = filteredRooms
            .GroupBy(r => r.BuildingId)
            .ToDictionary(g => g.Key, g => g.OrderBy(r => r.RoomNumber).ToList());

        var buildingGroups = buildings.Select(building =>
        {
            roomsByBuilding.TryGetValue(building.Id, out var roomsInBuilding);
            var cellList = (roomsInBuilding ?? new List<Room>())
                .Select(MapGridCellDto)
                .ToList();

            return new RoomGridBuildingGroupDto
            {
                BuildingId = building.Id,
                BuildingName = building.Name,
                ManagerName = building.Manager?.FullName ?? string.Empty,
                RoomsCount = allScopedRooms.Count(r => r.BuildingId == building.Id),
                Rooms = cellList
            };
        }).ToList();

        return new RoomGridResponseDto
        {
            Summary = summary,
            Buildings = buildingGroups
        };
    }

    public async Task<IReadOnlyList<RoomImageDto>> UploadRoomImagesAsync(
        Guid roomId,
        IReadOnlyList<RoomImageUploadItem> files,
        int? primaryIndex = null,
        CancellationToken cancellationToken = default)
    {
        if (files is null || files.Count == 0)
        {
            throw new BusinessRuleException("Vui lòng chọn ít nhất một tệp ảnh để tải lên.", "FR-06");
        }

        var room = await _dbContext.Rooms
            .IgnoreQueryFilters()
            .Include(r => r.Images)
            .FirstOrDefaultAsync(r => !r.IsDeleted && r.Id == roomId, cancellationToken);

        if (room is null)
        {
            throw new NotFoundException("Phòng trọ", roomId);
        }

        EnsureManagerBuildingAccess(room.BuildingId);

        if (room.Images.Count + files.Count > BusinessRulesConstants.MaxRoomImagesCount)
        {
            throw new BusinessRuleException(
                $"Mỗi phòng chỉ được lưu tối đa {BusinessRulesConstants.MaxRoomImagesCount} ảnh (hiện đã có {room.Images.Count} ảnh).",
                "FR-06");
        }

        // Kiểm tra định dạng và dung lượng toàn bộ tệp trước khi upload
        foreach (var file in files)
        {
            var ext = Path.GetExtension(file.FileName ?? string.Empty);
            if (string.IsNullOrWhiteSpace(ext)
                || !AllowedImageExtensions.Contains(ext)
                || !AllowedImageContentTypes.Contains(file.ContentType ?? string.Empty))
            {
                throw new BusinessRuleException(
                    $"Tệp \"{file.FileName}\" không hợp lệ. Chỉ chấp nhận ảnh định dạng JPG, PNG hoặc WEBP.",
                    "FR-06");
            }

            if (file.Length <= 0 || file.Length > BusinessRulesConstants.MaxRoomImageSizeBytes)
            {
                throw new BusinessRuleException(
                    $"Ảnh \"{file.FileName}\" vượt quá giới hạn dung lượng tối đa 5MB.",
                    "FR-06");
            }
        }

        var publicBucket = GetPublicRoomsBucket();
        var nextDisplayOrder = room.Images.Count == 0 ? 0 : room.Images.Max(i => i.DisplayOrder) + 1;
        var hasExistingPrimary = room.Images.Any(i => i.IsPrimary);
        var setNewPrimary = primaryIndex.HasValue && primaryIndex.Value >= 0 && primaryIndex.Value < files.Count;

        if (setNewPrimary)
        {
            foreach (var existing in room.Images)
            {
                existing.IsPrimary = false;
            }
        }

        var now = _dateTimeProvider.NowOffset;
        for (var i = 0; i < files.Count; i++)
        {
            var file = files[i];
            var ext = Path.GetExtension(file.FileName).ToLowerInvariant();
            var objectKey = $"rooms/{room.Id:N}/{Guid.CreateVersion7():N}{ext}";

            var publicUrl = await _storageService.UploadPublicFileAsync(
                publicBucket,
                objectKey,
                file.Content,
                file.ContentType,
                cancellationToken);

            var isPrimary = setNewPrimary
                ? i == primaryIndex!.Value
                : (!hasExistingPrimary && i == 0);

            var entity = new RoomImage
            {
                Id = Guid.CreateVersion7(),
                RoomId = room.Id,
                ImageKey = publicUrl,
                IsPrimary = isPrimary,
                DisplayOrder = nextDisplayOrder++,
                CreatedAt = now
            };

            await _dbContext.RoomImages.AddAsync(entity, cancellationToken);
            if (!room.Images.Contains(entity))
            {
                room.Images.Add(entity);
            }
        }

        await _dbContext.SaveChangesAsync(cancellationToken);

        return MapRoomImages(room.Images);
    }

    public async Task<IReadOnlyList<RoomImageDto>> SetPrimaryRoomImageAsync(
        Guid roomId,
        Guid imageId,
        CancellationToken cancellationToken = default)
    {
        var room = await _dbContext.Rooms
            .IgnoreQueryFilters()
            .Include(r => r.Images)
            .FirstOrDefaultAsync(r => !r.IsDeleted && r.Id == roomId, cancellationToken);

        if (room is null)
        {
            throw new NotFoundException("Phòng trọ", roomId);
        }

        EnsureManagerBuildingAccess(room.BuildingId);

        var target = room.Images.FirstOrDefault(i => i.Id == imageId);
        if (target is null)
        {
            throw new NotFoundException("Ảnh phòng", imageId);
        }

        foreach (var img in room.Images)
        {
            img.IsPrimary = img.Id == imageId;
        }

        await _dbContext.SaveChangesAsync(cancellationToken);
        return MapRoomImages(room.Images);
    }

    public async Task<IReadOnlyList<RoomImageDto>> DeleteRoomImageAsync(
        Guid roomId,
        Guid imageId,
        CancellationToken cancellationToken = default)
    {
        var room = await _dbContext.Rooms
            .IgnoreQueryFilters()
            .Include(r => r.Images)
            .FirstOrDefaultAsync(r => !r.IsDeleted && r.Id == roomId, cancellationToken);

        if (room is null)
        {
            throw new NotFoundException("Phòng trọ", roomId);
        }

        EnsureManagerBuildingAccess(room.BuildingId);

        var target = room.Images.FirstOrDefault(i => i.Id == imageId);
        if (target is null)
        {
            throw new NotFoundException("Ảnh phòng", imageId);
        }

        var publicBucket = GetPublicRoomsBucket();
        var objectKey = ExtractStorageObjectKey(target.ImageKey, publicBucket);
        await _storageService.DeleteFileAsync(publicBucket, objectKey, cancellationToken);

        var wasPrimary = target.IsPrimary;
        _dbContext.RoomImages.Remove(target);
        room.Images.Remove(target);

        if (wasPrimary && room.Images.Count > 0)
        {
            var nextPrimary = room.Images.OrderBy(i => i.DisplayOrder).First();
            nextPrimary.IsPrimary = true;
        }

        await _dbContext.SaveChangesAsync(cancellationToken);
        return MapRoomImages(room.Images);
    }

    private string GetPublicRoomsBucket()
    {
        return _configuration["Supabase:Storage:PublicRoomsBucket"] ?? "public-rooms";
    }

    private static string ExtractStorageObjectKey(string imageKeyOrUrl, string bucketName)
    {
        if (string.IsNullOrWhiteSpace(imageKeyOrUrl))
        {
            return string.Empty;
        }

        var publicMarker = $"/storage/v1/object/public/{bucketName}/";
        var idx = imageKeyOrUrl.IndexOf(publicMarker, StringComparison.OrdinalIgnoreCase);
        if (idx >= 0)
        {
            return imageKeyOrUrl[(idx + publicMarker.Length)..];
        }

        var localMarker = $"/uploads/{bucketName}/";
        var localIdx = imageKeyOrUrl.IndexOf(localMarker, StringComparison.OrdinalIgnoreCase);
        if (localIdx >= 0)
        {
            return imageKeyOrUrl[(localIdx + localMarker.Length)..];
        }

        return imageKeyOrUrl.TrimStart('/');
    }

    private static IReadOnlyList<RoomImageDto> MapRoomImages(IEnumerable<RoomImage> images)
    {
        return images
            .OrderByDescending(i => i.IsPrimary)
            .ThenBy(i => i.DisplayOrder)
            .Select(i => new RoomImageDto
            {
                Id = i.Id,
                ImageUrl = i.ImageKey,
                IsPrimary = i.IsPrimary,
                DisplayOrder = i.DisplayOrder
            })
            .ToList();
    }

    private static RoomGridCellDto MapGridCellDto(Room room)
    {
        var activeContract = room.Contracts.FirstOrDefault(c => !c.IsDeleted && c.Status == ContractStatus.Active);
        var primaryImage = room.Images
            .OrderByDescending(i => i.IsPrimary)
            .ThenBy(i => i.DisplayOrder)
            .FirstOrDefault();

        return new RoomGridCellDto
        {
            Id = room.Id,
            RoomNumber = room.RoomNumber,
            RoomType = room.RoomType.ToString().ToUpperInvariant(),
            RoomTypeLabel = GetRoomTypeLabel(room.RoomType),
            AreaSquareMeters = room.AreaSquareMeters,
            BasePrice = room.BasePrice,
            Status = room.Status.ToString().ToUpperInvariant(),
            StatusLabel = GetRoomStatusLabel(room.Status),
            CurrentOccupants = activeContract is null ? 0 : 1 + activeContract.Members.Count,
            MaxOccupants = room.MaxOccupants,
            RepresentativeName = activeContract?.RepresentativeTenant?.FullName,
            ContractEndDate = activeContract?.EndDate,
            PrimaryImageUrl = primaryImage?.ImageKey,
            ImagesCount = room.Images.Count
        };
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

    private static readonly HashSet<string> BuildingLabelKeywords = new(StringComparer.Ordinal)
    {
        "DAY", "KHU", "TOA", "BLOCK", "NHA", "LO", "AREA", "BUILDING"
    };

    private static readonly HashSet<string> BuildingFillerWords = new(StringComparer.Ordinal)
    {
        "DAY", "KHU", "TOA", "BLOCK", "NHA", "TRO", "LO", "AREA", "BUILDING"
    };

    private async Task<string> GenerateNextRoomNumberAsync(
        Guid buildingId,
        string buildingPrefix,
        int floor,
        CancellationToken cancellationToken)
    {
        var existingRoomNumbers = await _dbContext.Rooms
            .IgnoreQueryFilters()
            .Where(r => r.BuildingId == buildingId)
            .Select(r => r.RoomNumber)
            .ToListAsync(cancellationToken);

        var existingSet = new HashSet<string>(
            existingRoomNumbers
                .Where(n => !string.IsNullOrWhiteSpace(n))
                .Select(n => n.Trim().ToUpperInvariant()),
            StringComparer.OrdinalIgnoreCase);

        var floorPrefix = $"{buildingPrefix}{floor}";
        var maxSequence = 0;

        foreach (var existing in existingSet)
        {
            if (!existing.StartsWith(floorPrefix, StringComparison.OrdinalIgnoreCase))
            {
                continue;
            }

            var suffix = existing[floorPrefix.Length..];
            if (suffix.Length == 2
                && int.TryParse(suffix, NumberStyles.None, CultureInfo.InvariantCulture, out var parsed)
                && parsed > maxSequence)
            {
                maxSequence = parsed;
            }
        }

        var nextSequence = maxSequence + 1;
        var candidate = $"{floorPrefix}{nextSequence:D2}";
        while (existingSet.Contains(candidate))
        {
            nextSequence++;
            candidate = $"{floorPrefix}{nextSequence:D2}";
        }

        return candidate;
    }

    private static string ExtractBuildingPrefix(string? buildingName)
    {
        if (string.IsNullOrWhiteSpace(buildingName))
        {
            return "P";
        }

        var normalized = RemoveDiacriticsToAsciiUpper(buildingName);
        var tokens = new List<string>();
        var current = new StringBuilder();

        foreach (var ch in normalized)
        {
            if (char.IsAsciiLetterOrDigit(ch))
            {
                current.Append(ch);
            }
            else if (current.Length > 0)
            {
                tokens.Add(current.ToString());
                current.Clear();
            }
        }

        if (current.Length > 0)
        {
            tokens.Add(current.ToString());
        }

        for (var i = 0; i < tokens.Count - 1; i++)
        {
            if (BuildingLabelKeywords.Contains(tokens[i])
                && tokens[i + 1].Length is >= 1 and <= 2
                && tokens[i + 1].All(char.IsAsciiLetter))
            {
                return tokens[i + 1];
            }
        }

        var standaloneLetter = tokens.FirstOrDefault(t => t.Length == 1 && char.IsAsciiLetter(t[0]));
        if (!string.IsNullOrEmpty(standaloneLetter))
        {
            return standaloneLetter;
        }

        var meaningfulToken = tokens.FirstOrDefault(t =>
            !BuildingFillerWords.Contains(t) && t.Any(char.IsAsciiLetter));
        if (!string.IsNullOrEmpty(meaningfulToken))
        {
            return meaningfulToken.First(char.IsAsciiLetter).ToString();
        }

        var firstLetter = normalized.FirstOrDefault(char.IsAsciiLetter);
        return firstLetter != default ? firstLetter.ToString() : "P";
    }

    private static string RemoveDiacriticsToAsciiUpper(string input)
    {
        var formD = input.Normalize(NormalizationForm.FormD);
        var sb = new StringBuilder(formD.Length);

        foreach (var ch in formD)
        {
            if (ch is 'Đ' or 'đ')
            {
                sb.Append('D');
                continue;
            }

            if (CharUnicodeInfo.GetUnicodeCategory(ch) != UnicodeCategory.NonSpacingMark)
            {
                sb.Append(char.ToUpperInvariant(ch));
            }
        }

        return sb.ToString();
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
