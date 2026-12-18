using System.Text.RegularExpressions;
using FluentValidation;
using MBHMS.Application.Common.Interfaces;
using MBHMS.Application.Common.Models;
using MBHMS.Application.Features.Contracts.DTOs;
using MBHMS.Application.Features.Contracts.Interfaces;
using MBHMS.Domain.Entities;
using MBHMS.Domain.Enums;
using MBHMS.Domain.Exceptions;
using Microsoft.EntityFrameworkCore;
using ValidationException = MBHMS.Domain.Exceptions.ValidationException;

namespace MBHMS.Infrastructure.Services;

public class ContractService : IContractService
{
    private readonly IApplicationDbContext _dbContext;
    private readonly ICurrentUserService _currentUserService;
    private readonly IValidator<CreateContractRequestDto> _createValidator;

    public ContractService(
        IApplicationDbContext dbContext,
        ICurrentUserService currentUserService,
        IValidator<CreateContractRequestDto> createValidator)
    {
        _dbContext = dbContext;
        _currentUserService = currentUserService;
        _createValidator = createValidator;
    }

    public async Task<PagedResponse<ContractListItemDto>> GetContractsAsync(
        ContractListQueryDto query,
        CancellationToken cancellationToken = default)
    {
        EnsureOwnerOrManager();

        var page = query.Page < 1 ? 1 : query.Page;
        var pageSize = query.PageSize switch
        {
            < 1 => 20,
            > 100 => 100,
            _ => query.PageSize
        };

        if (query.BuildingId.HasValue
            && _currentUserService.IsManager
            && !_currentUserService.AssignedBuildingIds.Contains(query.BuildingId.Value))
        {
            throw new ForbiddenAccessException("Bạn không có quyền xem hợp đồng của dãy trọ này.");
        }

        ContractStatus? statusFilter = null;
        if (!string.IsNullOrWhiteSpace(query.Status))
        {
            if (!Enum.TryParse<ContractStatus>(query.Status.Trim(), ignoreCase: true, out var parsedStatus))
            {
                throw new BusinessRuleException("FR-08", "Trạng thái hợp đồng lọc không hợp lệ.");
            }
            statusFilter = parsedStatus;
        }

        // Global Query Filter trên AppDbContext tự động lọc !IsDeleted và cô lập dãy Manager (BR-14)
        var contractsQuery = _dbContext.Contracts
            .AsNoTracking()
            .Include(c => c.Room)
                .ThenInclude(r => r.Building)
            .Include(c => c.RepresentativeTenant)
            .Include(c => c.Members)
            .AsQueryable();

        if (query.BuildingId.HasValue)
        {
            contractsQuery = contractsQuery.Where(c => c.Room.BuildingId == query.BuildingId.Value);
        }

        if (query.RoomId.HasValue)
        {
            contractsQuery = contractsQuery.Where(c => c.RoomId == query.RoomId.Value);
        }

        if (statusFilter.HasValue)
        {
            contractsQuery = contractsQuery.Where(c => c.Status == statusFilter.Value);
        }

        var list = await contractsQuery
            .OrderByDescending(c => c.Status == ContractStatus.Active)
            .ThenByDescending(c => c.CreatedAt)
            .ToListAsync(cancellationToken);

        IEnumerable<Contract> filtered = list;
        if (!string.IsNullOrWhiteSpace(query.Search))
        {
            var keyword = query.Search.Trim();
            filtered = filtered.Where(c =>
                c.ContractCode.Contains(keyword, StringComparison.OrdinalIgnoreCase)
                || c.Room.RoomNumber.Contains(keyword, StringComparison.OrdinalIgnoreCase)
                || c.RepresentativeTenant.FullName.Contains(keyword, StringComparison.OrdinalIgnoreCase)
                || c.RepresentativeTenant.PhoneNumber.Contains(keyword, StringComparison.OrdinalIgnoreCase));
        }

        var matched = filtered.ToList();
        var totalCount = matched.Count;
        var items = matched
            .Skip((page - 1) * pageSize)
            .Take(pageSize)
            .Select(MapToListItemDto)
            .ToList();

        return new PagedResponse<ContractListItemDto>(items, totalCount, page, pageSize);
    }

