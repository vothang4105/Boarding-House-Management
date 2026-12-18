using FluentValidation;
using MBHMS.Application.Common.Interfaces;
using MBHMS.Application.Common.Models;
using MBHMS.Application.Features.Tenants.DTOs;
using MBHMS.Application.Features.Tenants.Interfaces;
using MBHMS.Domain.Constants;
using MBHMS.Domain.Entities;
using MBHMS.Domain.Enums;
using MBHMS.Domain.Exceptions;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using ValidationException = MBHMS.Domain.Exceptions.ValidationException;

namespace MBHMS.Infrastructure.Services;

public class TenantService : ITenantService
{
    private const string DefaultPrivateDocumentsBucket = "private-documents";

    private static readonly HashSet<string> AllowedMimeTypes = new(StringComparer.OrdinalIgnoreCase)
    {
        "image/jpeg",
        "image/jpg",
        "image/png",
        "image/webp"
    };

    private static readonly HashSet<string> AllowedExtensions = new(StringComparer.OrdinalIgnoreCase)
    {
        ".jpg",
        ".jpeg",
        ".png",
        ".webp"
    };

    private readonly IApplicationDbContext _dbContext;
    private readonly ICurrentUserService _currentUserService;
    private readonly IStorageService _storageService;
    private readonly IConfiguration _configuration;
    private readonly IValidator<CreateTenantRequestDto> _createValidator;
    private readonly IValidator<UpdateTenantRequestDto> _updateValidator;

    public TenantService(
        IApplicationDbContext dbContext,
        ICurrentUserService currentUserService,
        IStorageService storageService,
        IConfiguration configuration,
        IValidator<CreateTenantRequestDto> createValidator,
        IValidator<UpdateTenantRequestDto> updateValidator)
    {
        _dbContext = dbContext;
        _currentUserService = currentUserService;
        _storageService = storageService;
        _configuration = configuration;
        _createValidator = createValidator;
        _updateValidator = updateValidator;
    }

    public async Task<PagedResponse<TenantListItemDto>> GetTenantsAsync(
        TenantListQueryDto query,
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

        var assignedBuildingIds = _currentUserService.IsManager
            ? _currentUserService.AssignedBuildingIds.ToHashSet()
            : new HashSet<Guid>();

        if (query.BuildingId.HasValue && _currentUserService.IsManager && !assignedBuildingIds.Contains(query.BuildingId.Value))
        {
            throw new ForbiddenAccessException("Bạn không có quyền xem danh sách khách thuê của dãy trọ này.");
        }

        var tenants = await QueryTenantsWithRelations()
            .AsNoTracking()
            .OrderByDescending(t => t.CreatedAt)
            .ToListAsync(cancellationToken);

        IEnumerable<Tenant> filtered = tenants;

        // BR-14: Manager chỉ thấy khách thuộc dãy được phân công hoặc khách mới chưa gắn hợp đồng nào
        if (_currentUserService.IsManager)
        {
            filtered = filtered.Where(t => IsTenantWithinManagerScope(t, assignedBuildingIds));
        }

        if (query.BuildingId.HasValue)
        {
            var targetBuildingId = query.BuildingId.Value;
            filtered = filtered.Where(t => GetTenantBuildingIds(t).Contains(targetBuildingId));
        }

        if (query.HasUserAccount.HasValue)
        {
            filtered = filtered.Where(t => t.UserId.HasValue == query.HasUserAccount.Value);
        }

        if (!string.IsNullOrWhiteSpace(query.Search))
        {
            var keyword = query.Search.Trim();
            filtered = filtered.Where(t =>
                t.FullName.Contains(keyword, StringComparison.OrdinalIgnoreCase)
                || t.IdentityNumber.Contains(keyword, StringComparison.OrdinalIgnoreCase)
                || t.PhoneNumber.Contains(keyword, StringComparison.OrdinalIgnoreCase)
                || (!string.IsNullOrWhiteSpace(t.Email) && t.Email.Contains(keyword, StringComparison.OrdinalIgnoreCase)));
        }

        var matchedList = filtered.ToList();
        var totalCount = matchedList.Count;
        var pagedItems = matchedList
            .Skip((page - 1) * pageSize)
            .Take(pageSize)
            .Select(t => MapToListItemDto(t, _currentUserService.IsManager ? assignedBuildingIds : null))
            .ToList();

        return new PagedResponse<TenantListItemDto>(pagedItems, totalCount, page, pageSize);
    }

