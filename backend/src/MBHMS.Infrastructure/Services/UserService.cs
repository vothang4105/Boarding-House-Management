using FluentValidation;
using MBHMS.Application.Common.Interfaces;
using MBHMS.Application.Features.Users.DTOs;
using MBHMS.Application.Features.Users.Interfaces;
using MBHMS.Domain.Common;
using MBHMS.Domain.Constants;
using MBHMS.Domain.Entities;
using MBHMS.Domain.Enums;
using MBHMS.Domain.Exceptions;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using DomainValidationException = MBHMS.Domain.Exceptions.ValidationException;

namespace MBHMS.Infrastructure.Services;

public class UserService : IUserService
{
    private readonly IApplicationDbContext _dbContext;
    private readonly ICurrentUserService _currentUserService;
    private readonly IPasswordHasher _passwordHasher;
    private readonly IJwtTokenService _jwtTokenService;
    private readonly IDateTimeProvider _dateTimeProvider;
    private readonly IEmailService _emailService;
    private readonly IConfiguration _configuration;
    private readonly IValidator<CreateManagerRequestDto> _createManagerValidator;
    private readonly IValidator<UpdateManagerRequestDto> _updateManagerValidator;
    private readonly IValidator<ProvisionTenantAccountRequestDto> _provisionTenantValidator;
    private readonly IValidator<UpdateProfileRequestDto> _updateProfileValidator;
    private readonly IValidator<ChangePasswordRequestDto> _changePasswordValidator;

    public UserService(
        IApplicationDbContext dbContext,
        ICurrentUserService currentUserService,
        IPasswordHasher passwordHasher,
        IJwtTokenService jwtTokenService,
        IDateTimeProvider dateTimeProvider,
        IEmailService emailService,
        IConfiguration configuration,
        IValidator<CreateManagerRequestDto> createManagerValidator,
        IValidator<UpdateManagerRequestDto> updateManagerValidator,
        IValidator<ProvisionTenantAccountRequestDto> provisionTenantValidator,
        IValidator<UpdateProfileRequestDto> updateProfileValidator,
        IValidator<ChangePasswordRequestDto> changePasswordValidator)
    {
        _dbContext = dbContext;
        _currentUserService = currentUserService;
        _passwordHasher = passwordHasher;
        _jwtTokenService = jwtTokenService;
        _dateTimeProvider = dateTimeProvider;
        _emailService = emailService;
        _configuration = configuration;
        _createManagerValidator = createManagerValidator;
        _updateManagerValidator = updateManagerValidator;
        _provisionTenantValidator = provisionTenantValidator;
        _updateProfileValidator = updateProfileValidator;
        _changePasswordValidator = changePasswordValidator;
    }

    public async Task<ManagerListResponseDto> GetManagersAsync(CancellationToken cancellationToken = default)
    {
        var buildings = await _dbContext.Buildings
            .IgnoreQueryFilters()
            .AsNoTracking()
            .Include(b => b.Manager)
            .Where(b => !b.IsDeleted)
            .OrderBy(b => b.Name)
            .ToListAsync(cancellationToken);

        var managers = await _dbContext.Users
            .IgnoreQueryFilters()
            .AsNoTracking()
            .Where(u => !u.IsDeleted && u.Role == UserRole.Manager)
            .OrderBy(u => u.FullName)
            .ToListAsync(cancellationToken);

        var buildingSummaries = buildings
            .Select(MapBuildingSummary)
            .ToList();

        var managerDtos = managers.Select(manager => new ManagerDto
        {
            Id = manager.Id,
            FullName = manager.FullName,
            Email = manager.Email,
            PhoneNumber = manager.PhoneNumber,
            Role = manager.Role.ToString().ToUpperInvariant(),
            IsActive = manager.IsActive,
            AssignedBuildings = buildingSummaries
                .Where(b => b.ManagerId == manager.Id)
                .ToList()
        }).ToList();

        return new ManagerListResponseDto
        {
            Managers = managerDtos,
            AvailableBuildings = buildingSummaries
        };
    }