    public async Task<ContractDetailDto> GetContractByIdAsync(
        Guid id,
        CancellationToken cancellationToken = default)
    {
        EnsureOwnerOrManager();

        var contract = await _dbContext.Contracts
            .IgnoreQueryFilters()
            .AsNoTracking()
            .Where(c => !c.IsDeleted && c.Id == id)
            .Include(c => c.Room)
                .ThenInclude(r => r.Building)
            .Include(c => c.RepresentativeTenant)
            .Include(c => c.Members)
            .FirstOrDefaultAsync(cancellationToken);

        if (contract is null)
        {
            throw new NotFoundException("Hợp đồng", id);
        }

        EnsureBuildingScope(contract.Room.BuildingId);

        return MapToDetailDto(contract);
    }

    public async Task<ContractDetailDto> CreateContractAsync(
        CreateContractRequestDto request,
        CancellationToken cancellationToken = default)
    {
        EnsureOwnerOrManager();
        await ValidateOrThrowAsync(_createValidator, request, cancellationToken);

        var room = await _dbContext.Rooms
            .IgnoreQueryFilters()
            .Include(r => r.Building)
            .FirstOrDefaultAsync(r => !r.IsDeleted && r.Id == request.RoomId, cancellationToken);

        if (room is null)
        {
            throw new NotFoundException("Phòng trọ", request.RoomId);
        }

        EnsureBuildingScope(room.BuildingId);

        await EnsureRoomAvailableForContractAsync(room, excludeContractId: null, cancellationToken);

        var representative = await _dbContext.Tenants
            .IgnoreQueryFilters()
            .FirstOrDefaultAsync(t => !t.IsDeleted && t.Id == request.RepresentativeTenantId, cancellationToken);

        if (representative is null)
        {
            throw new NotFoundException("Khách thuê đại diện", request.RepresentativeTenantId);
        }

        var memberInputs = request.Members ?? new List<CreateContractMemberInputDto>();
        var totalOccupants = 1 + memberInputs.Count;
        if (totalOccupants > room.MaxOccupants)
        {
            var (_, roomTypeLabel) = GetRoomTypeMeta(room.RoomType);
            throw new BusinessRuleException(
                "BR-10",
                $"Số lượng người lưu trú ({totalOccupants}) vượt quá sức chứa tối đa của {roomTypeLabel} (tối đa {room.MaxOccupants} người).");
        }

        var contractId = Guid.CreateVersion7();
        var memberEntities = await BuildContractMembersAsync(
            contractId,
            representative.Id,
            request.StartDate,
            memberInputs,
            cancellationToken);

        var contractCode = await GenerateUniqueContractCodeAsync(room.RoomNumber, request.StartDate, cancellationToken);

        var contract = new Contract
        {
            Id = contractId,
            ContractCode = contractCode,
            RoomId = room.Id,
            RepresentativeTenantId = representative.Id,
            StartDate = request.StartDate,
            EndDate = request.EndDate,
            MonthlyRent = request.MonthlyRent,
            DepositAmount = request.DepositAmount,
            VehicleCount = request.VehicleCount,
            Status = request.ActivateImmediately ? ContractStatus.Active : ContractStatus.Draft,
            Room = room,
            RepresentativeTenant = representative
        };

        foreach (var member in memberEntities)
        {
            contract.Members.Add(member);
        }

        // FR-12: Khi kích hoạt hợp đồng ngay, tự động chuyển trạng thái phòng sang Đang thuê trong cùng transaction
        if (request.ActivateImmediately)
        {
            room.Status = RoomStatus.Occupied;
        }

        await _dbContext.Contracts.AddAsync(contract, cancellationToken);
        await _dbContext.SaveChangesAsync(cancellationToken);

        return MapToDetailDto(contract);
    }