    public async Task<TenantDetailDto> GetTenantByIdAsync(
        Guid id,
        CancellationToken cancellationToken = default)
    {
        EnsureOwnerOrManager();

        var tenant = await QueryTenantsWithRelations()
            .AsNoTracking()
            .FirstOrDefaultAsync(t => t.Id == id, cancellationToken);

        if (tenant is null)
        {
            throw new NotFoundException("Khách thuê", id);
        }

        var assignedBuildingIds = _currentUserService.IsManager
            ? _currentUserService.AssignedBuildingIds.ToHashSet()
            : null;

        EnsureTenantScope(tenant, assignedBuildingIds);

        return MapToDetailDto(tenant, assignedBuildingIds);
    }

    public async Task<TenantDetailDto> CreateTenantAsync(
        CreateTenantRequestDto request,
        CancellationToken cancellationToken = default)
    {
        EnsureOwnerOrManager();
        await ValidateOrThrowAsync(_createValidator, request, cancellationToken);

        var normalizedIdentity = request.IdentityNumber.Trim();
        await EnsureUniqueIdentityNumberAsync(normalizedIdentity, excludeTenantId: null, cancellationToken);

        var tenant = new Tenant
        {
            Id = Guid.CreateVersion7(),
            FullName = request.FullName.Trim(),
            IdentityNumber = normalizedIdentity,
            PhoneNumber = request.PhoneNumber.Trim(),
            Email = string.IsNullOrWhiteSpace(request.Email) ? null : request.Email.Trim(),
            DateOfBirth = request.DateOfBirth,
            PermanentAddress = string.IsNullOrWhiteSpace(request.PermanentAddress) ? null : request.PermanentAddress.Trim()
        };

        await _dbContext.Tenants.AddAsync(tenant, cancellationToken);
        await _dbContext.SaveChangesAsync(cancellationToken);

        return MapToDetailDto(tenant, managerBuildingIds: null);
    }

    public async Task<TenantDetailDto> UpdateTenantAsync(
        Guid id,
        UpdateTenantRequestDto request,
        CancellationToken cancellationToken = default)
    {
        EnsureOwnerOrManager();
        await ValidateOrThrowAsync(_updateValidator, request, cancellationToken);

        var tenant = await QueryTenantsWithRelations()
            .FirstOrDefaultAsync(t => t.Id == id, cancellationToken);

        if (tenant is null)
        {
            throw new NotFoundException("Khách thuê", id);
        }

        var assignedBuildingIds = _currentUserService.IsManager
            ? _currentUserService.AssignedBuildingIds.ToHashSet()
            : null;

        EnsureTenantScope(tenant, assignedBuildingIds);

        var normalizedIdentity = request.IdentityNumber.Trim();
        await EnsureUniqueIdentityNumberAsync(normalizedIdentity, excludeTenantId: tenant.Id, cancellationToken);

        tenant.FullName = request.FullName.Trim();
        tenant.IdentityNumber = normalizedIdentity;
        tenant.PhoneNumber = request.PhoneNumber.Trim();
        tenant.Email = string.IsNullOrWhiteSpace(request.Email) ? null : request.Email.Trim();
        tenant.DateOfBirth = request.DateOfBirth;
        tenant.PermanentAddress = string.IsNullOrWhiteSpace(request.PermanentAddress) ? null : request.PermanentAddress.Trim();

        await _dbContext.SaveChangesAsync(cancellationToken);

        return MapToDetailDto(tenant, assignedBuildingIds);
    }

