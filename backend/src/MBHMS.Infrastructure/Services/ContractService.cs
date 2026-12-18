using System.Text.RegularExpressions;
using FluentValidation;
using MBHMS.Application.Common.Interfaces;
using MBHMS.Application.Common.Models;
using MBHMS.Application.Features.Contracts.DTOs;
using MBHMS.Application.Features.Contracts.Interfaces;
using MBHMS.Domain.Constants;
using MBHMS.Domain.Entities;
using MBHMS.Domain.Enums;
using MBHMS.Domain.Exceptions;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using ValidationException = MBHMS.Domain.Exceptions.ValidationException;

namespace MBHMS.Infrastructure.Services;

public class ContractService : IContractService
{
    private const string DefaultPrivateDocumentsBucket = "private-documents";

    private readonly IApplicationDbContext _dbContext;
    private readonly ICurrentUserService _currentUserService;
    private readonly IStorageService _storageService;
    private readonly IConfiguration _configuration;
    private readonly IValidator<CreateContractRequestDto> _createValidator;
    private readonly IValidator<RenewContractRequestDto> _renewValidator;
    private readonly IValidator<TerminateContractRequestDto> _terminateValidator;

    public ContractService(
        IApplicationDbContext dbContext,
        ICurrentUserService currentUserService,
        IStorageService storageService,
        IConfiguration configuration,
        IValidator<CreateContractRequestDto> createValidator,
        IValidator<RenewContractRequestDto> renewValidator,
        IValidator<TerminateContractRequestDto> terminateValidator)
    {
        _dbContext = dbContext;
        _currentUserService = currentUserService;
        _storageService = storageService;
        _configuration = configuration;
        _createValidator = createValidator;
        _renewValidator = renewValidator;
        _terminateValidator = terminateValidator;
    }

