using FluentValidation;
using MBHMS.Application.Common.Interfaces;
using MBHMS.Application.Features.Auth.DTOs;
using MBHMS.Application.Features.Auth.Interfaces;
using MBHMS.Domain.Common;
using MBHMS.Domain.Constants;
using MBHMS.Domain.Entities;
using MBHMS.Domain.Enums;
using MBHMS.Domain.Exceptions;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using DomainValidationException = MBHMS.Domain.Exceptions.ValidationException;

namespace MBHMS.Infrastructure.Services;

public class AuthService : IAuthService
{
    private readonly IApplicationDbContext _dbContext;
    private readonly IPasswordHasher _passwordHasher;
    private readonly IJwtTokenService _jwtTokenService;
    private readonly IDateTimeProvider _dateTimeProvider;
    private readonly IValidator<LoginRequestDto> _loginValidator;
    private readonly ILogger<AuthService> _logger;

    public AuthService(
        IApplicationDbContext dbContext,
        IPasswordHasher passwordHasher,
        IJwtTokenService jwtTokenService,
        IDateTimeProvider dateTimeProvider,
        IValidator<LoginRequestDto> loginValidator,
        ILogger<AuthService> logger)
    {
        _dbContext = dbContext;
        _passwordHasher = passwordHasher;
        _jwtTokenService = jwtTokenService;
        _dateTimeProvider = dateTimeProvider;
        _loginValidator = loginValidator;
        _logger = logger;
    }

    public async Task<AuthSessionResult> LoginAsync(
        LoginRequestDto request,
        CancellationToken cancellationToken = default)
    {
        var validationResult = await _loginValidator.ValidateAsync(request, cancellationToken);
        if (!validationResult.IsValid)
        {
            var errors = validationResult.Errors
                .GroupBy(e => e.PropertyName)
                .ToDictionary(g => g.Key, g => g.Select(e => e.ErrorMessage).ToArray());

            throw new DomainValidationException(errors);
        }

        var normalizedEmail = request.Email.Trim().ToLowerInvariant();
        var now = _dateTimeProvider.NowOffset;

        // Dùng IgnoreQueryFilters cho luồng xác thực ban đầu khi chưa có JWT (tuân thủ AppDbContext §IgnoreQueryFilters)
        var user = await _dbContext.Users
            .IgnoreQueryFilters()
            .Include(u => u.ManagedBuildings.Where(b => !b.IsDeleted))
            .Include(u => u.TenantProfile)
            .FirstOrDefaultAsync(u => !u.IsDeleted && u.Email.ToLower() == normalizedEmail, cancellationToken);

        if (user is null)
        {
            throw new UnauthorizedAccessException("Email hoặc mật khẩu không đúng.");
        }

        // NOTE-02: Kiểm tra trạng thái khóa tạm thời do nhập sai nhiều lần
        if (user.LockoutEndAt.HasValue && user.LockoutEndAt.Value > now)
        {
            var remainingMinutes = Math.Max(1, (int)Math.Ceiling((user.LockoutEndAt.Value - now).TotalMinutes));
            throw new AccountLockedException(user.LockoutEndAt.Value, remainingMinutes);
        }

        // Hết hạn khóa cũ -> reset bộ đếm trước khi kiểm tra lại
        if (user.LockoutEndAt.HasValue && user.LockoutEndAt.Value <= now)
        {
            user.LockoutEndAt = null;
            user.FailedLoginAttempts = 0;
        }

        // Kiểm tra mật khẩu bằng BCrypt (NFR-04 / NOTE-04)
        var isPasswordValid = _passwordHasher.Verify(request.Password, user.PasswordHash);
        if (!isPasswordValid)
        {
            user.FailedLoginAttempts += 1;

            if (user.FailedLoginAttempts >= BusinessRulesConstants.MaxFailedLoginAttempts)
            {
                user.LockoutEndAt = now.AddMinutes(BusinessRulesConstants.AccountLockoutMinutes);
                await _dbContext.SaveChangesAsync(cancellationToken);

                _logger.LogWarning(
                    "Bảo mật [NOTE-02]: Tài khoản {UserId} ({Email}) đã bị tạm khóa {Minutes} phút sau {Attempts} lần đăng nhập sai liên tiếp.",
                    user.Id,
                    user.Email,
                    BusinessRulesConstants.AccountLockoutMinutes,
                    user.FailedLoginAttempts);

                throw new AccountLockedException(
                    user.LockoutEndAt.Value,
                    BusinessRulesConstants.AccountLockoutMinutes);
            }

            await _dbContext.SaveChangesAsync(cancellationToken);
            throw new UnauthorizedAccessException("Email hoặc mật khẩu không đúng.");
        }

        // Kiểm tra trạng thái kích hoạt (FR-44 / FR-45)
        if (!user.IsActive)
        {
            throw new UnauthorizedAccessException("Tài khoản chưa được kích hoạt hoặc đang tạm khóa.");
        }

        // Đăng nhập thành công -> reset bộ đếm sai & cấp JWT + Refresh Token
        user.FailedLoginAttempts = 0;
        user.LockoutEndAt = null;

        return await IssueSessionAsync(user, request.RememberMe, now, cancellationToken);
    }

    public async Task<AuthSessionResult> RefreshAsync(
        string? rawRefreshToken,
        CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(rawRefreshToken))
        {
            throw new UnauthorizedAccessException("Phiên đăng nhập không hợp lệ hoặc đã hết hạn. Vui lòng đăng nhập lại.");
        }