    public async Task<TenantIdCardStatusDto> UploadIdCardAsync(
        Guid id,
        TenantIdCardUploadItem? frontImage,
        TenantIdCardUploadItem? backImage,
        CancellationToken cancellationToken = default)
    {
        EnsureOwnerOrManager();

        if (frontImage is null && backImage is null)
        {
            throw new BusinessRuleException(
                "Vui lòng chọn ít nhất một ảnh CCCD (mặt trước hoặc mặt sau) để tải lên.",
                "FR-07");
        }

        if (frontImage is not null)
        {
            ValidateIdCardImage(frontImage, "mặt trước");
        }

        if (backImage is not null)
        {
            ValidateIdCardImage(backImage, "mặt sau");
        }

        var tenant = await QueryTenantsWithRelations()
            .FirstOrDefaultAsync(t => t.Id == id, cancellationToken);

        if (tenant is null)
        {
            throw new NotFoundException("Khách thuê", id);
        }

        var assignedBuildingIds = _currentUserService.IsManager
            ? _currentUserService.AssignedBuildingIds.ToHashSet()
            : null;

        EnsureTenantScope(tenant, assignedBuildingIds);

        var privateBucket = GetPrivateDocumentsBucket();
        var oldKeysToDelete = new List<string>();

        if (frontImage is not null)
        {
            var ext = Path.GetExtension(frontImage.FileName).ToLowerInvariant();
            var contentType = NormalizeMimeType(frontImage.ContentType);
            var objectKey = $"cccd/{tenant.Id:N}/front-{Guid.NewGuid():N}{ext}";

            var storedKey = await _storageService.UploadPrivateFileAsync(
                privateBucket,
                objectKey,
                frontImage.Content,
                contentType,
                cancellationToken);

            if (!string.IsNullOrWhiteSpace(tenant.IdentityCardFrontKey))
            {
                oldKeysToDelete.Add(tenant.IdentityCardFrontKey);
            }

            tenant.IdentityCardFrontKey = storedKey;
        }

        if (backImage is not null)
        {
            var ext = Path.GetExtension(backImage.FileName).ToLowerInvariant();
            var contentType = NormalizeMimeType(backImage.ContentType);
            var objectKey = $"cccd/{tenant.Id:N}/back-{Guid.NewGuid():N}{ext}";

            var storedKey = await _storageService.UploadPrivateFileAsync(
                privateBucket,
                objectKey,
                backImage.Content,
                contentType,
                cancellationToken);

            if (!string.IsNullOrWhiteSpace(tenant.IdentityCardBackKey))
            {
                oldKeysToDelete.Add(tenant.IdentityCardBackKey);
            }

            tenant.IdentityCardBackKey = storedKey;
        }

        await _dbContext.SaveChangesAsync(cancellationToken);

        foreach (var oldKey in oldKeysToDelete)
        {
            await _storageService.DeleteFileAsync(privateBucket, oldKey, cancellationToken);
        }

        return new TenantIdCardStatusDto
        {
            TenantId = tenant.Id,
            HasIdCardFront = !string.IsNullOrWhiteSpace(tenant.IdentityCardFrontKey),
            HasIdCardBack = !string.IsNullOrWhiteSpace(tenant.IdentityCardBackKey)
        };
    }

