using System.Net;
using System.Reflection;
using System.Security.Claims;
using System.Text.RegularExpressions;
using MBHMS.Application.Common.Interfaces;
using MBHMS.Application.Features.Auth.DTOs;
using MBHMS.Application.Features.Auth.Validators;
using MBHMS.Application.Features.Users.DTOs;
using MBHMS.Application.Features.Users.Validators;
using MBHMS.Domain.Common;
using MBHMS.Domain.Constants;
using MBHMS.Domain.Entities;
using MBHMS.Domain.Enums;
using MBHMS.Domain.Exceptions;
using MBHMS.Infrastructure.Persistence;
using MBHMS.Infrastructure.Persistence.Interceptors;
using MBHMS.Infrastructure.Security;
using MBHMS.Infrastructure.Services;
using MBHMS.WebApi.Controllers;
using Microsoft.AspNetCore.Authorization;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;
using Xunit;

namespace MBHMS.UnitTests.Users;

public class UserManagementTests
{
    private const string TestSecret = "unit_test_super_secret_jwt_key_at_least_32_characters_long_2026";

    private sealed class FakeDateTimeProvider : IDateTimeProvider
    {
        public DateTimeOffset Current { get; set; } = new(2026, 12, 18, 10, 0, 0, TimeSpan.FromHours(7));
        public DateTime Now => Current.DateTime;
        public DateTimeOffset NowOffset => Current;
        public DateTime UtcNow => Current.UtcDateTime;
        public DateOnly Today => DateOnly.FromDateTime(Current.DateTime);
    }

    private sealed class FakeCurrentUserService : ICurrentUserService
    {
        public Guid? UserId { get; init; }
        public string? Email { get; init; }
        public UserRole? Role { get; init; }
        public IReadOnlyList<Guid> AssignedBuildingIds { get; init; } = Array.Empty<Guid>();
        public bool IsAuthenticated => UserId.HasValue && Role.HasValue;
        public bool IsOwner => IsAuthenticated && Role == UserRole.Owner;
        public bool IsManager => IsAuthenticated && Role == UserRole.Manager;
        public bool IsTenant => IsAuthenticated && Role == UserRole.Tenant;
    }

    private sealed record CapturedEmail(string To, string Subject, string Body);

    private sealed class FakeEmailService : IEmailService
    {
        public List<CapturedEmail> SentEmails { get; } = new();

        public Task SendEmailAsync(string to, string subject, string body, bool isHtml = true, CancellationToken cancellationToken = default)
        {
            SentEmails.Add(new CapturedEmail(to, subject, body));
            return Task.CompletedTask;
        }

        public Task SendEmailWithAttachmentAsync(string to, string subject, string body, byte[] attachmentBytes, string attachmentFileName, CancellationToken cancellationToken = default)
        {
            SentEmails.Add(new CapturedEmail(to, subject, body));
            return Task.CompletedTask;
        }
    }

    private sealed class StubHttpMessageHandler : HttpMessageHandler
    {
        public HttpRequestMessage? LastRequest { get; private set; }
        public string? LastRequestBody { get; private set; }

        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            LastRequest = request;
            if (request.Content != null)
            {
                LastRequestBody = await request.Content.ReadAsStringAsync(cancellationToken);
            }