    public async Task<ContractDetailDto> ActivateContractAsync(
        Guid id,
        CancellationToken cancellationToken = default)
    {
        EnsureOwnerOrManager();

        var contract = await _dbContext.Contracts
            .IgnoreQueryFilters()
            .Where(c => !c.IsDeleted && c.Id == id)
            .Include(c => c.Room)
                .ThenInclude(r => r.Building)
            .Include(c => c.RepresentativeTenant)
            .Include(c => c.Members)
            .FirstOrDefaultAsync(cancellationToken);

        if (contract is null)
        {
            throw new NotFoundException("Hợp đồng", id);
        }

        EnsureBuildingScope(contract.Room.BuildingId);

        if (contract.Status != ContractStatus.Draft)
        {
            throw new BusinessRuleException(
                "FR-12",
                "Chỉ có thể kích hoạt hợp đồng đang ở trạng thái Bản nháp.");
        }

        await EnsureRoomAvailableForContractAsync(contract.Room, excludeContractId: contract.Id, cancellationToken);

        // FR-12: Đồng bộ trạng thái Hợp đồng ACTIVE + Phòng OCCUPIED trong cùng 1 transaction (tự sinh AuditLog NFR-11)
        contract.Status = ContractStatus.Active;
        contract.Room.Status = RoomStatus.Occupied;

        await _dbContext.SaveChangesAsync(cancellationToken);

        return MapToDetailDto(contract);
    }

    private async Task EnsureRoomAvailableForContractAsync(
        Room room,
        Guid? excludeContractId,
        CancellationToken cancellationToken)
    {
        if (room.Status == RoomStatus.Maintenance)
        {
            throw new ConflictException(
                $"Phòng {room.RoomNumber} hiện đang ở trạng thái Bảo trì, không thể lập hoặc kích hoạt hợp đồng.",
                "FR-08");
        }

        if (room.Status == RoomStatus.Occupied)
        {
            throw new ConflictException(
                $"Phòng {room.RoomNumber} hiện đang có người thuê, không thể lập thêm hợp đồng mới.",
                "FR-08");
        }

        var hasActiveContract = await _dbContext.Contracts
            .IgnoreQueryFilters()
            .AnyAsync(
                c => !c.IsDeleted
                     && c.RoomId == room.Id
                     && c.Status == ContractStatus.Active
                     && (!excludeContractId.HasValue || c.Id != excludeContractId.Value),
                cancellationToken);

        if (hasActiveContract)
        {
            throw new ConflictException(
                $"Phòng {room.RoomNumber} hiện đang có một hợp đồng khác còn hiệu lực.",
                "FR-08");
        }
    }

    private async Task<List<ContractMember>> BuildContractMembersAsync(
        Guid contractId,
        Guid representativeTenantId,
        DateOnly defaultJoinedAt,
        List<CreateContractMemberInputDto> memberInputs,
        CancellationToken cancellationToken)
    {
        var seenTenantIds = new HashSet<Guid> { representativeTenantId };
        var result = new List<ContractMember>(memberInputs.Count);

        foreach (var item in memberInputs)
        {
            Tenant? linkedTenant = null;
            if (item.TenantId.HasValue)
            {
                if (!seenTenantIds.Add(item.TenantId.Value))
                {
                    throw new BusinessRuleException(
                        "BR-12",
                        "Thành viên ở cùng bị trùng lặp hoặc trùng với khách thuê đại diện đứng tên hợp đồng.");
                }

                linkedTenant = await _dbContext.Tenants
                    .IgnoreQueryFilters()
                    .AsNoTracking()
                    .FirstOrDefaultAsync(t => !t.IsDeleted && t.Id == item.TenantId.Value, cancellationToken);

                if (linkedTenant is null)
                {
                    throw new NotFoundException("Khách thuê thành viên", item.TenantId.Value);
                }
            }

            var fullName = !string.IsNullOrWhiteSpace(item.FullName)
                ? item.FullName.Trim()
                : linkedTenant?.FullName ?? string.Empty;

            if (string.IsNullOrWhiteSpace(fullName))
            {
                throw new BusinessRuleException("FR-08", "Họ và tên thành viên ở cùng không được để trống.");
            }

            result.Add(new ContractMember
            {
                Id = Guid.CreateVersion7(),
                ContractId = contractId,
                TenantId = item.TenantId,
                FullName = fullName,
                IdentityNumber = !string.IsNullOrWhiteSpace(item.IdentityNumber)
                    ? item.IdentityNumber.Trim()
                    : linkedTenant?.IdentityNumber,
                PhoneNumber = !string.IsNullOrWhiteSpace(item.PhoneNumber)
                    ? item.PhoneNumber.Trim()
                    : linkedTenant?.PhoneNumber,
                Relationship = string.IsNullOrWhiteSpace(item.Relationship) ? null : item.Relationship.Trim(),
                JoinedAt = item.JoinedAt ?? defaultJoinedAt
            });
        }

        return result;
    }