    public async Task<TenantIdCardSignedUrlDto> GetIdCardSignedUrlsAsync(
        Guid id,
        CancellationToken cancellationToken = default)
    {
        EnsureOwnerOrManager();

        var tenant = await QueryTenantsWithRelations()
            .AsNoTracking()
            .FirstOrDefaultAsync(t => t.Id == id, cancellationToken);

        if (tenant is null)
        {
            throw new NotFoundException("Khách thuê", id);
        }

        var assignedBuildingIds = _currentUserService.IsManager
            ? _currentUserService.AssignedBuildingIds.ToHashSet()
            : null;

        EnsureTenantScope(tenant, assignedBuildingIds);

        var hasFront = !string.IsNullOrWhiteSpace(tenant.IdentityCardFrontKey);
        var hasBack = !string.IsNullOrWhiteSpace(tenant.IdentityCardBackKey);

        if (!hasFront && !hasBack)
        {
            throw new NotFoundException("Hồ sơ khách thuê này chưa có ảnh CCCD nào được tải lên.");
        }

        var privateBucket = GetPrivateDocumentsBucket();
        var expirySeconds = BusinessRulesConstants.DefaultSignedUrlExpirySeconds;

        string? frontSignedUrl = null;
        string? backSignedUrl = null;

        if (hasFront)
        {
            frontSignedUrl = await _storageService.GetSignedUrlAsync(
                privateBucket,
                tenant.IdentityCardFrontKey!,
                expirySeconds,
                cancellationToken);
        }

        if (hasBack)
        {
            backSignedUrl = await _storageService.GetSignedUrlAsync(
                privateBucket,
                tenant.IdentityCardBackKey!,
                expirySeconds,
                cancellationToken);
        }

        return new TenantIdCardSignedUrlDto
        {
            TenantId = tenant.Id,
            FrontSignedUrl = frontSignedUrl,
            BackSignedUrl = backSignedUrl,
            ExpiresInSeconds = expirySeconds
        };
    }

    private IQueryable<Tenant> QueryTenantsWithRelations()
    {
        // Dùng IgnoreQueryFilters kèm lọc !IsDeleted tường minh để xác định chính xác toàn bộ dãy
        // mà khách thuê đang/đã ký hợp đồng nhằm áp dụng BR-14 không bị rò rỉ scope.
        return _dbContext.Tenants
            .IgnoreQueryFilters()
            .Where(t => !t.IsDeleted)
            .Include(t => t.User)
            .Include(t => t.RepresentativeContracts)
                .ThenInclude(c => c.Room)
                    .ThenInclude(r => r.Building)
            .Include(t => t.ContractMemberships)
                .ThenInclude(cm => cm.Contract)
                    .ThenInclude(c => c.Room)
                        .ThenInclude(r => r.Building);
    }

    private async Task EnsureUniqueIdentityNumberAsync(
        string normalizedIdentityNumber,
        Guid? excludeTenantId,
        CancellationToken cancellationToken)
    {
        // Ngoại lệ #1 theo AppDbContext.cs: Kiểm tra trùng CCCD toàn hệ thống (BR-13)
        var existing = await _dbContext.Tenants
            .IgnoreQueryFilters()
            .AsNoTracking()
            .Where(t => !t.IsDeleted && t.IdentityNumber == normalizedIdentityNumber)
            .Where(t => !excludeTenantId.HasValue || t.Id != excludeTenantId.Value)
            .Select(t => new { t.Id, t.FullName })
            .FirstOrDefaultAsync(cancellationToken);

        if (existing is not null)
        {
            throw new ConflictException(
                $"Số CCCD {normalizedIdentityNumber} đã tồn tại trong hệ thống (Hồ sơ: {existing.FullName}).",
                "BR-13",
                new Dictionary<string, object?>
                {
                    ["existingTenantId"] = existing.Id,
                    ["existingTenantName"] = existing.FullName
                });
        }
    }

    private void EnsureOwnerOrManager()
    {
        if (!_currentUserService.IsOwner && !_currentUserService.IsManager)
        {
            throw new ForbiddenAccessException("Bạn không có quyền truy cập chức năng quản lý hồ sơ khách thuê.");
        }
    }

    private static void EnsureTenantScope(Tenant tenant, HashSet<Guid>? assignedBuildingIds)
    {
        if (assignedBuildingIds is null)
        {
            return;
        }

        if (!IsTenantWithinManagerScope(tenant, assignedBuildingIds))
        {
            throw new ForbiddenAccessException(
                "Bạn không có quyền truy cập hoặc thao tác hồ sơ khách thuê thuộc dãy trọ khác.");
        }
    }

