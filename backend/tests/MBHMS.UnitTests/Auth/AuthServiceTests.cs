using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using System.Text;
using System.Text.Json;
using MBHMS.Application.Common.Interfaces;
using MBHMS.Application.Features.Auth.DTOs;
using MBHMS.Application.Features.Auth.Validators;
using MBHMS.Domain.Common;
using MBHMS.Domain.Constants;
using MBHMS.Domain.Entities;
using MBHMS.Domain.Enums;
using MBHMS.Domain.Exceptions;
using MBHMS.Infrastructure.Persistence;
using MBHMS.Infrastructure.Persistence.Interceptors;
using MBHMS.Infrastructure.Security;
using MBHMS.Infrastructure.Services;
using MBHMS.WebApi.Services;
using Microsoft.AspNetCore.Http;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.IdentityModel.Tokens;
using Xunit;

namespace MBHMS.UnitTests.Auth;

public class AuthServiceTests
{
    private const string TestSecret = "unit_test_super_secret_jwt_key_at_least_32_characters_long_2026";
    private const string TestIssuer = "MBHMS.WebApi";
    private const string TestAudience = "MBHMS.Client";

    private sealed class FakeDateTimeProvider : IDateTimeProvider
    {
        public DateTimeOffset Current { get; set; } = new(2026, 12, 18, 9, 0, 0, TimeSpan.FromHours(7));
        public DateTime Now => Current.DateTime;
        public DateTimeOffset NowOffset => Current;
        public DateTime UtcNow => Current.UtcDateTime;
        public DateOnly Today => DateOnly.FromDateTime(Current.DateTime);
    }

