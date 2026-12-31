using System.Text.Json;
using MBHMS.Application.Common.Interfaces;
using MBHMS.Application.Common.Models;
using MBHMS.Application.Features.Auth.DTOs;
using MBHMS.Application.Features.Auth.Interfaces;
using MBHMS.Domain.Common;
using MBHMS.Domain.Enums;
using MBHMS.Infrastructure.Persistence;
using MBHMS.Infrastructure.Persistence.Interceptors;
using MBHMS.WebApi.Controllers;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Xunit;

namespace MBHMS.UnitTests.Infrastructure;

/// <summary>
/// Kiểm thử sẵn sàng triển khai Cloud Free Tier (Ngày 62 — Render/Railway + Vercel + Supabase):
/// Cross-site HTTPS Refresh Token Cookie (SameSite=None; Secure), Local HTTP Cookie (SameSite=Lax),
/// HealthController (UTC+7), Manifests (render.yaml, Dockerfile, .env.example, frontend/.env.example)
/// và cấu hình ForwardedHeaders / Dynamic PORT / Database:AutoMigrate trong Program.cs.
/// </summary>
public class CloudDeploymentReadinessTests
{
    private sealed class FakeClock : IDateTimeProvider
    {
        public DateTimeOffset Current { get; } = new(2027, 1, 20, 9, 30, 0, TimeSpan.FromHours(7));
        public DateTime Now => Current.DateTime;
        public DateTimeOffset NowOffset => Current;
        public DateTime UtcNow => Current.UtcDateTime;
        public DateOnly Today => DateOnly.FromDateTime(Current.DateTime);
    }

    private sealed class StubCurrentUser : ICurrentUserService
    {
        public Guid? UserId => Guid.Parse("11111111-1111-1111-1111-111111111111");
        public string? Email => "lan.owner@mbhms.vn";
        public UserRole? Role => UserRole.Owner;
        public IReadOnlyList<Guid> AssignedBuildingIds => Array.Empty<Guid>();
        public bool IsAuthenticated => true;
        public bool IsOwner => true;
        public bool IsManager => false;
        public bool IsTenant => false;
    }

    private sealed class StubAuthService : IAuthService
    {
        public Task<AuthSessionResult> LoginAsync(LoginRequestDto request, CancellationToken cancellationToken = default)
            => Task.FromResult(new AuthSessionResult
            {
                Response = new AuthResponseDto
                {
                    AccessToken = "test-jwt-token",
                    TokenType = "Bearer",
                    ExpiresIn = 86400,
                    User = new AuthUserDto
                    {
                        Id = Guid.Parse("11111111-1111-1111-1111-111111111111"),
                        Email = request.Email,
                        FullName = "Nguyễn Thị Lan",
                        Role = "OWNER"
                    }
                },
                RawRefreshToken = "raw-refresh-token-value",
                RefreshTokenExpiresAt = new DateTimeOffset(2027, 2, 3, 9, 30, 0, TimeSpan.FromHours(7)),
                IsPersistent = request.RememberMe
            });

        public Task<AuthSessionResult> RefreshAsync(string? rawRefreshToken, CancellationToken cancellationToken = default)
            => throw new NotImplementedException();

        public Task LogoutAsync(Guid? currentUserId, string? rawRefreshToken, CancellationToken cancellationToken = default)
            => Task.CompletedTask;

        public Task<AuthUserDto> GetCurrentUserAsync(Guid userId, CancellationToken cancellationToken = default)
            => throw new NotImplementedException();

        public Task<ActivateAccountResponseDto> ActivateAccountAsync(ActivateAccountRequestDto request, CancellationToken cancellationToken = default)
            => throw new NotImplementedException();

        public Task ForgotPasswordAsync(ForgotPasswordRequestDto request, CancellationToken cancellationToken = default)
            => Task.CompletedTask;

        public Task<ResetPasswordResponseDto> ResetPasswordAsync(ResetPasswordRequestDto request, CancellationToken cancellationToken = default)
            => throw new NotImplementedException();
    }