    private static bool IsTenantWithinManagerScope(Tenant tenant, HashSet<Guid> assignedBuildingIds)
    {
        var tenantBuildingIds = GetTenantBuildingIds(tenant);
        if (tenantBuildingIds.Count == 0)
        {
            // Khách thuê mới tạo chưa có hợp đồng nào — cho phép Manager tra cứu/hoàn thiện hồ sơ trước khi lập hợp đồng
            return true;
        }

        return tenantBuildingIds.Any(assignedBuildingIds.Contains);
    }

    private static HashSet<Guid> GetTenantBuildingIds(Tenant tenant)
    {
        var ids = new HashSet<Guid>();

        foreach (var contract in tenant.RepresentativeContracts)
        {
            if (!contract.IsDeleted && contract.Room is not null && !contract.Room.IsDeleted)
            {
                ids.Add(contract.Room.BuildingId);
            }
        }

        foreach (var membership in tenant.ContractMemberships)
        {
            var contract = membership.Contract;
            if (contract is not null && !contract.IsDeleted && contract.Room is not null && !contract.Room.IsDeleted)
            {
                ids.Add(contract.Room.BuildingId);
            }
        }

        return ids;
    }

    private static TenantListItemDto MapToListItemDto(Tenant tenant, HashSet<Guid>? managerBuildingIds)
    {
        var visibleContracts = ExtractContractSummaries(tenant, managerBuildingIds);
        var activeContract = visibleContracts.FirstOrDefault(c => c.Status == "ACTIVE");

        return new TenantListItemDto
        {
            Id = tenant.Id,
            FullName = tenant.FullName,
            IdentityNumber = tenant.IdentityNumber,
            PhoneNumber = tenant.PhoneNumber,
            Email = tenant.Email,
            DateOfBirth = tenant.DateOfBirth,
            PermanentAddress = tenant.PermanentAddress,
            HasIdCardFront = !string.IsNullOrWhiteSpace(tenant.IdentityCardFrontKey),
            HasIdCardBack = !string.IsNullOrWhiteSpace(tenant.IdentityCardBackKey),
            HasUserAccount = tenant.UserId.HasValue && (tenant.User is null || !tenant.User.IsDeleted),
            IsUserActive = tenant.User is not null && !tenant.User.IsDeleted && tenant.User.IsActive,
            UserId = tenant.UserId,
            ActiveRoomNumber = activeContract?.RoomNumber,
            ActiveBuildingName = activeContract?.BuildingName,
            ActiveContractCode = activeContract?.ContractCode,
            CreatedAt = tenant.CreatedAt
        };
    }

    private static TenantDetailDto MapToDetailDto(Tenant tenant, HashSet<Guid>? managerBuildingIds)
    {
        var baseDto = MapToListItemDto(tenant, managerBuildingIds);
        var contracts = ExtractContractSummaries(tenant, managerBuildingIds);

        return new TenantDetailDto
        {
            Id = baseDto.Id,
            FullName = baseDto.FullName,
            IdentityNumber = baseDto.IdentityNumber,
            PhoneNumber = baseDto.PhoneNumber,
            Email = baseDto.Email,
            DateOfBirth = baseDto.DateOfBirth,
            PermanentAddress = baseDto.PermanentAddress,
            HasIdCardFront = baseDto.HasIdCardFront,
            HasIdCardBack = baseDto.HasIdCardBack,
            HasUserAccount = baseDto.HasUserAccount,
            IsUserActive = baseDto.IsUserActive,
            UserId = baseDto.UserId,
            ActiveRoomNumber = baseDto.ActiveRoomNumber,
            ActiveBuildingName = baseDto.ActiveBuildingName,
            ActiveContractCode = baseDto.ActiveContractCode,
            CreatedAt = baseDto.CreatedAt,
            UpdatedAt = tenant.UpdatedAt,
            Contracts = contracts
        };
    }

