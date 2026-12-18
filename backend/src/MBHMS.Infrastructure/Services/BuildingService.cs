using FluentValidation;
using MBHMS.Application.Common.Interfaces;
using MBHMS.Application.Features.Buildings.DTOs;
using MBHMS.Application.Features.Buildings.Interfaces;
using MBHMS.Domain.Entities;
using MBHMS.Domain.Enums;
using MBHMS.Domain.Exceptions;
using Microsoft.EntityFrameworkCore;
using DomainValidationException = MBHMS.Domain.Exceptions.ValidationException;

namespace MBHMS.Infrastructure.Services;

public class BuildingService : IBuildingService
{
    private readonly IApplicationDbContext _dbContext;
    private readonly IValidator<CreateBuildingRequestDto> _createValidator;
    private readonly IValidator<UpdateBuildingRequestDto> _updateValidator;

    public BuildingService(
        IApplicationDbContext dbContext,
        IValidator<CreateBuildingRequestDto> createValidator,
        IValidator<UpdateBuildingRequestDto> updateValidator)
    {
        _dbContext = dbContext;
        _createValidator = createValidator;
        _updateValidator = updateValidator;
    }

    public async Task<IReadOnlyList<BuildingDto>> GetBuildingsAsync(CancellationToken cancellationToken = default)
    {
        // Giữ nguyên EF Core Global Query Filter để tự động cô lập Manager theo BR-14
        var buildings = await _dbContext.Buildings
            .AsNoTracking()
            .Include(b => b.Manager)
            .Include(b => b.Rooms)
            .OrderBy(b => b.Name)
            .ToListAsync(cancellationToken);

        return buildings.Select(MapBuildingDto).ToList();
    }

    public async Task<BuildingDto> GetBuildingByIdAsync(Guid buildingId, CancellationToken cancellationToken = default)
    {
        var building = await _dbContext.Buildings
            .AsNoTracking()
            .Include(b => b.Manager)
            .Include(b => b.Rooms)
            .FirstOrDefaultAsync(b => b.Id == buildingId, cancellationToken);

        if (building is null)
        {
            throw new NotFoundException("Dãy trọ", buildingId);
        }

        return MapBuildingDto(building);
    }

    public async Task<BuildingDto> CreateBuildingAsync(
        Guid ownerUserId,
        CreateBuildingRequestDto request,
        CancellationToken cancellationToken = default)
    {
        await ValidateOrThrowAsync(_createValidator, request, cancellationToken);

        var normalizedName = request.Name.Trim();
        var duplicateExists = await _dbContext.Buildings
            .IgnoreQueryFilters()
            .AnyAsync(b => !b.IsDeleted && b.Name.ToLower() == normalizedName.ToLower(), cancellationToken);

        if (duplicateExists)
        {
            throw new ConflictException($"Tên dãy trọ \"{normalizedName}\" đã tồn tại trong hệ thống.");
        }

        var manager = await ResolveManagerUserAsync(request.ManagerId ?? ownerUserId, cancellationToken);

        var building = new Building
        {
            Id = Guid.CreateVersion7(),
            Name = normalizedName,
            Address = request.Address.Trim(),
            TotalRooms = request.TotalRooms,
            ManagerId = manager.Id
        };

        await _dbContext.Buildings.AddAsync(building, cancellationToken);
        await _dbContext.SaveChangesAsync(cancellationToken);

        building.Manager = manager;
        return MapBuildingDto(building);
    }