    public async Task<PagedResponse<ContractListItemDto>> GetContractsAsync(
        ContractListQueryDto query,
        CancellationToken cancellationToken = default)
    {
        EnsureAuthenticatedRole();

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
        EnsureAuthenticatedRole();

        var contract = await _dbContext.Contracts
            .IgnoreQueryFilters()
            .AsNoTracking()
            .Where(c => !c.IsDeleted && c.Id == id)
            .Include(c => c.Room)
                .ThenInclude(r => r.Building)
            .Include(c => c.RepresentativeTenant)
            .Include(c => c.Members)
            .Include(c => c.PreviousContract)
            .Include(c => c.RenewedContract)
            .FirstOrDefaultAsync(cancellationToken);

        if (contract is null)
        {
            throw new NotFoundException("Hợp đồng", id);
        }

        EnsureContractReadScope(contract);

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

    public async Task<ContractPdfStatusDto> UploadContractPdfAsync(
        Guid id,
        ContractPdfUploadItem file,
        CancellationToken cancellationToken = default)
    {
        EnsureOwnerOrManager();
        ValidateContractPdfFile(file);

        var contract = await _dbContext.Contracts
            .IgnoreQueryFilters()
            .Where(c => !c.IsDeleted && c.Id == id)
            .Include(c => c.Room)
            .FirstOrDefaultAsync(cancellationToken);

        if (contract is null)
        {
            throw new NotFoundException("Hợp đồng", id);
        }

        EnsureBuildingScope(contract.Room.BuildingId);

        var privateBucket = GetPrivateDocumentsBucket();
        var safeCode = Regex.Replace(contract.ContractCode.Trim(), @"[^A-Za-z0-9\-_]", string.Empty);
        if (string.IsNullOrWhiteSpace(safeCode))
        {
            safeCode = contract.Id.ToString("N");
        }

        var objectKey = $"contracts/{safeCode}/{Guid.NewGuid():N}.pdf";
        var storedKey = await _storageService.UploadPrivateFileAsync(
            privateBucket,
            objectKey,
            file.Content,
            "application/pdf",
            cancellationToken);

        var previousKey = contract.SignedPdfKey;
        contract.SignedPdfKey = storedKey;

        // Tự kích hoạt AuditLogSaveChangesInterceptor ghi UPDATE bất biến cho Contracts (NFR-11)
        await _dbContext.SaveChangesAsync(cancellationToken);

        if (!string.IsNullOrWhiteSpace(previousKey))
        {
            await _storageService.DeleteFileAsync(privateBucket, previousKey, cancellationToken);
        }

        return new ContractPdfStatusDto
        {
            ContractId = contract.Id,
            ContractCode = contract.ContractCode,
            HasSignedPdf = true
        };
    }

    public async Task<ContractPdfSignedUrlDto> GetContractPdfSignedUrlAsync(
        Guid id,
        CancellationToken cancellationToken = default)
    {
        EnsureAuthenticatedRole();

        var contract = await _dbContext.Contracts
            .IgnoreQueryFilters()
            .AsNoTracking()
            .Where(c => !c.IsDeleted && c.Id == id)
            .Include(c => c.Room)
            .Include(c => c.RepresentativeTenant)
            .FirstOrDefaultAsync(cancellationToken);

        if (contract is null)
        {
            throw new NotFoundException("Hợp đồng", id);
        }

        EnsureContractReadScope(contract);

        if (string.IsNullOrWhiteSpace(contract.SignedPdfKey))
        {
            throw new NotFoundException("Hợp đồng này chưa được tải lên bản scan PDF đã ký.");
        }

        var expirySeconds = BusinessRulesConstants.DefaultSignedUrlExpirySeconds;
        var signedUrl = await _storageService.GetSignedUrlAsync(
            GetPrivateDocumentsBucket(),
            contract.SignedPdfKey,
            expirySeconds,
            cancellationToken);

        return new ContractPdfSignedUrlDto
        {
            ContractId = contract.Id,
            ContractCode = contract.ContractCode,
            SignedPdfUrl = signedUrl,
            ExpiresInSeconds = expirySeconds
        };
    }

    public async Task<ContractDetailDto> RenewContractAsync(
        Guid id,
        RenewContractRequestDto request,
        CancellationToken cancellationToken = default)
    {
        EnsureOwnerOrManager();
        await ValidateOrThrowAsync(_renewValidator, request, cancellationToken);

        var oldContract = await _dbContext.Contracts
            .IgnoreQueryFilters()
            .Where(c => !c.IsDeleted && c.Id == id)
            .Include(c => c.Room)
                .ThenInclude(r => r.Building)
            .Include(c => c.RepresentativeTenant)
            .Include(c => c.Members)
            .Include(c => c.RenewedContract)
            .FirstOrDefaultAsync(cancellationToken);

        if (oldContract is null)
        {
            throw new NotFoundException("Hợp đồng", id);
        }

        EnsureBuildingScope(oldContract.Room.BuildingId);

        if (oldContract.Status != ContractStatus.Active && oldContract.Status != ContractStatus.Expired)
        {
            throw new BusinessRuleException(
                "FR-10",
                "Chỉ có thể gia hạn hợp đồng đang hiệu lực hoặc đã hết hạn.");
        }

        var alreadyRenewed = (oldContract.RenewedContract is not null && !oldContract.RenewedContract.IsDeleted)
            || await _dbContext.Contracts
                .IgnoreQueryFilters()
                .AnyAsync(c => !c.IsDeleted && c.PreviousContractId == oldContract.Id, cancellationToken);

        if (alreadyRenewed)
        {
            throw new ConflictException(
                $"Hợp đồng {oldContract.ContractCode} đã được gia hạn nối tiếp trước đó.",
                "FR-10");
        }

        if (request.NewStartDate <= oldContract.EndDate)
        {
            throw new BusinessRuleException(
                "FR-10",
                $"Ngày bắt đầu kỳ mới ({request.NewStartDate:dd/MM/yyyy}) phải lớn hơn ngày kết thúc hợp đồng hiện tại ({oldContract.EndDate:dd/MM/yyyy}).");
        }

        var hasAnotherActiveContract = await _dbContext.Contracts
            .IgnoreQueryFilters()
            .AnyAsync(
                c => !c.IsDeleted
                     && c.RoomId == oldContract.RoomId
                     && c.Status == ContractStatus.Active
                     && c.Id != oldContract.Id,
                cancellationToken);

        if (hasAnotherActiveContract)
        {
            throw new ConflictException(
                $"Phòng {oldContract.Room.RoomNumber} hiện đang có một hợp đồng khác còn hiệu lực.",
                "FR-10");
        }

        var newContractCode = await GenerateUniqueContractCodeAsync(
            oldContract.Room.RoomNumber,
            request.NewStartDate,
            cancellationToken);

        var newContractId = Guid.CreateVersion7();
        var newContract = new Contract
        {
            Id = newContractId,
            ContractCode = newContractCode,
            RoomId = oldContract.RoomId,
            RepresentativeTenantId = oldContract.RepresentativeTenantId,
            PreviousContractId = oldContract.Id,
            PreviousContract = oldContract,
            StartDate = request.NewStartDate,
            EndDate = request.NewEndDate,
            MonthlyRent = request.NewMonthlyRent,
            DepositAmount = request.NewDepositAmount,
            VehicleCount = request.VehicleCount,
            Status = ContractStatus.Active,
            Room = oldContract.Room,
            RepresentativeTenant = oldContract.RepresentativeTenant
        };

        if (request.CopyMembers)
        {
            foreach (var oldMember in oldContract.Members.OrderBy(m => m.JoinedAt))
            {
                newContract.Members.Add(new ContractMember
                {
                    Id = Guid.CreateVersion7(),
                    ContractId = newContractId,
                    TenantId = oldMember.TenantId,
                    FullName = oldMember.FullName,
                    IdentityNumber = oldMember.IdentityNumber,
                    PhoneNumber = oldMember.PhoneNumber,
                    Relationship = oldMember.Relationship,
                    JoinedAt = request.NewStartDate
                });
            }
        }

        // FR-10: Đóng hợp đồng cũ sang EXPIRED, giữ phòng OCCUPIED và lưu hợp đồng mới trong cùng 1 transaction (tự ghi AuditLogs NFR-11)
        oldContract.Status = ContractStatus.Expired;
        oldContract.Room.Status = RoomStatus.Occupied;

        await _dbContext.Contracts.AddAsync(newContract, cancellationToken);
        await _dbContext.SaveChangesAsync(cancellationToken);

        return MapToDetailDto(newContract);
    }

    public async Task<TerminateContractResponseDto> TerminateContractAsync(
        Guid id,
        TerminateContractRequestDto request,
        CancellationToken cancellationToken = default)
    {
        EnsureOwnerOrManager();
        await ValidateOrThrowAsync(_terminateValidator, request, cancellationToken);

        var contract = await _dbContext.Contracts
            .IgnoreQueryFilters()
            .Where(c => !c.IsDeleted && c.Id == id)
            .Include(c => c.Room)
            .FirstOrDefaultAsync(cancellationToken);

        if (contract is null)
        {
            throw new NotFoundException("Hợp đồng", id);
        }

        EnsureBuildingScope(contract.Room.BuildingId);

        if (contract.Status != ContractStatus.Active)
        {
            throw new BusinessRuleException(
                "FR-11",
                "Chỉ có thể chấm dứt hợp đồng đang ở trạng thái Đang hiệu lực.");
        }

        // BR-11: Báo trước < 30 ngày phạt 50% tiền đặt cọc; >= 30 ngày hoàn đủ 100% tiền cọc
        var noticeDays = request.ActualEndDate.DayNumber - request.NoticeDate.DayNumber;
        var penaltyApplied = noticeDays < BusinessRulesConstants.MinimumTerminationNoticeDays;
        var penaltyRate = penaltyApplied ? BusinessRulesConstants.TerminationPenaltyRate : 0m;
        var forfeitedAmount = penaltyApplied
            ? Math.Round(contract.DepositAmount * penaltyRate, 0, MidpointRounding.AwayFromZero)
            : 0m;
        var refundedDepositAmount = contract.DepositAmount - forfeitedAmount;

        var normalizedNextRoomStatus = request.NextRoomStatus.Trim().ToUpperInvariant();
        var nextRoomStatus = normalizedNextRoomStatus == "MAINTENANCE"
            ? RoomStatus.Maintenance
            : RoomStatus.Empty;

        // FR-11: Cập nhật hợp đồng TERMINATED + quyết toán cọc + chuyển trạng thái phòng trong cùng 1 transaction (tự ghi AuditLog NFR-11)
        contract.Status = ContractStatus.Terminated;
        contract.ActualEndDate = request.ActualEndDate;
        contract.TerminationReason = request.TerminationReason.Trim();
        contract.RefundedDepositAmount = refundedDepositAmount;
        contract.Room.Status = nextRoomStatus;

        await _dbContext.SaveChangesAsync(cancellationToken);

        return new TerminateContractResponseDto
        {
            ContractId = contract.Id,
            ContractCode = contract.ContractCode,
            Status = "TERMINATED",
            NoticeDays = noticeDays,
            DepositAmount = contract.DepositAmount,
            PenaltyApplied = penaltyApplied,
            PenaltyRate = penaltyRate,
            ForfeitedAmount = forfeitedAmount,
            RefundedDepositAmount = refundedDepositAmount,
            ActualEndDate = request.ActualEndDate,
            RoomNewStatus = normalizedNextRoomStatus
        };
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

    private void EnsureAuthenticatedRole()
    {
        if (!_currentUserService.IsOwner && !_currentUserService.IsManager && !_currentUserService.IsTenant)
        {
            throw new ForbiddenAccessException("Bạn không có quyền xem thông tin hợp đồng thuê phòng.");
        }
    }

    private void EnsureOwnerOrManager()
    {
        if (!_currentUserService.IsOwner && !_currentUserService.IsManager)
        {
            throw new ForbiddenAccessException("Bạn không có quyền thao tác quản lý hợp đồng thuê phòng.");
        }
    }

    private void EnsureContractReadScope(Contract contract)
    {
        if (_currentUserService.IsOwner)
        {
            return;
        }

        if (_currentUserService.IsManager)
        {
            if (_currentUserService.AssignedBuildingIds.Contains(contract.Room.BuildingId))
            {
                return;
            }

            throw new ForbiddenAccessException("Bạn không có quyền xem hợp đồng thuộc dãy trọ khác.");
        }

        if (_currentUserService.IsTenant)
        {
            if (contract.RepresentativeTenant is not null
                && contract.RepresentativeTenant.UserId.HasValue
                && _currentUserService.UserId.HasValue
                && contract.RepresentativeTenant.UserId.Value == _currentUserService.UserId.Value)
            {
                return;
            }

            throw new ForbiddenAccessException("Bạn chỉ được phép xem hợp đồng thuê phòng của chính mình.");
        }

        throw new ForbiddenAccessException("Bạn không có quyền xem thông tin hợp đồng này.");
    }

    private static void ValidateContractPdfFile(ContractPdfUploadItem? file)
    {
        if (file is null || file.Length <= 0)
        {
            throw new BusinessRuleException("FR-09", "Vui lòng chọn tệp hợp đồng PDF hợp lệ để tải lên.");
        }

        if (file.Length > BusinessRulesConstants.MaxContractPdfSizeBytes)
        {
            throw new BusinessRuleException(
                "FR-09",
                $"Tệp PDF \"{file.FileName}\" vượt quá giới hạn tối đa 10MB.");
        }

        var ext = Path.GetExtension(file.FileName);
        var isPdfExt = string.Equals(ext, ".pdf", StringComparison.OrdinalIgnoreCase);
        var isPdfMime = string.Equals(file.ContentType?.Trim(), "application/pdf", StringComparison.OrdinalIgnoreCase);

        if (!isPdfExt || !isPdfMime)
        {
            throw new BusinessRuleException(
                "FR-09",
                $"Tệp \"{file.FileName}\" không hợp lệ. Chỉ chấp nhận tệp định dạng PDF (.pdf).");
        }
    }

    private string GetPrivateDocumentsBucket()
    {
        var configured = _configuration["Supabase:Storage:PrivateDocumentsBucket"];
        return string.IsNullOrWhiteSpace(configured) ? DefaultPrivateDocumentsBucket : configured.Trim();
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
            PreviousContractCode = contract.PreviousContract is { IsDeleted: false }
                ? contract.PreviousContract.ContractCode
                : null,
            RenewedContractId = contract.RenewedContract is { IsDeleted: false }
                ? contract.RenewedContract.Id
                : null,
            RenewedContractCode = contract.RenewedContract is { IsDeleted: false }
                ? contract.RenewedContract.ContractCode
                : null,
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