    public async Task<ManagerDto> CreateManagerAsync(
        Guid ownerUserId,
        CreateManagerRequestDto request,
        CancellationToken cancellationToken = default)
    {
        await ValidateOrThrowAsync(_createManagerValidator, request, cancellationToken);

        var normalizedEmail = request.Email.Trim().ToLowerInvariant();
        var emailExists = await _dbContext.Users
            .IgnoreQueryFilters()
            .AnyAsync(u => !u.IsDeleted && u.Email.ToLower() == normalizedEmail, cancellationToken);

        if (emailExists)
        {
            throw new ConflictException($"Địa chỉ email \"{request.Email.Trim()}\" đã tồn tại trong hệ thống.");
        }

        var distinctBuildingIds = request.BuildingIds.Distinct().ToList();
        var targetBuildings = new List<Building>();

        if (distinctBuildingIds.Count > 0)
        {
            targetBuildings = await _dbContext.Buildings
                .IgnoreQueryFilters()
                .Where(b => !b.IsDeleted && distinctBuildingIds.Contains(b.Id))
                .ToListAsync(cancellationToken);

            if (targetBuildings.Count != distinctBuildingIds.Count)
            {
                throw new NotFoundException("Một hoặc nhiều dãy trọ được chọn không tồn tại.");
            }
        }

        var manager = new User
        {
            Id = Guid.CreateVersion7(),
            Email = normalizedEmail,
            PasswordHash = _passwordHasher.Hash(request.InitialPassword),
            FullName = request.FullName.Trim(),
            PhoneNumber = request.PhoneNumber.Trim(),
            Role = UserRole.Manager,
            IsActive = true
        };

        await _dbContext.Users.AddAsync(manager, cancellationToken);

        // Cập nhật phân quyền dãy phụ trách nguyên tử cùng transaction SaveChangesAsync (BR-14)
        foreach (var building in targetBuildings)
        {
            building.ManagerId = manager.Id;
        }

        await _dbContext.SaveChangesAsync(cancellationToken);

        return new ManagerDto
        {
            Id = manager.Id,
            FullName = manager.FullName,
            Email = manager.Email,
            PhoneNumber = manager.PhoneNumber,
            Role = manager.Role.ToString().ToUpperInvariant(),
            IsActive = manager.IsActive,
            AssignedBuildings = targetBuildings
                .OrderBy(b => b.Name)
                .Select(b => new BuildingSummaryDto
                {
                    Id = b.Id,
                    Name = b.Name,
                    Address = b.Address,
                    TotalRooms = b.TotalRooms,
                    ManagerId = manager.Id,
                    ManagerName = manager.FullName
                })
                .ToList()
        };
    }

    public async Task<ManagerDto> UpdateManagerAsync(
        Guid ownerUserId,
        Guid managerId,
        UpdateManagerRequestDto request,
        CancellationToken cancellationToken = default)
    {
        await ValidateOrThrowAsync(_updateManagerValidator, request, cancellationToken);

        var manager = await _dbContext.Users
            .IgnoreQueryFilters()
            .FirstOrDefaultAsync(
                u => !u.IsDeleted && u.Id == managerId && u.Role == UserRole.Manager,
                cancellationToken);

        if (manager is null)
        {
            throw new NotFoundException("Quản lý", managerId);
        }

        manager.FullName = request.FullName.Trim();
        manager.PhoneNumber = request.PhoneNumber.Trim();
        manager.IsActive = request.IsActive;

        if (!request.IsActive)
        {
            manager.RefreshTokenHash = null;
            manager.RefreshTokenExpiresAt = null;
        }

        var assignedBuildings = await ReassignManagerBuildingsInternalAsync(
            ownerUserId,
            manager,
            request.BuildingIds,
            cancellationToken);

        await _dbContext.SaveChangesAsync(cancellationToken);

        return BuildManagerDto(manager, assignedBuildings);
    }

    public async Task<ManagerDto> UpdateManagerBuildingsAsync(
        Guid ownerUserId,
        Guid managerId,
        UpdateManagerBuildingsRequestDto request,
        CancellationToken cancellationToken = default)
    {
        var manager = await _dbContext.Users
            .IgnoreQueryFilters()
            .FirstOrDefaultAsync(
                u => !u.IsDeleted && u.Id == managerId && u.Role == UserRole.Manager,
                cancellationToken);

        if (manager is null)
        {
            throw new NotFoundException("Quản lý", managerId);
        }

        var assignedBuildings = await ReassignManagerBuildingsInternalAsync(
            ownerUserId,
            manager,
            request.BuildingIds,
            cancellationToken);

        await _dbContext.SaveChangesAsync(cancellationToken);

        return BuildManagerDto(manager, assignedBuildings);
    }