            return new HttpResponseMessage(HttpStatusCode.OK)
            {
                Content = new StringContent("{\"id\":\"email_test_123\"}")
            };
        }
    }

    private static IConfiguration BuildConfig(Dictionary<string, string?>? extra = null)
    {
        var values = new Dictionary<string, string?>
        {
            ["Jwt:Secret"] = TestSecret,
            ["Jwt:Issuer"] = "MBHMS.WebApi",
            ["Jwt:Audience"] = "MBHMS.Client",
            ["App:FrontendUrl"] = "http://localhost:3000"
        };

        if (extra != null)
        {
            foreach (var kv in extra)
            {
                values[kv.Key] = kv.Value;
            }
        }

        return new ConfigurationBuilder().AddInMemoryCollection(values).Build();
    }

    private static AppDbContext CreateDb(string dbName, IDateTimeProvider clock)
    {
        var options = new DbContextOptionsBuilder<AppDbContext>()
            .UseInMemoryDatabase(dbName)
            .Options;
        return new AppDbContext(options, new AuditableEntitySaveChangesInterceptor(clock));
    }

    private static UserService CreateUserService(
        AppDbContext db,
        ICurrentUserService currentUser,
        FakeDateTimeProvider clock,
        FakeEmailService emailService)
    {
        var config = BuildConfig();
        return new UserService(
            db,
            currentUser,
            new BcryptPasswordHasher(),
            new JwtTokenService(config, clock),
            clock,
            emailService,
            config,
            new CreateManagerRequestValidator(),
            new UpdateManagerRequestValidator(),
            new ProvisionTenantAccountRequestValidator(),
            new UpdateProfileRequestValidator(),
            new ChangePasswordRequestValidator());
    }

    private static AuthService CreateAuthService(
        AppDbContext db,
        FakeDateTimeProvider clock,
        FakeEmailService emailService)
    {
        var config = BuildConfig();
        return new AuthService(
            db,
            new BcryptPasswordHasher(),
            new JwtTokenService(config, clock),
            clock,
            emailService,
            config,
            new LoginRequestValidator(),
            new ActivateAccountRequestValidator(),
            new ForgotPasswordRequestValidator(),
            new ResetPasswordRequestValidator(),
            NullLogger<AuthService>.Instance);
    }

    [Fact]
    public async Task CreateManagerEndpoint_OwnerOnlyPolicy_BlocksManagerAndTenantWithForbidden_NFR05()
    {
        // Kiểm tra attribute [Authorize(Policy = "OwnerOnly")] gắn chặt trên UsersController.CreateManager
        var method = typeof(UsersController).GetMethod(nameof(UsersController.CreateManager));
        Assert.NotNull(method);
        var authorizeAttr = method!.GetCustomAttribute<AuthorizeAttribute>();
        Assert.NotNull(authorizeAttr);
        Assert.Equal("OwnerOnly", authorizeAttr!.Policy);

        // Kiểm chứng thực tế bộ Authorization Policy "OwnerOnly" giống Program.cs
        var services = new ServiceCollection();
        services.AddLogging();
        services.AddAuthorizationBuilder()
            .AddPolicy("OwnerOnly", policy => policy.RequireRole("OWNER"));

        await using var provider = services.BuildServiceProvider();
        var authz = provider.GetRequiredService<IAuthorizationService>();

        var ownerPrincipal = new ClaimsPrincipal(new ClaimsIdentity(new[] { new Claim(ClaimTypes.Role, "OWNER") }, "Bearer"));
        var managerPrincipal = new ClaimsPrincipal(new ClaimsIdentity(new[] { new Claim(ClaimTypes.Role, "MANAGER") }, "Bearer"));
        var tenantPrincipal = new ClaimsPrincipal(new ClaimsIdentity(new[] { new Claim(ClaimTypes.Role, "TENANT") }, "Bearer"));

        var ownerResult = await authz.AuthorizeAsync(ownerPrincipal, "OwnerOnly");
        var managerResult = await authz.AuthorizeAsync(managerPrincipal, "OwnerOnly");
        var tenantResult = await authz.AuthorizeAsync(tenantPrincipal, "OwnerOnly");

        Assert.True(ownerResult.Succeeded);
        Assert.False(managerResult.Succeeded); // Manager -> 403 Forbidden
        Assert.False(tenantResult.Succeeded);  // Tenant -> 403 Forbidden
    }

    [Fact]
    public async Task CreateManagerAsync_ValidRequest_CreatesBcryptHashedManagerAndAssignsBuildings_FR47_BR14()
    {
        var clock = new FakeDateTimeProvider();
        var emails = new FakeEmailService();
        var ownerId = Guid.NewGuid();
        var buildingAId = Guid.NewGuid();
        var buildingBId = Guid.NewGuid();

        await using var db = CreateDb(Guid.NewGuid().ToString(), clock);
        db.Users.Add(new User { Id = ownerId, Email = "lan.owner@mbhms.vn", PasswordHash = "hash", FullName = "Nguyễn Thị Lan", PhoneNumber = "0909123456", Role = UserRole.Owner });
        db.Buildings.AddRange(
            new Building { Id = buildingAId, Name = "Dãy A", Address = "Thủ Đức", TotalRooms = 24, ManagerId = ownerId },
            new Building { Id = buildingBId, Name = "Dãy B", Address = "Thủ Đức", TotalRooms = 20, ManagerId = ownerId });
        await db.SaveChangesAsync();

        var service = CreateUserService(db, new FakeCurrentUserService { UserId = ownerId, Role = UserRole.Owner }, clock, emails);

        var created = await service.CreateManagerAsync(ownerId, new CreateManagerRequestDto
        {
            FullName = "Trần Quốc Bảo",
            Email = "bao.manager@mbhms.vn",
            PhoneNumber = "0912345678",
            InitialPassword = "Manager@2026!",
            BuildingIds = new[] { buildingAId }
        });

        Assert.Equal("MANAGER", created.Role);
        Assert.Single(created.AssignedBuildings);
        Assert.Equal(buildingAId, created.AssignedBuildings[0].Id);

        var savedManager = await db.Users.IgnoreQueryFilters().FirstAsync(u => u.Id == created.Id);
        Assert.True(BcryptPasswordHasher.VerifyPassword("Manager@2026!", savedManager.PasswordHash));
        Assert.Contains($"${BusinessRulesConstants.BcryptWorkFactor}$", savedManager.PasswordHash);

        var savedBuildingA = await db.Buildings.IgnoreQueryFilters().FirstAsync(b => b.Id == buildingAId);
        var savedBuildingB = await db.Buildings.IgnoreQueryFilters().FirstAsync(b => b.Id == buildingBId);
        Assert.Equal(created.Id, savedBuildingA.ManagerId);
        Assert.Equal(ownerId, savedBuildingB.ManagerId);
    }

    [Fact]
    public async Task CreateManagerAsync_DuplicateEmail_ThrowsConflictException()
    {
        var clock = new FakeDateTimeProvider();
        var ownerId = Guid.NewGuid();
        await using var db = CreateDb(Guid.NewGuid().ToString(), clock);
        db.Users.Add(new User { Id = ownerId, Email = "dup@mbhms.vn", PasswordHash = "hash", FullName = "Owner", PhoneNumber = "0909123456", Role = UserRole.Owner });
        await db.SaveChangesAsync();

        var service = CreateUserService(db, new FakeCurrentUserService { UserId = ownerId, Role = UserRole.Owner }, clock, new FakeEmailService());

        await Assert.ThrowsAsync<ConflictException>(() => service.CreateManagerAsync(ownerId, new CreateManagerRequestDto
        {
            FullName = "Quản lý trùng",
            Email = "DUP@MBHMS.VN",
            PhoneNumber = "0912345678",
            InitialPassword = "Manager@2026!"
        }));
    }

    [Fact]
    public async Task UpdateManagerBuildingsAsync_UnassignedBuildingRevertsToOwner_BR14()
    {
        var clock = new FakeDateTimeProvider();
        var ownerId = Guid.NewGuid();
        var managerId = Guid.NewGuid();
        var buildingAId = Guid.NewGuid();
        var buildingBId = Guid.NewGuid();

        await using var db = CreateDb(Guid.NewGuid().ToString(), clock);
        db.Users.AddRange(
            new User { Id = ownerId, Email = "owner@mbhms.vn", PasswordHash = "h", FullName = "Chủ trọ", PhoneNumber = "0909123456", Role = UserRole.Owner },
            new User { Id = managerId, Email = "mgr@mbhms.vn", PasswordHash = "h", FullName = "Quản lý A", PhoneNumber = "0912345678", Role = UserRole.Manager });
        db.Buildings.AddRange(
            new Building { Id = buildingAId, Name = "Dãy A", Address = "Thủ Đức", TotalRooms = 24, ManagerId = managerId },
            new Building { Id = buildingBId, Name = "Dãy B", Address = "Thủ Đức", TotalRooms = 20, ManagerId = ownerId });
        await db.SaveChangesAsync();

        var service = CreateUserService(db, new FakeCurrentUserService { UserId = ownerId, Role = UserRole.Owner }, clock, new FakeEmailService());

        var updated = await service.UpdateManagerBuildingsAsync(ownerId, managerId, new UpdateManagerBuildingsRequestDto
        {
            BuildingIds = new[] { buildingBId }
        });

        Assert.Single(updated.AssignedBuildings);
        Assert.Equal(buildingBId, updated.AssignedBuildings[0].Id);

        var buildingA = await db.Buildings.IgnoreQueryFilters().FirstAsync(b => b.Id == buildingAId);
        var buildingB = await db.Buildings.IgnoreQueryFilters().FirstAsync(b => b.Id == buildingBId);
        Assert.Equal(ownerId, buildingA.ManagerId);
        Assert.Equal(managerId, buildingB.ManagerId);
    }

    [Fact]
    public async Task ProvisionTenantAccount_EnforcesManagerBuildingScopeAndSendsActivationEmail_FR44_BR14()
    {
        var clock = new FakeDateTimeProvider();
        var emails = new FakeEmailService();
        var managerAId = Guid.NewGuid();
        var buildingAId = Guid.NewGuid();
        var buildingBId = Guid.NewGuid();
        var roomAId = Guid.NewGuid();
        var roomBId = Guid.NewGuid();
        var tenantAId = Guid.NewGuid();
        var tenantBId = Guid.NewGuid();

        await using var db = CreateDb(Guid.NewGuid().ToString(), clock);
        db.Users.Add(new User { Id = managerAId, Email = "mgra@mbhms.vn", PasswordHash = "h", FullName = "Quản lý A", PhoneNumber = "0912345678", Role = UserRole.Manager });
        db.Buildings.AddRange(
            new Building { Id = buildingAId, Name = "Dãy A", Address = "Thủ Đức", TotalRooms = 24, ManagerId = managerAId },
            new Building { Id = buildingBId, Name = "Dãy B", Address = "Thủ Đức", TotalRooms = 20, ManagerId = Guid.NewGuid() });
        db.Rooms.AddRange(
            new Room { Id = roomAId, BuildingId = buildingAId, RoomNumber = "A101", RoomType = RoomType.Single, AreaSquareMeters = 20, BasePrice = 2500000, MaxOccupants = 1, Status = RoomStatus.Occupied },
            new Room { Id = roomBId, BuildingId = buildingBId, RoomNumber = "B201", RoomType = RoomType.Single, AreaSquareMeters = 20, BasePrice = 2500000, MaxOccupants = 1, Status = RoomStatus.Occupied });
        db.Tenants.AddRange(
            new Tenant { Id = tenantAId, FullName = "Nguyễn Văn A", IdentityNumber = "079204000001", PhoneNumber = "0988000001" },
            new Tenant { Id = tenantBId, FullName = "Trần Thị B", IdentityNumber = "079204000002", PhoneNumber = "0988000002" });
        db.Contracts.AddRange(
            new Contract { Id = Guid.NewGuid(), ContractCode = "HD-A101", RoomId = roomAId, RepresentativeTenantId = tenantAId, StartDate = new DateOnly(2026, 1, 1), EndDate = new DateOnly(2026, 12, 31), MonthlyRent = 2500000, DepositAmount = 2500000, Status = ContractStatus.Active },
            new Contract { Id = Guid.NewGuid(), ContractCode = "HD-B201", RoomId = roomBId, RepresentativeTenantId = tenantBId, StartDate = new DateOnly(2026, 1, 1), EndDate = new DateOnly(2026, 12, 31), MonthlyRent = 2500000, DepositAmount = 2500000, Status = ContractStatus.Active });
        await db.SaveChangesAsync();

        var managerAContext = new FakeCurrentUserService
        {
            UserId = managerAId,
            Role = UserRole.Manager,
            AssignedBuildingIds = new[] { buildingAId }
        };
        var service = CreateUserService(db, managerAContext, clock, emails);

        // Manager A cấp tài khoản cho Tenant B (Dãy B) -> phải bị chặn 403 Forbidden (BR-14)
        await Assert.ThrowsAsync<ForbiddenAccessException>(() =>
            service.ProvisionTenantAccountAsync(new ProvisionTenantAccountRequestDto
            {
                TenantId = tenantBId,
                Email = "b.tenant@sv.vnuhcm.edu.vn"
            }));

        // Manager A cấp tài khoản cho Tenant A (Dãy A) -> thành công + gửi email kích hoạt
        var provisioned = await service.ProvisionTenantAccountAsync(new ProvisionTenantAccountRequestDto
        {
            TenantId = tenantAId,
            Email = "a.tenant@sv.vnuhcm.edu.vn"
        });

        Assert.True(provisioned.ActivationEmailSent);
        Assert.Single(emails.SentEmails);
        Assert.Equal("a.tenant@sv.vnuhcm.edu.vn", emails.SentEmails[0].To);
        Assert.Contains("/activate?token=", emails.SentEmails[0].Body);

        var createdUser = await db.Users.IgnoreQueryFilters().FirstAsync(u => u.Id == provisioned.UserId);
        Assert.False(createdUser.IsActive);
        Assert.Equal(UserRole.Tenant, createdUser.Role);
        Assert.Equal(clock.NowOffset.AddHours(24), createdUser.ActivationTokenExpiresAt);
    }

    [Fact]
    public async Task ActivateAccountAsync_ValidTokenActivatesOnceAndRejectsReuseOrExpiredToken_FR44()
    {
        var clock = new FakeDateTimeProvider();
        var emails = new FakeEmailService();
        var ownerId = Guid.NewGuid();
        var tenantId = Guid.NewGuid();

        await using var db = CreateDb(Guid.NewGuid().ToString(), clock);
        db.Tenants.Add(new Tenant { Id = tenantId, FullName = "Lê Minh", IdentityNumber = "079204001122", PhoneNumber = "0988112233" });
        await db.SaveChangesAsync();

        var userService = CreateUserService(db, new FakeCurrentUserService { UserId = ownerId, Role = UserRole.Owner }, clock, emails);
        var authService = CreateAuthService(db, clock, emails);

        var provisioned = await userService.ProvisionTenantAccountAsync(new ProvisionTenantAccountRequestDto
        {
            TenantId = tenantId,
            Email = "leminh@sv.vnuhcm.edu.vn"
        });

        // Trích xuất token thực tế từ email HTML
        var match = Regex.Match(emails.SentEmails[0].Body, @"/activate\?token=([^""<&\s]+)");
        Assert.True(match.Success);
        var rawToken = Uri.UnescapeDataString(match.Groups[1].Value);

        // Token sai -> lỗi 400
        await Assert.ThrowsAsync<BusinessRuleException>(() => authService.ActivateAccountAsync(new ActivateAccountRequestDto
        {
            ActivationToken = "token_khong_ton_tai",
            NewPassword = "SinhVien@2026",
            ConfirmPassword = "SinhVien@2026"
        }));

        // Kích hoạt hợp lệ trong hạn 24 giờ
        var activated = await authService.ActivateAccountAsync(new ActivateAccountRequestDto
        {
            ActivationToken = rawToken,
            NewPassword = "SinhVien@2026",
            ConfirmPassword = "SinhVien@2026"
        });
        Assert.Equal("leminh@sv.vnuhcm.edu.vn", activated.Email);

        var user = await db.Users.IgnoreQueryFilters().FirstAsync(u => u.Id == provisioned.UserId);
        Assert.True(user.IsActive);
        Assert.Null(user.ActivationToken);
        Assert.True(BcryptPasswordHasher.VerifyPassword("SinhVien@2026", user.PasswordHash));

        // Dùng lại token đã kích hoạt -> bị từ chối
        await Assert.ThrowsAsync<BusinessRuleException>(() => authService.ActivateAccountAsync(new ActivateAccountRequestDto
        {
            ActivationToken = rawToken,
            NewPassword = "Another@2026",
            ConfirmPassword = "Another@2026"
        }));
    }

    [Fact]
    public async Task ActivateAccountAsync_ExpiredAfter24Hours_ThrowsBusinessRuleException_FR44()
    {
        var clock = new FakeDateTimeProvider();
        var emails = new FakeEmailService();
        var tenantId = Guid.NewGuid();

        await using var db = CreateDb(Guid.NewGuid().ToString(), clock);
        db.Tenants.Add(new Tenant { Id = tenantId, FullName = "Trần Hết Hạn", IdentityNumber = "079204009988", PhoneNumber = "0988998877" });
        await db.SaveChangesAsync();

        var userService = CreateUserService(db, new FakeCurrentUserService { UserId = Guid.NewGuid(), Role = UserRole.Owner }, clock, emails);
        var authService = CreateAuthService(db, clock, emails);

        await userService.ProvisionTenantAccountAsync(new ProvisionTenantAccountRequestDto
        {
            TenantId = tenantId,
            Email = "expired@sv.vnuhcm.edu.vn"
        });

        var match = Regex.Match(emails.SentEmails[0].Body, @"/activate\?token=([^""<&\s]+)");
        var rawToken = Uri.UnescapeDataString(match.Groups[1].Value);

        // Tua đồng hồ quá 24 giờ
        clock.Current = clock.Current.AddHours(24).AddMinutes(1);

        await Assert.ThrowsAsync<BusinessRuleException>(() => authService.ActivateAccountAsync(new ActivateAccountRequestDto
        {
            ActivationToken = rawToken,
            NewPassword = "SinhVien@2026",
            ConfirmPassword = "SinhVien@2026"
        }));
    }

    [Fact]
    public async Task ForgotAndResetPassword_NeutralForUnknownEmail_ResetsWithin15MinutesAndRevokesSession_FR46()
    {
        var clock = new FakeDateTimeProvider();
        var emails = new FakeEmailService();
        var userId = Guid.NewGuid();

        await using var db = CreateDb(Guid.NewGuid().ToString(), clock);
        db.Users.Add(new User
        {
            Id = userId,
            Email = "user.reset@mbhms.vn",
            PasswordHash = BcryptPasswordHasher.HashPassword("OldPass@2026"),
            FullName = "Nguyễn Văn C",
            PhoneNumber = "0909555666",
            Role = UserRole.Manager,
            IsActive = true,
            RefreshTokenHash = "existing_session_hash",
            RefreshTokenExpiresAt = clock.NowOffset.AddDays(7)
        });
        await db.SaveChangesAsync();

        var authService = CreateAuthService(db, clock, emails);

        // Email không tồn tại -> không ném lỗi và không gửi email rác
        await authService.ForgotPasswordAsync(new ForgotPasswordRequestDto { Email = "khongtontai@mbhms.vn" });
        Assert.Empty(emails.SentEmails);

        // Email hợp lệ -> gửi link đặt lại mật khẩu
        await authService.ForgotPasswordAsync(new ForgotPasswordRequestDto { Email = "user.reset@mbhms.vn" });
        Assert.Single(emails.SentEmails);
        var match = Regex.Match(emails.SentEmails[0].Body, @"token=([^""<&\s]+)");
        Assert.True(match.Success);
        var rawResetToken = Uri.UnescapeDataString(match.Groups[1].Value);

        // Đặt lại thành công trong hạn 15 phút
        clock.Current = clock.Current.AddMinutes(10);
        await authService.ResetPasswordAsync(new ResetPasswordRequestDto
        {
            Email = "user.reset@mbhms.vn",
            ResetToken = rawResetToken,
            NewPassword = "BrandNew@2026",
            ConfirmPassword = "BrandNew@2026"
        });

        var updated = await db.Users.IgnoreQueryFilters().FirstAsync(u => u.Id == userId);
        Assert.True(BcryptPasswordHasher.VerifyPassword("BrandNew@2026", updated.PasswordHash));
        Assert.Null(updated.ResetPasswordToken);
        Assert.Null(updated.RefreshTokenHash);
    }

    [Fact]
    public async Task ResetPasswordAsync_ExpiredAfter15Minutes_ThrowsBusinessRuleException_FR46()
    {
        var clock = new FakeDateTimeProvider();
        var emails = new FakeEmailService();

        await using var db = CreateDb(Guid.NewGuid().ToString(), clock);
        db.Users.Add(new User
        {
            Id = Guid.NewGuid(),
            Email = "timeout@mbhms.vn",
            PasswordHash = BcryptPasswordHasher.HashPassword("OldPass@2026"),
            FullName = "Người dùng",
            PhoneNumber = "0909777888",
            Role = UserRole.Tenant,
            IsActive = true
        });
        await db.SaveChangesAsync();

        var authService = CreateAuthService(db, clock, emails);
        await authService.ForgotPasswordAsync(new ForgotPasswordRequestDto { Email = "timeout@mbhms.vn" });
        var match = Regex.Match(emails.SentEmails[0].Body, @"token=([^""<&\s]+)");
        var rawToken = Uri.UnescapeDataString(match.Groups[1].Value);

        // Quá 15 phút -> bị từ chối
        clock.Current = clock.Current.AddMinutes(16);
        await Assert.ThrowsAsync<BusinessRuleException>(() => authService.ResetPasswordAsync(new ResetPasswordRequestDto
        {
            Email = "timeout@mbhms.vn",
            ResetToken = rawToken,
            NewPassword = "NewPass@2026",
            ConfirmPassword = "NewPass@2026"
        }));
    }

    [Fact]
    public async Task UpdateProfileAndChangePassword_RejectsWrongCurrentPasswordAndUpdatesValid_FR48_NOTE04()
    {
        var clock = new FakeDateTimeProvider();
        var userId = Guid.NewGuid();
        var tenantId = Guid.NewGuid();

        await using var db = CreateDb(Guid.NewGuid().ToString(), clock);
        db.Users.Add(new User
        {
            Id = userId,
            Email = "profile@mbhms.vn",
            PasswordHash = BcryptPasswordHasher.HashPassword("Current@2026"),
            FullName = "Tên Cũ",
            PhoneNumber = "0909000111",
            Role = UserRole.Tenant,
            IsActive = true
        });
        db.Tenants.Add(new Tenant
        {
            Id = tenantId,
            UserId = userId,
            FullName = "Tên Cũ",
            IdentityNumber = "079204005566",
            PhoneNumber = "0909000111"
        });
        await db.SaveChangesAsync();

        var service = CreateUserService(db, new FakeCurrentUserService { UserId = userId, Role = UserRole.Tenant }, clock, new FakeEmailService());

        // Cập nhật hồ sơ thành công và đồng bộ TenantProfile
        var profile = await service.UpdateProfileAsync(userId, new UpdateProfileRequestDto
        {
            FullName = "Nguyễn Hoàng Nam",
            PhoneNumber = "0988777666"
        });
        Assert.Equal("Nguyễn Hoàng Nam", profile.FullName);
        Assert.Equal("0988777666", profile.PhoneNumber);

        var syncedTenant = await db.Tenants.IgnoreQueryFilters().FirstAsync(t => t.Id == tenantId);
        Assert.Equal("Nguyễn Hoàng Nam", syncedTenant.FullName);

        // Đổi mật khẩu sai mật khẩu cũ -> 400 Bad Request
        await Assert.ThrowsAsync<BusinessRuleException>(() => service.ChangePasswordAsync(userId, new ChangePasswordRequestDto
        {
            CurrentPassword = "WrongCurrent@123",
            NewPassword = "NewStrong@2026",
            ConfirmPassword = "NewStrong@2026"
        }));

        // Đổi mật khẩu đúng mật khẩu cũ -> thành công
        await service.ChangePasswordAsync(userId, new ChangePasswordRequestDto
        {
            CurrentPassword = "Current@2026",
            NewPassword = "NewStrong@2026",
            ConfirmPassword = "NewStrong@2026"
        });

        var updatedUser = await db.Users.IgnoreQueryFilters().FirstAsync(u => u.Id == userId);
        Assert.True(BcryptPasswordHasher.VerifyPassword("NewStrong@2026", updatedUser.PasswordHash));
    }

    [Fact]
    public async Task ResendEmailService_CallsResendApiWithBearerTokenAndVietnameseHtml()
    {
        var handler = new StubHttpMessageHandler();
        using var httpClient = new HttpClient(handler);
        var config = BuildConfig(new Dictionary<string, string?>
        {
            ["Email:Resend:ApiKey"] = "re_test_live_123456789",
            ["Email:FromEmail"] = "onboarding@resend.dev",
            ["Email:FromName"] = "Nhà Trọ Chị Lan"
        });

        var emailService = new EmailService(config, NullLogger<EmailService>.Instance, httpClient);
        var (subject, html) = EmailTemplateBuilder.BuildAccountActivationEmail(
            "Nguyễn Văn Minh",
            "http://localhost:3000/activate?token=abc",
            new DateTimeOffset(2026, 12, 19, 10, 0, 0, TimeSpan.FromHours(7)));

        await emailService.SendEmailAsync("minh@sv.vnuhcm.edu.vn", subject, html);

        Assert.NotNull(handler.LastRequest);
        Assert.Equal("https://api.resend.com/emails", handler.LastRequest!.RequestUri!.ToString());
        Assert.Equal("Bearer", handler.LastRequest.Headers.Authorization?.Scheme);
        Assert.Equal("re_test_live_123456789", handler.LastRequest.Headers.Authorization?.Parameter);
        Assert.NotNull(handler.LastRequestBody);
        Assert.Contains("minh@sv.vnuhcm.edu.vn", handler.LastRequestBody);
        Assert.Contains("Kích hoạt tài khoản", handler.LastRequestBody);
    }
}