    private static List<TenantContractSummaryDto> ExtractContractSummaries(
        Tenant tenant,
        HashSet<Guid>? managerBuildingIds)
    {
        var map = new Dictionary<Guid, TenantContractSummaryDto>();

        foreach (var c in tenant.RepresentativeContracts)
        {
            if (c.IsDeleted || c.Room is null || c.Room.IsDeleted)
            {
                continue;
            }

            if (managerBuildingIds is not null && !managerBuildingIds.Contains(c.Room.BuildingId))
            {
                continue;
            }

            map[c.Id] = BuildContractSummary(c, isRepresentative: true);
        }

        foreach (var cm in tenant.ContractMemberships)
        {
            var c = cm.Contract;
            if (c is null || c.IsDeleted || c.Room is null || c.Room.IsDeleted || map.ContainsKey(c.Id))
            {
                continue;
            }

            if (managerBuildingIds is not null && !managerBuildingIds.Contains(c.Room.BuildingId))
            {
                continue;
            }

            map[c.Id] = BuildContractSummary(c, isRepresentative: false);
        }

        return map.Values
            .OrderByDescending(c => c.Status == "ACTIVE")
            .ThenByDescending(c => c.StartDate)
            .ToList();
    }

    private static TenantContractSummaryDto BuildContractSummary(Contract contract, bool isRepresentative)
    {
        var (code, label) = contract.Status switch
        {
            ContractStatus.Draft => ("DRAFT", "Nháp"),
            ContractStatus.Active => ("ACTIVE", "Đang hiệu lực"),
            ContractStatus.Expired => ("EXPIRED", "Hết hạn"),
            ContractStatus.Terminated => ("TERMINATED", "Đã chấm dứt"),
            _ => ("UNKNOWN", "Không xác định")
        };

        return new TenantContractSummaryDto
        {
            ContractId = contract.Id,
            ContractCode = contract.ContractCode,
            RoomId = contract.RoomId,
            RoomNumber = contract.Room?.RoomNumber ?? string.Empty,
            BuildingId = contract.Room?.BuildingId ?? Guid.Empty,
            BuildingName = contract.Room?.Building?.Name ?? string.Empty,
            Status = code,
            StatusLabel = label,
            StartDate = contract.StartDate,
            EndDate = contract.EndDate,
            IsRepresentative = isRepresentative
        };
    }

    private static void ValidateIdCardImage(TenantIdCardUploadItem image, string sideLabel)
    {
        if (image.Length <= 0)
        {
            throw new BusinessRuleException($"Tệp ảnh CCCD {sideLabel} đang trống.", "FR-07");
        }

        if (image.Length > BusinessRulesConstants.MaxIdCardImageSizeBytes)
        {
            throw new BusinessRuleException(
                $"Ảnh CCCD {sideLabel} \"{image.FileName}\" vượt quá giới hạn tối đa 5MB.",
                "FR-07");
        }

        var ext = Path.GetExtension(image.FileName);
        if (string.IsNullOrWhiteSpace(ext)
            || !AllowedExtensions.Contains(ext)
            || string.IsNullOrWhiteSpace(image.ContentType)
            || !AllowedMimeTypes.Contains(image.ContentType.Trim()))
        {
            throw new BusinessRuleException(
                $"Ảnh CCCD {sideLabel} \"{image.FileName}\" không đúng định dạng. Chỉ chấp nhận JPG, PNG hoặc WEBP.",
                "FR-07");
        }
    }

    private static string NormalizeMimeType(string contentType)
    {
        var trimmed = contentType.Trim().ToLowerInvariant();
        return trimmed == "image/jpg" ? "image/jpeg" : trimmed;
    }

    private string GetPrivateDocumentsBucket()
    {
        var configured = _configuration["Supabase:Storage:PrivateDocumentsBucket"];
        return string.IsNullOrWhiteSpace(configured) ? DefaultPrivateDocumentsBucket : configured.Trim();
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