    public async Task<ProvisionTenantAccountResponseDto> ProvisionTenantAccountAsync(
        ProvisionTenantAccountRequestDto request,
        CancellationToken cancellationToken = default)
    {
        await ValidateOrThrowAsync(_provisionTenantValidator, request, cancellationToken);

        var tenant = await _dbContext.Tenants
            .IgnoreQueryFilters()
            .Include(t => t.RepresentativeContracts.Where(c => !c.IsDeleted))
                .ThenInclude(c => c.Room)
            .Include(t => t.ContractMemberships)
                .ThenInclude(cm => cm.Contract)
                    .ThenInclude(c => c.Room)
            .FirstOrDefaultAsync(t => !t.IsDeleted && t.Id == request.TenantId, cancellationToken);

        if (tenant is null)
        {
            throw new NotFoundException("Khách thuê", request.TenantId);
        }

        // BR-14: Nếu Manager gọi, chỉ cho phép cấp tài khoản cho Tenant thuộc dãy mình phụ trách
        if (_currentUserService.IsManager)
        {
            var assignedBuildingIds = _currentUserService.AssignedBuildingIds;
            var tenantBuildingIds = tenant.RepresentativeContracts
                .Select(c => c.Room.BuildingId)
                .Concat(tenant.ContractMemberships
                    .Where(cm => !cm.Contract.IsDeleted)
                    .Select(cm => cm.Contract.Room.BuildingId))
                .Distinct()
                .ToList();

            var isWithinScope = tenantBuildingIds.Any(id => assignedBuildingIds.Contains(id));
            if (!isWithinScope)
            {
                throw new ForbiddenAccessException(
                    "Bạn chỉ được cấp tài khoản cho khách thuê thuộc dãy trọ mình được phân công.");
            }
        }

        if (tenant.UserId.HasValue)
        {
            throw new ConflictException("Hồ sơ khách thuê này đã được liên kết với một tài khoản trước đó.");
        }

        var normalizedEmail = request.Email.Trim().ToLowerInvariant();
        var emailExists = await _dbContext.Users
            .IgnoreQueryFilters()
            .AnyAsync(u => !u.IsDeleted && u.Email.ToLower() == normalizedEmail, cancellationToken);

        if (emailExists)
        {
            throw new ConflictException($"Địa chỉ email \"{request.Email.Trim()}\" đã tồn tại trong hệ thống.");
        }

        var now = _dateTimeProvider.NowOffset;
        var rawActivationToken = _jwtTokenService.GenerateSecureToken();
        var expiresAt = now.AddHours(BusinessRulesConstants.ActivationTokenExpiryHours);

        var user = new User
        {
            Id = Guid.CreateVersion7(),
            Email = normalizedEmail,
            // Sinh mật khẩu ngẫu nhiên hash BCrypt cho tới khi Tenant tự kích hoạt đặt mật khẩu mới
            PasswordHash = _passwordHasher.Hash(_jwtTokenService.GenerateSecureToken()),
            FullName = tenant.FullName,
            PhoneNumber = tenant.PhoneNumber,
            Role = UserRole.Tenant,
            IsActive = false,
            ActivationToken = _jwtTokenService.HashToken(rawActivationToken),
            ActivationTokenExpiresAt = expiresAt
        };

        await _dbContext.Users.AddAsync(user, cancellationToken);

        tenant.UserId = user.Id;
        tenant.Email = normalizedEmail;

        await _dbContext.SaveChangesAsync(cancellationToken);

        var frontendUrl = (_configuration["App:FrontendUrl"] ?? "http://localhost:3000").TrimEnd('/');
        var activationUrl = $"{frontendUrl}/activate?token={Uri.EscapeDataString(rawActivationToken)}";
        var (subject, htmlBody) = EmailTemplateBuilder.BuildAccountActivationEmail(
            tenant.FullName,
            activationUrl,
            expiresAt);

        await _emailService.SendEmailAsync(normalizedEmail, subject, htmlBody, isHtml: true, cancellationToken);

        return new ProvisionTenantAccountResponseDto
        {
            UserId = user.Id,
            TenantId = tenant.Id,
            Email = normalizedEmail,
            ActivationEmailSent = true
        };
    }

    public async Task<UserProfileDto> GetProfileAsync(
        Guid userId,
        CancellationToken cancellationToken = default)
    {
        var user = await _dbContext.Users
            .IgnoreQueryFilters()
            .AsNoTracking()
            .FirstOrDefaultAsync(u => !u.IsDeleted && u.Id == userId, cancellationToken);

        if (user is null)
        {
            throw new NotFoundException("Tài khoản", userId);
        }

        return MapProfileDto(user);
    }