    public async Task<BuildingDto> UpdateBuildingAsync(
        Guid ownerUserId,
        Guid buildingId,
        UpdateBuildingRequestDto request,
        CancellationToken cancellationToken = default)
    {
        await ValidateOrThrowAsync(_updateValidator, request, cancellationToken);

        var building = await _dbContext.Buildings
            .IgnoreQueryFilters()
            .Include(b => b.Rooms)
            .FirstOrDefaultAsync(b => !b.IsDeleted && b.Id == buildingId, cancellationToken);

        if (building is null)
        {
            throw new NotFoundException("Dãy trọ", buildingId);
        }

        var normalizedName = request.Name.Trim();
        var duplicateExists = await _dbContext.Buildings
            .IgnoreQueryFilters()
            .AnyAsync(
                b => !b.IsDeleted && b.Id != buildingId && b.Name.ToLower() == normalizedName.ToLower(),
                cancellationToken);

        if (duplicateExists)
        {
            throw new ConflictException($"Tên dãy trọ \"{normalizedName}\" đã tồn tại trong hệ thống.");
        }

        var manager = await ResolveManagerUserAsync(request.ManagerId ?? ownerUserId, cancellationToken);

        building.Name = normalizedName;
        building.Address = request.Address.Trim();
        building.TotalRooms = request.TotalRooms;
        building.ManagerId = manager.Id;

        await _dbContext.SaveChangesAsync(cancellationToken);

        building.Manager = manager;
        return MapBuildingDto(building);
    }

    public async Task DeleteBuildingAsync(Guid buildingId, CancellationToken cancellationToken = default)
    {
        var building = await _dbContext.Buildings
            .IgnoreQueryFilters()
            .Include(b => b.Rooms.Where(r => !r.IsDeleted))
                .ThenInclude(r => r.Contracts.Where(c => !c.IsDeleted))
            .FirstOrDefaultAsync(b => !b.IsDeleted && b.Id == buildingId, cancellationToken);

        if (building is null)
        {
            throw new NotFoundException("Dãy trọ", buildingId);
        }

        var hasOccupiedRoom = building.Rooms.Any(r => r.Status == RoomStatus.Occupied);
        var hasActiveContract = building.Rooms.Any(r => r.Contracts.Any(c => c.Status == ContractStatus.Active));

        if (hasOccupiedRoom || hasActiveContract)
        {
            throw new BusinessRuleException(
                "Không thể xóa dãy trọ đang có phòng đang thuê hoặc hợp đồng còn hiệu lực.",
                "FR-01");
        }

        // Xóa mềm dãy trọ & các phòng trống thuộc dãy qua AuditableEntitySaveChangesInterceptor
        foreach (var room in building.Rooms)
        {
            _dbContext.Rooms.Remove(room);
        }

        _dbContext.Buildings.Remove(building);
        await _dbContext.SaveChangesAsync(cancellationToken);
    }

    private async Task<User> ResolveManagerUserAsync(Guid managerId, CancellationToken cancellationToken)
    {
        var user = await _dbContext.Users
            .IgnoreQueryFilters()
            .FirstOrDefaultAsync(u => !u.IsDeleted && u.Id == managerId, cancellationToken);

        if (user is null)
        {
            throw new NotFoundException("Quản lý phụ trách", managerId);
        }

        if (user.Role != UserRole.Owner && user.Role != UserRole.Manager)
        {
            throw new BusinessRuleException(
                "Người phụ trách dãy trọ phải có vai trò Chủ trọ hoặc Quản lý.",
                "BR-14");
        }

        return user;
    }

    private static BuildingDto MapBuildingDto(Building building)
    {
        var activeRooms = building.Rooms.Where(r => !r.IsDeleted).ToList();

        return new BuildingDto
        {
            Id = building.Id,
            Name = building.Name,
            Address = building.Address,
            TotalRooms = building.TotalRooms,
            ActiveRoomsCount = activeRooms.Count,
            OccupiedRoomsCount = activeRooms.Count(r => r.Status == RoomStatus.Occupied),
            EmptyRoomsCount = activeRooms.Count(r => r.Status == RoomStatus.Empty),
            DepositedRoomsCount = activeRooms.Count(r => r.Status == RoomStatus.Deposited),
            MaintenanceRoomsCount = activeRooms.Count(r => r.Status == RoomStatus.Maintenance),
            ManagerId = building.ManagerId,
            ManagerName = building.Manager?.FullName ?? string.Empty,
            CreatedAt = building.CreatedAt,
            UpdatedAt = building.UpdatedAt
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