    private static IConfiguration BuildTestConfig()
    {
        return new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["Jwt:Secret"] = TestSecret,
                ["Jwt:Issuer"] = TestIssuer,
                ["Jwt:Audience"] = TestAudience,
                ["Jwt:AccessTokenMinutes"] = "60"
            })
            .Build();
    }

    private static AppDbContext CreateInMemoryDb(string dbName, IDateTimeProvider dateTimeProvider)
    {
        var options = new DbContextOptionsBuilder<AppDbContext>()
            .UseInMemoryDatabase(dbName)
            .Options;
        return new AppDbContext(options, new AuditableEntitySaveChangesInterceptor(dateTimeProvider));
    }

    private sealed class NoOpEmailService : IEmailService
    {
        public Task SendEmailAsync(string to, string subject, string body, bool isHtml = true, CancellationToken cancellationToken = default)
            => Task.CompletedTask;

        public Task SendEmailWithAttachmentAsync(string to, string subject, string body, byte[] attachmentBytes, string attachmentFileName, CancellationToken cancellationToken = default)
            => Task.CompletedTask;
    }

    private static AuthService CreateAuthService(
        AppDbContext dbContext,
        FakeDateTimeProvider dateTimeProvider)
    {
        var config = BuildTestConfig();
        return new AuthService(
            dbContext,
            new BcryptPasswordHasher(),
            new JwtTokenService(config, dateTimeProvider),
            dateTimeProvider,
            new NoOpEmailService(),
            config,
            new LoginRequestValidator(),
            new ActivateAccountRequestValidator(),
            new ForgotPasswordRequestValidator(),
            new ResetPasswordRequestValidator(),
            NullLogger<AuthService>.Instance);
    }

    [Fact]
    public void BcryptPasswordHasher_UsesUniqueSaltsAndWorkFactorAtLeast11_NOTE04()
    {
        var hasher = new BcryptPasswordHasher();
        const string plainPassword = "Owner@2026!Secure";

        var hash1 = hasher.Hash(plainPassword);
        var hash2 = hasher.Hash(plainPassword);

        Assert.NotEqual(plainPassword, hash1);
        Assert.NotEqual(hash1, hash2); // Khác salt ngẫu nhiên mỗi lần băm
        Assert.Contains($"${BusinessRulesConstants.BcryptWorkFactor}$", hash1);
        Assert.True(hasher.Verify(plainPassword, hash1));
        Assert.True(hasher.Verify(plainPassword, hash2));
        Assert.False(hasher.Verify("WrongPassword@123", hash1));
    }

    [Fact]
    public async Task LoginAsync_OwnerValidCredentials_ReturnsCryptographicallyValidJwtWithoutPasswordHash()
    {
        var dbName = Guid.NewGuid().ToString();
        var clock = new FakeDateTimeProvider();
        var hasher = new BcryptPasswordHasher();

        await using var db = CreateInMemoryDb(dbName, clock);
        var buildingA = new Building { Id = Guid.NewGuid(), Name = "Dãy A", Address = "Thủ Đức", TotalRooms = 24 };
        var buildingB = new Building { Id = Guid.NewGuid(), Name = "Dãy B", Address = "Thủ Đức", TotalRooms = 20 };
        var owner = new User
        {
            Id = Guid.NewGuid(),
            Email = "lan.owner@mbhms.vn",
            PasswordHash = hasher.Hash("Owner@2026!"),
            FullName = "Nguyễn Thị Lan",
            PhoneNumber = "0909123456",
            Role = UserRole.Owner,
            IsActive = true
        };
        db.Buildings.AddRange(buildingA, buildingB);
        db.Users.Add(owner);
        await db.SaveChangesAsync();

        var service = CreateAuthService(db, clock);
        var result = await service.LoginAsync(new LoginRequestDto
        {
            Email = "LAN.OWNER@MBHMS.VN",
            Password = "Owner@2026!",
            RememberMe = false
        });

        Assert.Equal("Bearer", result.Response.TokenType);
        Assert.Equal(3600, result.Response.ExpiresIn);
        Assert.Equal("OWNER", result.Response.User.Role);
        Assert.Equal(2, result.Response.User.BuildingIds.Count);
        Assert.Null(result.Response.User.TenantId);

        // Kiểm chứng JWT sinh ra vượt qua xác thực chữ ký chuẩn ASP.NET Core JwtBearer
        var tokenHandler = new JwtSecurityTokenHandler { MapInboundClaims = false };
        var principal = tokenHandler.ValidateToken(
            result.Response.AccessToken,
            new TokenValidationParameters
            {
                ValidateIssuer = true,
                ValidateAudience = true,
                ValidateLifetime = false, // Sử dụng clock giả lập trong Unit Test
                ValidateIssuerSigningKey = true,
                ValidIssuer = TestIssuer,
                ValidAudience = TestAudience,
                IssuerSigningKey = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(TestSecret)),
                RoleClaimType = "role",
                NameClaimType = "sub"
            },
            out _);

        Assert.Equal(owner.Id.ToString(), principal.FindFirstValue("sub"));
        Assert.Equal("OWNER", principal.FindFirstValue("role"));
        Assert.Equal(owner.Email, principal.FindFirstValue("email"));

        // Đảm bảo tuyệt đối không rò rỉ PasswordHash trong DTO JSON (NOTE-04)
        var serializedDto = JsonSerializer.Serialize(result.Response);
        Assert.DoesNotContain("passwordHash", serializedDto, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain(owner.PasswordHash, serializedDto, StringComparison.Ordinal);
    }

    [Fact]
    public async Task LoginAsync_Manager_EmbedsOnlyAssignedBuildingIdsInJwt_BR14()
    {
        var dbName = Guid.NewGuid().ToString();
        var clock = new FakeDateTimeProvider();
        var hasher = new BcryptPasswordHasher();

        await using var db = CreateInMemoryDb(dbName, clock);
        var managerId = Guid.NewGuid();
        var buildingA = new Building { Id = Guid.NewGuid(), Name = "Dãy A", Address = "Thủ Đức", TotalRooms = 24, ManagerId = managerId };
        var buildingB = new Building { Id = Guid.NewGuid(), Name = "Dãy B", Address = "Thủ Đức", TotalRooms = 20, ManagerId = Guid.NewGuid() };
        var manager = new User
        {
            Id = managerId,
            Email = "bao.manager@mbhms.vn",
            PasswordHash = hasher.Hash("Manager@2026!"),
            FullName = "Trần Quốc Bảo",
            PhoneNumber = "0912345678",
            Role = UserRole.Manager,
            IsActive = true
        };
        db.Users.Add(manager);
        db.Buildings.AddRange(buildingA, buildingB);
        await db.SaveChangesAsync();

        var service = CreateAuthService(db, clock);
        var result = await service.LoginAsync(new LoginRequestDto
        {
            Email = "bao.manager@mbhms.vn",
            Password = "Manager@2026!"
        });

        Assert.Equal("MANAGER", result.Response.User.Role);
        Assert.Single(result.Response.User.BuildingIds);
        Assert.Contains(buildingA.Id, result.Response.User.BuildingIds);
        Assert.DoesNotContain(buildingB.Id, result.Response.User.BuildingIds);

        // Xác minh CurrentUserService đọc đúng building_ids từ chính JWT đã ký
        var tokenHandler = new JwtSecurityTokenHandler { MapInboundClaims = false };
        var principal = tokenHandler.ValidateToken(
            result.Response.AccessToken,
            new TokenValidationParameters
            {
                ValidateIssuer = true,
                ValidateAudience = true,
                ValidateLifetime = false,
                ValidateIssuerSigningKey = true,
                ValidIssuer = TestIssuer,
                ValidAudience = TestAudience,
                IssuerSigningKey = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(TestSecret)),
                RoleClaimType = "role",
                NameClaimType = "sub"
            },
            out _);

        var httpContext = new DefaultHttpContext { User = principal };
        var currentUser = new CurrentUserService(new HttpContextAccessor { HttpContext = httpContext });

        Assert.True(currentUser.IsManager);
        Assert.Equal(managerId, currentUser.UserId);
        Assert.Single(currentUser.AssignedBuildingIds);
        Assert.Contains(buildingA.Id, currentUser.AssignedBuildingIds);
    }

    [Fact]
    public async Task LoginAsync_Tenant_ReturnsLinkedTenantId()
    {
        var dbName = Guid.NewGuid().ToString();
        var clock = new FakeDateTimeProvider();
        var hasher = new BcryptPasswordHasher();

        await using var db = CreateInMemoryDb(dbName, clock);
        var userId = Guid.NewGuid();
        var tenantId = Guid.NewGuid();
        db.Users.Add(new User
        {
            Id = userId,
            Email = "minh.sv@mbhms.vn",
            PasswordHash = hasher.Hash("Tenant@2026!"),
            FullName = "Nguyễn Văn Minh",
            PhoneNumber = "0988111222",
            Role = UserRole.Tenant,
            IsActive = true
        });
        db.Tenants.Add(new Tenant
        {
            Id = tenantId,
            UserId = userId,
            FullName = "Nguyễn Văn Minh",
            IdentityNumber = "079204001234",
            PhoneNumber = "0988111222"
        });
        await db.SaveChangesAsync();

        var service = CreateAuthService(db, clock);
        var result = await service.LoginAsync(new LoginRequestDto
        {
            Email = "minh.sv@mbhms.vn",
            Password = "Tenant@2026!"
        });

        Assert.Equal("TENANT", result.Response.User.Role);
        Assert.Equal(tenantId, result.Response.User.TenantId);
        Assert.Empty(result.Response.User.BuildingIds);
    }

    [Fact]
    public async Task LoginAsync_WrongPasswordBeforeThreshold_IncrementsAndResetsOnValidLogin_NOTE02()
    {
        var dbName = Guid.NewGuid().ToString();
        var clock = new FakeDateTimeProvider();
        var hasher = new BcryptPasswordHasher();

        await using var db = CreateInMemoryDb(dbName, clock);
        var user = new User
        {
            Id = Guid.NewGuid(),
            Email = "owner@mbhms.vn",
            PasswordHash = hasher.Hash("Correct@2026!"),
            FullName = "Chủ trọ",
            PhoneNumber = "0909123456",
            Role = UserRole.Owner,
            IsActive = true
        };
        db.Users.Add(user);
        await db.SaveChangesAsync();

        var service = CreateAuthService(db, clock);

        for (var i = 1; i <= 3; i++)
        {
            await Assert.ThrowsAsync<UnauthorizedAccessException>(() =>
                service.LoginAsync(new LoginRequestDto { Email = "owner@mbhms.vn", Password = "WrongPassword" }));
        }

        var trackedAfterFails = await db.Users.IgnoreQueryFilters().FirstAsync(u => u.Id == user.Id);
        Assert.Equal(3, trackedAfterFails.FailedLoginAttempts);
        Assert.Null(trackedAfterFails.LockoutEndAt);

        // Đăng nhập đúng trước lần thứ 5 -> tự động reset bộ đếm về 0
        await service.LoginAsync(new LoginRequestDto { Email = "owner@mbhms.vn", Password = "Correct@2026!" });
        var trackedAfterSuccess = await db.Users.IgnoreQueryFilters().FirstAsync(u => u.Id == user.Id);
        Assert.Equal(0, trackedAfterSuccess.FailedLoginAttempts);
        Assert.Null(trackedAfterSuccess.LockoutEndAt);
    }

    [Fact]
    public async Task LoginAsync_FiveConsecutiveFailures_LocksAccountFor15Minutes_NOTE02()
    {
        var dbName = Guid.NewGuid().ToString();
        var clock = new FakeDateTimeProvider();
        var hasher = new BcryptPasswordHasher();

        await using var db = CreateInMemoryDb(dbName, clock);
        var user = new User
        {
            Id = Guid.NewGuid(),
            Email = "locked@mbhms.vn",
            PasswordHash = hasher.Hash("Correct@2026!"),
            FullName = "Người dùng",
            PhoneNumber = "0909000111",
            Role = UserRole.Manager,
            IsActive = true
        };
        db.Users.Add(user);
        await db.SaveChangesAsync();

        var service = CreateAuthService(db, clock);

        // 4 lần sai đầu -> 401
        for (var i = 0; i < 4; i++)
        {
            await Assert.ThrowsAsync<UnauthorizedAccessException>(() =>
                service.LoginAsync(new LoginRequestDto { Email = "locked@mbhms.vn", Password = "Wrong" }));
        }

        // Lần sai thứ 5 -> 423 Locked 15 phút
        var lockedEx = await Assert.ThrowsAsync<AccountLockedException>(() =>
            service.LoginAsync(new LoginRequestDto { Email = "locked@mbhms.vn", Password = "Wrong" }));
        Assert.Equal(BusinessRulesConstants.AccountLockoutMinutes, lockedEx.RemainingMinutes);
        Assert.Equal(clock.NowOffset.AddMinutes(15), lockedEx.LockoutEndAt);

        // Trong thời gian khóa, nhập ĐÚNG mật khẩu vẫn bị chặn 423
        clock.Current = clock.Current.AddMinutes(5);
        var stillLockedEx = await Assert.ThrowsAsync<AccountLockedException>(() =>
            service.LoginAsync(new LoginRequestDto { Email = "locked@mbhms.vn", Password = "Correct@2026!" }));
        Assert.Equal(10, stillLockedEx.RemainingMinutes);

        // Sau khi hết 15 phút -> cho phép đăng nhập lại và reset bộ đếm
        clock.Current = clock.Current.AddMinutes(11);
        var unlockedResult = await service.LoginAsync(new LoginRequestDto
        {
            Email = "locked@mbhms.vn",
            Password = "Correct@2026!"
        });
        Assert.False(string.IsNullOrWhiteSpace(unlockedResult.Response.AccessToken));
        var updatedUser = await db.Users.IgnoreQueryFilters().FirstAsync(u => u.Id == user.Id);
        Assert.Equal(0, updatedUser.FailedLoginAttempts);
        Assert.Null(updatedUser.LockoutEndAt);
    }

    [Fact]
    public async Task LoginAsync_InactiveUser_ThrowsUnauthorizedAccessException()
    {
        var dbName = Guid.NewGuid().ToString();
        var clock = new FakeDateTimeProvider();
        var hasher = new BcryptPasswordHasher();

        await using var db = CreateInMemoryDb(dbName, clock);
        db.Users.Add(new User
        {
            Id = Guid.NewGuid(),
            Email = "pending.tenant@mbhms.vn",
            PasswordHash = hasher.Hash("Tenant@2026!"),
            FullName = "Chưa kích hoạt",
            PhoneNumber = "0909333444",
            Role = UserRole.Tenant,
            IsActive = false
        });
        await db.SaveChangesAsync();

        var service = CreateAuthService(db, clock);
        var ex = await Assert.ThrowsAsync<UnauthorizedAccessException>(() =>
            service.LoginAsync(new LoginRequestDto { Email = "pending.tenant@mbhms.vn", Password = "Tenant@2026!" }));

        Assert.Contains("chưa được kích hoạt", ex.Message, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public async Task LoginAsync_RememberMeTrueVsFalse_SetsDifferentRefreshExpiryAndPersistence_NOTE01()
    {
        var dbName = Guid.NewGuid().ToString();
        var clock = new FakeDateTimeProvider();
        var hasher = new BcryptPasswordHasher();

        await using var db = CreateInMemoryDb(dbName, clock);
        db.Users.Add(new User
        {
            Id = Guid.NewGuid(),
            Email = "remember@mbhms.vn",
            PasswordHash = hasher.Hash("Owner@2026!"),
            FullName = "Chủ trọ",
            PhoneNumber = "0909123456",
            Role = UserRole.Owner,
            IsActive = true
        });
        await db.SaveChangesAsync();

        var service = CreateAuthService(db, clock);

        var sessionShort = await service.LoginAsync(new LoginRequestDto
        {
            Email = "remember@mbhms.vn",
            Password = "Owner@2026!",
            RememberMe = false
        });
        Assert.False(sessionShort.IsPersistent);
        Assert.Equal(clock.NowOffset.AddHours(BusinessRulesConstants.SessionRefreshTokenHours), sessionShort.RefreshTokenExpiresAt);

        var sessionRemembered = await service.LoginAsync(new LoginRequestDto
        {
            Email = "remember@mbhms.vn",
            Password = "Owner@2026!",
            RememberMe = true
        });
        Assert.True(sessionRemembered.IsPersistent);
        Assert.Equal(clock.NowOffset.AddDays(BusinessRulesConstants.RememberMeRefreshTokenDays), sessionRemembered.RefreshTokenExpiresAt);
    }

    [Fact]
    public async Task RefreshAndLogout_RotatesRefreshTokenAndRevokesSession_NOTE01_NOTE03()
    {
        var dbName = Guid.NewGuid().ToString();
        var clock = new FakeDateTimeProvider();
        var hasher = new BcryptPasswordHasher();

        await using var db = CreateInMemoryDb(dbName, clock);
        var userId = Guid.NewGuid();
        db.Users.Add(new User
        {
            Id = userId,
            Email = "refresh@mbhms.vn",
            PasswordHash = hasher.Hash("Owner@2026!"),
            FullName = "Chủ trọ",
            PhoneNumber = "0909123456",
            Role = UserRole.Owner,
            IsActive = true
        });
        await db.SaveChangesAsync();

        var service = CreateAuthService(db, clock);

        var loginSession = await service.LoginAsync(new LoginRequestDto
        {
            Email = "refresh@mbhms.vn",
            Password = "Owner@2026!",
            RememberMe = true
        });

        // Refresh xoay vòng token mới
        clock.Current = clock.Current.AddMinutes(30);
        var rotatedSession = await service.RefreshAsync(loginSession.RawRefreshToken);
        Assert.NotEqual(loginSession.RawRefreshToken, rotatedSession.RawRefreshToken);
        Assert.True(rotatedSession.IsPersistent);

        // Token cũ lập tức không còn hiệu lực
        await Assert.ThrowsAsync<UnauthorizedAccessException>(() =>
            service.RefreshAsync(loginSession.RawRefreshToken));

        // Logout thu hồi hoàn toàn phiên hiện tại
        await service.LogoutAsync(userId, rotatedSession.RawRefreshToken);
        await Assert.ThrowsAsync<UnauthorizedAccessException>(() =>
            service.RefreshAsync(rotatedSession.RawRefreshToken));

        var userInDb = await db.Users.IgnoreQueryFilters().FirstAsync(u => u.Id == userId);
        Assert.Null(userInDb.RefreshTokenHash);
        Assert.Null(userInDb.RefreshTokenExpiresAt);
    }

    [Fact]
    public async Task LoginAsync_InvalidEmailFormat_ThrowsDomainValidationException()
    {
        var dbName = Guid.NewGuid().ToString();
        var clock = new FakeDateTimeProvider();

        await using var db = CreateInMemoryDb(dbName, clock);
        var service = CreateAuthService(db, clock);

        await Assert.ThrowsAsync<MBHMS.Domain.Exceptions.ValidationException>(() =>
            service.LoginAsync(new LoginRequestDto { Email = "khong-phai-email", Password = "123" }));
    }
}