    private async Task<string> GenerateUniqueContractCodeAsync(
        string roomNumber,
        DateOnly startDate,
        CancellationToken cancellationToken)
    {
        var normalizedRoom = Regex.Replace(roomNumber.Trim().ToUpperInvariant(), @"[^A-Z0-9]", string.Empty);
        if (string.IsNullOrWhiteSpace(normalizedRoom))
        {
            normalizedRoom = "ROOM";
        }

        var baseCode = $"HD-{normalizedRoom}-{startDate:yyyyMM}";
        var existingCodes = await _dbContext.Contracts
            .IgnoreQueryFilters()
            .AsNoTracking()
            .Where(c => c.ContractCode.StartsWith(baseCode))
            .Select(c => c.ContractCode)
            .ToListAsync(cancellationToken);

        var codeSet = new HashSet<string>(existingCodes, StringComparer.OrdinalIgnoreCase);
        if (!codeSet.Contains(baseCode))
        {
            return baseCode;
        }

        var suffix = 2;
        while (true)
        {
            var candidate = $"{baseCode}-{suffix:D2}";
            if (!codeSet.Contains(candidate))
            {
                return candidate;
            }
            suffix++;
        }
    }

    private void EnsureOwnerOrManager()
    {
        if (!_currentUserService.IsOwner && !_currentUserService.IsManager)
        {
            throw new ForbiddenAccessException("Bạn không có quyền thao tác quản lý hợp đồng thuê phòng.");
        }
    }

    private void EnsureBuildingScope(Guid buildingId)
    {
        if (_currentUserService.IsOwner)
        {
            return;
        }

        if (_currentUserService.IsManager && _currentUserService.AssignedBuildingIds.Contains(buildingId))
        {
            return;
        }

        throw new ForbiddenAccessException("Bạn không có quyền truy cập hoặc lập hợp đồng cho phòng thuộc dãy trọ khác.");
    }

    private static ContractListItemDto MapToListItemDto(Contract contract)
    {
        var (statusCode, statusLabel) = GetContractStatusMeta(contract.Status);
        return new ContractListItemDto
        {
            Id = contract.Id,
            ContractCode = contract.ContractCode,
            Status = statusCode,
            StatusLabel = statusLabel,
            RoomId = contract.RoomId,
            RoomNumber = contract.Room.RoomNumber,
            BuildingId = contract.Room.BuildingId,
            BuildingName = contract.Room.Building?.Name ?? string.Empty,
            RepresentativeTenantId = contract.RepresentativeTenantId,
            RepresentativeName = contract.RepresentativeTenant.FullName,
            RepresentativePhone = contract.RepresentativeTenant.PhoneNumber,
            CurrentOccupants = 1 + contract.Members.Count,
            MaxOccupants = contract.Room.MaxOccupants,
            StartDate = contract.StartDate,
            EndDate = contract.EndDate,
            MonthlyRent = contract.MonthlyRent,
            DepositAmount = contract.DepositAmount,
            VehicleCount = contract.VehicleCount,
            HasSignedPdf = !string.IsNullOrWhiteSpace(contract.SignedPdfKey),
            CreatedAt = contract.CreatedAt
        };
    }