    public async Task<UserProfileDto> UpdateProfileAsync(
        Guid userId,
        UpdateProfileRequestDto request,
        CancellationToken cancellationToken = default)
    {
        await ValidateOrThrowAsync(_updateProfileValidator, request, cancellationToken);

        var user = await _dbContext.Users
            .IgnoreQueryFilters()
            .Include(u => u.TenantProfile)
            .FirstOrDefaultAsync(u => !u.IsDeleted && u.Id == userId, cancellationToken);

        if (user is null)
        {
            throw new NotFoundException("Tài khoản", userId);
        }

        user.FullName = request.FullName.Trim();
        user.PhoneNumber = request.PhoneNumber.Trim();

        if (user.TenantProfile is { IsDeleted: false } tenant)
        {
            tenant.FullName = user.FullName;
            tenant.PhoneNumber = user.PhoneNumber;
        }

        await _dbContext.SaveChangesAsync(cancellationToken);
        return MapProfileDto(user);
    }

    public async Task ChangePasswordAsync(
        Guid userId,
        ChangePasswordRequestDto request,
        CancellationToken cancellationToken = default)
    {
        await ValidateOrThrowAsync(_changePasswordValidator, request, cancellationToken);

        var user = await _dbContext.Users
            .IgnoreQueryFilters()
            .FirstOrDefaultAsync(u => !u.IsDeleted && u.Id == userId, cancellationToken);

        if (user is null)
        {
            throw new NotFoundException("Tài khoản", userId);
        }

        if (!_passwordHasher.Verify(request.CurrentPassword, user.PasswordHash))
        {
            throw new BusinessRuleException("Mật khẩu hiện tại không chính xác.", "FR-48");
        }

        if (request.CurrentPassword == request.NewPassword)
        {
            throw new BusinessRuleException("Mật khẩu mới phải khác mật khẩu hiện tại.", "FR-48");
        }

        user.PasswordHash = _passwordHasher.Hash(request.NewPassword);
        await _dbContext.SaveChangesAsync(cancellationToken);
    }

    private async Task<List<Building>> ReassignManagerBuildingsInternalAsync(
        Guid ownerUserId,
        User manager,
        IReadOnlyList<Guid> requestedBuildingIds,
        CancellationToken cancellationToken)
    {
        var distinctIds = requestedBuildingIds.Distinct().ToHashSet();

        var allBuildings = await _dbContext.Buildings
            .IgnoreQueryFilters()
            .Where(b => !b.IsDeleted && (b.ManagerId == manager.Id || distinctIds.Contains(b.Id)))
            .ToListAsync(cancellationToken);

        var targetBuildings = allBuildings.Where(b => distinctIds.Contains(b.Id)).ToList();
        if (targetBuildings.Count != distinctIds.Count)
        {
            throw new NotFoundException("Một hoặc nhiều dãy trọ được chọn không tồn tại.");
        }

        // Các dãy bị gỡ khỏi Manager -> gán lại về Owner để bảo toàn FK Buildings.ManagerId không null
        foreach (var currentlyAssigned in allBuildings.Where(b => b.ManagerId == manager.Id && !distinctIds.Contains(b.Id)))
        {
            currentlyAssigned.ManagerId = ownerUserId;
        }

        foreach (var building in targetBuildings)
        {
            building.ManagerId = manager.Id;
        }

        return targetBuildings.OrderBy(b => b.Name).ToList();
    }

    private static BuildingSummaryDto MapBuildingSummary(Building building)
    {
        return new BuildingSummaryDto
        {
            Id = building.Id,
            Name = building.Name,
            Address = building.Address,
            TotalRooms = building.TotalRooms,
            ManagerId = building.ManagerId,
            ManagerName = building.Manager?.FullName ?? string.Empty
        };
    }

    private static ManagerDto BuildManagerDto(User manager, IEnumerable<Building> assignedBuildings)
    {
        return new ManagerDto
        {
            Id = manager.Id,
            FullName = manager.FullName,
            Email = manager.Email,
            PhoneNumber = manager.PhoneNumber,
            Role = manager.Role.ToString().ToUpperInvariant(),
            IsActive = manager.IsActive,
            AssignedBuildings = assignedBuildings.Select(b => new BuildingSummaryDto
            {
                Id = b.Id,
                Name = b.Name,
                Address = b.Address,
                TotalRooms = b.TotalRooms,
                ManagerId = manager.Id,
                ManagerName = manager.FullName
            }).ToList()
        };
    }

    private static UserProfileDto MapProfileDto(User user)
    {
        return new UserProfileDto
        {
            Id = user.Id,
            Email = user.Email,
            FullName = user.FullName,
            PhoneNumber = user.PhoneNumber,
            Role = user.Role.ToString().ToUpperInvariant(),
            UpdatedAt = user.UpdatedAt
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