        var tokenHash = _jwtTokenService.HashToken(rawRefreshToken);
        var now = _dateTimeProvider.NowOffset;

        var user = await _dbContext.Users
            .IgnoreQueryFilters()
            .Include(u => u.ManagedBuildings.Where(b => !b.IsDeleted))
            .Include(u => u.TenantProfile)
            .FirstOrDefaultAsync(
                u => !u.IsDeleted && u.RefreshTokenHash == tokenHash,
                cancellationToken);

        if (user is null
            || !user.IsActive
            || !user.RefreshTokenExpiresAt.HasValue
            || user.RefreshTokenExpiresAt.Value <= now)
        {
            throw new UnauthorizedAccessException("Phiên đăng nhập đã hết hạn. Vui lòng đăng nhập lại.");
        }

        // Bảo toàn tính chất Remember Me (nếu hạn cũ còn dài hơn SessionRefreshTokenHours => persistent)
        var isPersistent = (user.RefreshTokenExpiresAt.Value - now).TotalHours > BusinessRulesConstants.SessionRefreshTokenHours;
        return await IssueSessionAsync(user, isPersistent, now, cancellationToken);
    }

    public async Task LogoutAsync(
        Guid? currentUserId,
        string? rawRefreshToken,
        CancellationToken cancellationToken = default)
    {
        User? user = null;

        if (currentUserId.HasValue)
        {
            user = await _dbContext.Users
                .IgnoreQueryFilters()
                .FirstOrDefaultAsync(u => !u.IsDeleted && u.Id == currentUserId.Value, cancellationToken);
        }
        else if (!string.IsNullOrWhiteSpace(rawRefreshToken))
        {
            var tokenHash = _jwtTokenService.HashToken(rawRefreshToken);
            user = await _dbContext.Users
                .IgnoreQueryFilters()
                .FirstOrDefaultAsync(u => !u.IsDeleted && u.RefreshTokenHash == tokenHash, cancellationToken);
        }

        if (user is null)
        {
            return;
        }

        user.RefreshTokenHash = null;
        user.RefreshTokenExpiresAt = null;
        await _dbContext.SaveChangesAsync(cancellationToken);
    }

    public async Task<AuthUserDto> GetCurrentUserAsync(
        Guid userId,
        CancellationToken cancellationToken = default)
    {
        var user = await _dbContext.Users
            .IgnoreQueryFilters()
            .AsNoTracking()
            .Include(u => u.ManagedBuildings.Where(b => !b.IsDeleted))
            .Include(u => u.TenantProfile)
            .FirstOrDefaultAsync(u => !u.IsDeleted && u.Id == userId, cancellationToken);

        if (user is null || !user.IsActive)
        {
            throw new UnauthorizedAccessException("Tài khoản không tồn tại hoặc đã bị vô hiệu hóa.");
        }

        var buildingIds = await ResolveBuildingIdsAsync(user, cancellationToken);
        return MapUserDto(user, buildingIds);
    }

    private async Task<AuthSessionResult> IssueSessionAsync(
        User user,
        bool rememberMe,
        DateTimeOffset now,
        CancellationToken cancellationToken)
    {
        var buildingIds = await ResolveBuildingIdsAsync(user, cancellationToken);
        var (accessToken, expiresIn) = _jwtTokenService.GenerateAccessToken(user, buildingIds);

        var rawRefreshToken = _jwtTokenService.GenerateSecureToken();
        var refreshTokenExpiresAt = rememberMe
            ? now.AddDays(BusinessRulesConstants.RememberMeRefreshTokenDays)
            : now.AddHours(BusinessRulesConstants.SessionRefreshTokenHours);

        user.RefreshTokenHash = _jwtTokenService.HashToken(rawRefreshToken);
        user.RefreshTokenExpiresAt = refreshTokenExpiresAt;
        await _dbContext.SaveChangesAsync(cancellationToken);

        return new AuthSessionResult
        {
            Response = new AuthResponseDto
            {
                AccessToken = accessToken,
                TokenType = "Bearer",
                ExpiresIn = expiresIn,
                User = MapUserDto(user, buildingIds)
            },
            RawRefreshToken = rawRefreshToken,
            RefreshTokenExpiresAt = refreshTokenExpiresAt,
            IsPersistent = rememberMe
        };
    }

    private async Task<IReadOnlyList<Guid>> ResolveBuildingIdsAsync(
        User user,
        CancellationToken cancellationToken)
    {
        if (user.Role == UserRole.Owner)
        {
            return await _dbContext.Buildings
                .IgnoreQueryFilters()
                .AsNoTracking()
                .Where(b => !b.IsDeleted)
                .OrderBy(b => b.Name)
                .Select(b => b.Id)
                .ToListAsync(cancellationToken);
        }

        if (user.Role == UserRole.Manager)
        {
            return user.ManagedBuildings
                .Where(b => !b.IsDeleted)
                .OrderBy(b => b.Name)
                .Select(b => b.Id)
                .ToList();
        }

        return Array.Empty<Guid>();
    }

    private static AuthUserDto MapUserDto(User user, IReadOnlyList<Guid> buildingIds)
    {
        var tenantId = user.TenantProfile is { IsDeleted: false } tenant
            ? tenant.Id
            : (Guid?)null;

        return new AuthUserDto
        {
            Id = user.Id,
            Email = user.Email,
            FullName = user.FullName,
            PhoneNumber = user.PhoneNumber,
            Role = user.Role.ToString().ToUpperInvariant(),
            BuildingIds = buildingIds,
            TenantId = tenantId
        };
    }
}