    private static string FindRepositoryRoot()
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir is not null)
        {
            if (File.Exists(Path.Combine(dir.FullName, "AGENTS.md"))
                && Directory.Exists(Path.Combine(dir.FullName, "backend"))
                && Directory.Exists(Path.Combine(dir.FullName, "frontend")))
            {
                return dir.FullName;
            }

            dir = dir.Parent;
        }

        throw new InvalidOperationException("Không tìm thấy thư mục gốc repository MBHMS.");
    }

    [Fact]
    public async Task AuthController_LoginOnHttps_SetsCrossSiteNoneSecureHttpOnlyRefreshCookie()
    {
        var controller = new AuthController(new StubAuthService(), new StubCurrentUser());
        var httpContext = new DefaultHttpContext();
        httpContext.Request.Scheme = "https";
        controller.ControllerContext = new ControllerContext { HttpContext = httpContext };

        var actionResult = await controller.Login(
            new LoginRequestDto { Email = "lan.owner@mbhms.vn", Password = "ignored", RememberMe = true },
            CancellationToken.None);

        Assert.IsType<OkObjectResult>(actionResult);

        var setCookie = httpContext.Response.Headers.SetCookie.ToString();
        Assert.Contains($"{AuthController.RefreshTokenCookieName}=raw-refresh-token-value", setCookie, StringComparison.Ordinal);
        Assert.Contains("httponly", setCookie, StringComparison.OrdinalIgnoreCase);
        Assert.Contains("secure", setCookie, StringComparison.OrdinalIgnoreCase);
        Assert.Contains("samesite=none", setCookie, StringComparison.OrdinalIgnoreCase);
        Assert.Contains("path=/api/auth", setCookie, StringComparison.OrdinalIgnoreCase);
        Assert.Contains("expires=", setCookie, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public async Task AuthController_LoginOnLocalHttp_SetsLaxNonSecureHttpOnlyRefreshCookie()
    {
        var config = new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?> { ["Auth:CrossSiteCookie"] = "false" })
            .Build();
        var controller = new AuthController(new StubAuthService(), new StubCurrentUser(), config);
        var httpContext = new DefaultHttpContext();
        httpContext.Request.Scheme = "http";
        controller.ControllerContext = new ControllerContext { HttpContext = httpContext };

        var actionResult = await controller.Login(
            new LoginRequestDto { Email = "lan.owner@mbhms.vn", Password = "ignored", RememberMe = false },
            CancellationToken.None);

        Assert.IsType<OkObjectResult>(actionResult);

        var setCookie = httpContext.Response.Headers.SetCookie.ToString();
        Assert.Contains($"{AuthController.RefreshTokenCookieName}=raw-refresh-token-value", setCookie, StringComparison.Ordinal);
        Assert.Contains("httponly", setCookie, StringComparison.OrdinalIgnoreCase);
        Assert.Contains("samesite=lax", setCookie, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("; secure", setCookie, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("expires=", setCookie, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public async Task AuthController_LogoutOnHttps_ClearsRefreshCookieWithMatchingCrossSiteAttributes()
    {
        var controller = new AuthController(new StubAuthService(), new StubCurrentUser());
        var httpContext = new DefaultHttpContext();
        httpContext.Request.Scheme = "https";
        controller.ControllerContext = new ControllerContext { HttpContext = httpContext };

        var actionResult = await controller.Logout(CancellationToken.None);

        Assert.IsType<OkObjectResult>(actionResult);

        var setCookie = httpContext.Response.Headers.SetCookie.ToString();
        Assert.Contains($"{AuthController.RefreshTokenCookieName}=", setCookie, StringComparison.Ordinal);
        Assert.Contains("secure", setCookie, StringComparison.OrdinalIgnoreCase);
        Assert.Contains("samesite=none", setCookie, StringComparison.OrdinalIgnoreCase);
        Assert.Contains("1970", setCookie, StringComparison.Ordinal);
    }

    [Fact]
    public async Task HealthController_ReturnsHealthyStatusAndVietnamTimeZone_WhenDatabaseIsReachable()
    {
        var clock = new FakeClock();
        var user = new StubCurrentUser();
        var options = new DbContextOptionsBuilder<AppDbContext>()
            .UseInMemoryDatabase(nameof(HealthController_ReturnsHealthyStatusAndVietnamTimeZone_WhenDatabaseIsReachable))
            .Options;

        await using var db = new AppDbContext(
            options,
            new AuditableEntitySaveChangesInterceptor(clock, user),
            user,
            new AuditLogSaveChangesInterceptor(clock, user));

        var controller = new HealthController(clock, db);
        var result = await controller.CheckHealth();

        var ok = Assert.IsType<OkObjectResult>(result);
        var apiResponse = Assert.IsType<ApiResponse<object>>(ok.Value);
        Assert.True(apiResponse.Success);

        var json = JsonSerializer.Serialize(apiResponse.Data);
        using var doc = JsonDocument.Parse(json);
        Assert.Equal("Healthy", doc.RootElement.GetProperty("status").GetString());
        Assert.Equal("Connected", doc.RootElement.GetProperty("database").GetString());
        Assert.Equal("MBHMS.WebApi", doc.RootElement.GetProperty("service").GetString());
        Assert.Contains("Asia/Ho_Chi_Minh", doc.RootElement.GetProperty("timeZone").GetString());
        Assert.Contains("+07:00", doc.RootElement.GetProperty("serverTime").GetString());
    }

    [Fact]
    public void DeploymentManifests_RenderYamlDockerfileAndEnvTemplates_AreValidAndContainNoRealSecrets()
    {
        var root = FindRepositoryRoot();

        var renderYaml = File.ReadAllText(Path.Combine(root, "render.yaml"));
        Assert.Contains("runtime: docker", renderYaml);
        Assert.Contains("rootDir: backend", renderYaml);
        Assert.Contains("dockerfilePath: ./Dockerfile", renderYaml);
        Assert.Contains("healthCheckPath: /api/health", renderYaml);
        Assert.Contains("Asia/Ho_Chi_Minh", renderYaml);
        Assert.Contains("Auth__CrossSiteCookie", renderYaml);
        Assert.Contains("ConnectionStrings__DefaultConnection", renderYaml);
        Assert.Contains("sync: false", renderYaml);

        var dockerfile = File.ReadAllText(Path.Combine(root, "backend", "Dockerfile"));
        Assert.Contains("mcr.microsoft.com/dotnet/sdk:10.0", dockerfile);
        Assert.Contains("mcr.microsoft.com/dotnet/aspnet:10.0", dockerfile);
        Assert.Contains("ENV TZ=Asia/Ho_Chi_Minh", dockerfile);
        Assert.DoesNotContain("ENV ASPNETCORE_URLS=http://+:8080", dockerfile);

        var frontendEnv = File.ReadAllText(Path.Combine(root, "frontend", ".env.example"));
        Assert.Contains("NEXT_PUBLIC_API_URL=", frontendEnv);
        Assert.Contains("NEXT_PUBLIC_IDLE_TIMEOUT_MINUTES=", frontendEnv);

        var rootEnv = File.ReadAllText(Path.Combine(root, ".env.example"));
        Assert.Contains("ConnectionStrings__DefaultConnection=", rootEnv);
        Assert.Contains("Database__AutoMigrate=", rootEnv);
        Assert.Contains("Seed__EnableDemoData=", rootEnv);
        Assert.Contains("Auth__CrossSiteCookie=", rootEnv);
        Assert.Contains("App__FrontendUrl=", rootEnv);

        var smokeScript = File.ReadAllText(Path.Combine(root, "scripts", "smoke-test-cloud.ps1"));
        Assert.Contains("/api/health", smokeScript);
        Assert.Contains("/api/auth/login", smokeScript);
        Assert.Contains("/api/webhooks/sepay", smokeScript);

        var deployGuide = File.ReadAllText(Path.Combine(root, "docs", "deployment", "CLOUD_DEPLOYMENT_GUIDE.md"));
        Assert.Contains("Supabase", deployGuide);
        Assert.Contains("Render", deployGuide);
        Assert.Contains("Vercel", deployGuide);

        // Không được lộ khóa thật (JWT thật của Supabase hoặc Resend key thật) trong bất kỳ tệp triển khai nào
        var combined = string.Join("\n", renderYaml, dockerfile, frontendEnv, rootEnv, smokeScript, deployGuide);
        Assert.DoesNotContain("sbp_", combined);
        Assert.DoesNotContain("eyJhbGciOiJIUzI1NiIsInR5cCI6IkpXVCJ9.eyJ", combined);
    }

    [Fact]
    public void ProgramStartup_ConfiguresForwardedHeaders_DynamicPort_AndOptInAutoMigrate()
    {
        var root = FindRepositoryRoot();
        var programCs = File.ReadAllText(Path.Combine(root, "backend", "src", "MBHMS.WebApi", "Program.cs"));

        Assert.Contains("Environment.GetEnvironmentVariable(\"PORT\")", programCs);
        Assert.Contains("ForwardedHeadersOptions", programCs);
        Assert.Contains("ForwardedHeaders.XForwardedFor | ForwardedHeaders.XForwardedProto", programCs);
        Assert.Contains("app.UseForwardedHeaders()", programCs);
        Assert.Contains("Database:AutoMigrate", programCs);
        Assert.Contains("Database.MigrateAsync()", programCs);
        Assert.Contains("Swagger:Enabled", programCs);
    }
}