    private static ContractDetailDto MapToDetailDto(Contract contract)
    {
        var (statusCode, statusLabel) = GetContractStatusMeta(contract.Status);
        var (roomTypeCode, roomTypeLabel) = GetRoomTypeMeta(contract.Room.RoomType);

        return new ContractDetailDto
        {
            Id = contract.Id,
            ContractCode = contract.ContractCode,
            Status = statusCode,
            StatusLabel = statusLabel,
            Room = new ContractRoomSummaryDto
            {
                Id = contract.Room.Id,
                RoomNumber = contract.Room.RoomNumber,
                BuildingId = contract.Room.BuildingId,
                BuildingName = contract.Room.Building?.Name ?? string.Empty,
                RoomType = roomTypeCode,
                RoomTypeLabel = roomTypeLabel,
                MaxOccupants = contract.Room.MaxOccupants,
                RoomStatus = contract.Room.Status.ToString().ToUpperInvariant()
            },
            RepresentativeTenant = new ContractTenantSummaryDto
            {
                Id = contract.RepresentativeTenant.Id,
                FullName = contract.RepresentativeTenant.FullName,
                PhoneNumber = contract.RepresentativeTenant.PhoneNumber,
                IdentityNumber = contract.RepresentativeTenant.IdentityNumber,
                Email = contract.RepresentativeTenant.Email
            },
            CurrentOccupants = 1 + contract.Members.Count,
            MaxOccupants = contract.Room.MaxOccupants,
            StartDate = contract.StartDate,
            EndDate = contract.EndDate,
            ActualEndDate = contract.ActualEndDate,
            MonthlyRent = contract.MonthlyRent,
            DepositAmount = contract.DepositAmount,
            VehicleCount = contract.VehicleCount,
            HasSignedPdf = !string.IsNullOrWhiteSpace(contract.SignedPdfKey),
            PreviousContractId = contract.PreviousContractId,
            TerminationReason = contract.TerminationReason,
            RefundedDepositAmount = contract.RefundedDepositAmount,
            Members = contract.Members
                .OrderBy(m => m.JoinedAt)
                .Select(m => new ContractMemberDto
                {
                    Id = m.Id,
                    TenantId = m.TenantId,
                    FullName = m.FullName,
                    IdentityNumber = m.IdentityNumber,
                    PhoneNumber = m.PhoneNumber,
                    Relationship = m.Relationship,
                    JoinedAt = m.JoinedAt
                })
                .ToList(),
            CreatedAt = contract.CreatedAt,
            UpdatedAt = contract.UpdatedAt
        };
    }

    private static (string Code, string Label) GetContractStatusMeta(ContractStatus status)
    {
        return status switch
        {
            ContractStatus.Draft => ("DRAFT", "Bản nháp"),
            ContractStatus.Active => ("ACTIVE", "Đang hiệu lực"),
            ContractStatus.Expired => ("EXPIRED", "Hết hạn"),
            ContractStatus.Terminated => ("TERMINATED", "Đã chấm dứt"),
            _ => ("UNKNOWN", "Không xác định")
        };
    }

    private static (string Code, string Label) GetRoomTypeMeta(RoomType roomType)
    {
        return roomType switch
        {
            RoomType.Single => ("SINGLE", "Phòng Đơn"),
            RoomType.Double => ("DOUBLE", "Phòng Đôi"),
            RoomType.Family => ("FAMILY", "Phòng Gia đình"),
            _ => ("UNKNOWN", "Phòng trọ")
        };
    }

    private static async Task ValidateOrThrowAsync<T>(
        IValidator<T> validator,
        T model,
        CancellationToken cancellationToken)
    {
        var result = await validator.ValidateAsync(model, cancellationToken);
        if (result.IsValid)
        {
            return;
        }

        var errors = result.Errors
            .GroupBy(e => e.PropertyName)
            .ToDictionary(
                g => g.Key,
                g => g.Select(e => e.ErrorMessage).Distinct().ToArray());

        throw new ValidationException(errors);
    }
}
