using System.IO.Compression;
using System.Text;
using System.Threading.RateLimiting;
using MBHMS.Application;
using MBHMS.Application.Common.Interfaces;
using MBHMS.Application.Common.Models;
using MBHMS.Domain.Common;
using MBHMS.Infrastructure;
using MBHMS.Infrastructure.Persistence;
using MBHMS.Infrastructure.Persistence.Seed;
using MBHMS.WebApi.BackgroundServices;
using MBHMS.WebApi.Middlewares;
using MBHMS.WebApi.Services;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.HttpOverrides;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.AspNetCore.ResponseCompression;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.FileProviders;
using Microsoft.IdentityModel.Tokens;
using Microsoft.OpenApi;

var builder = WebApplication.CreateBuilder(args);

// 0. Hỗ trợ cổng động PORT trên nền tảng Cloud (Render/Railway) khi chưa đặt ASPNETCORE_URLS tường minh
var configuredUrls = Environment.GetEnvironmentVariable("ASPNETCORE_URLS");
var cloudPort = Environment.GetEnvironmentVariable("PORT");
if (string.IsNullOrWhiteSpace(configuredUrls))
{
    var runningInContainer = string.Equals(
        Environment.GetEnvironmentVariable("DOTNET_RUNNING_IN_CONTAINER"),
        "true",
        StringComparison.OrdinalIgnoreCase);

    if (!string.IsNullOrWhiteSpace(cloudPort))
    {
        builder.WebHost.UseUrls($"http://+:{cloudPort.Trim()}");
    }
    else if (runningInContainer)
    {
        builder.WebHost.UseUrls("http://+:8080");
    }
}

// 0.1. Cấu hình ForwardedHeaders cho Reverse Proxy (Render/Railway) để nhận đúng HTTPS & IP thật của khách
builder.Services.Configure<ForwardedHeadersOptions>(options =>
{
    options.ForwardedHeaders = ForwardedHeaders.XForwardedFor | ForwardedHeaders.XForwardedProto;
    options.KnownIPNetworks.Clear();
    options.KnownProxies.Clear();
});

// 1. Đăng ký các tầng kiến trúc Clean Architecture & Ngữ cảnh Người dùng hiện tại (BR-14, NFR-05)
var localUploadsRoot = Path.Combine(builder.Environment.ContentRootPath, "wwwroot", "uploads");
Directory.CreateDirectory(localUploadsRoot);
builder.Configuration["Storage:LocalUploadsRoot"] = localUploadsRoot;

builder.Services.AddHttpContextAccessor();
builder.Services.AddScoped<ICurrentUserService, CurrentUserService>();
builder.Services.AddApplicationServices();
builder.Services.AddInfrastructureServices(builder.Configuration);
builder.Services.AddHostedService<ContractExpiryReminderBackgroundService>();
builder.Services.AddHostedService<MonthlyInvoiceGenerationBackgroundService>();
builder.Services.AddHostedService<InvoiceOverdueBackgroundService>();

// 2. Cấu hình Global Exception Handling (.NET 10 IExceptionHandler)
builder.Services.AddExceptionHandler<GlobalExceptionHandler>();
builder.Services.AddProblemDetails();

// 3. Cấu hình Controllers & Nén phản hồi HTTP Brotli/Gzip tối ưu tốc độ tải trên di động (NFR-01, NFR-08)
builder.Services.AddControllers();
builder.Services.AddEndpointsApiExplorer();
builder.Services.AddResponseCompression(options =>
{
    options.EnableForHttps = true;
    options.Providers.Add<BrotliCompressionProvider>();
    options.Providers.Add<GzipCompressionProvider>();
});
builder.Services.Configure<BrotliCompressionProviderOptions>(options =>
{
    options.Level = CompressionLevel.Fastest;
});
builder.Services.Configure<GzipCompressionProviderOptions>(options =>
{
    options.Level = CompressionLevel.Fastest;
});

// 4. Cấu hình Swagger với JWT Bearer Authorization (NFR-05)
builder.Services.AddSwaggerGen(options =>
{
    options.SwaggerDoc("v1", new OpenApiInfo
    {
        Title = "MBHMS API - Mini Boarding House Management System",
        Version = "v1",
        Description = "Backend REST API cho Hệ thống Quản lý Nhà trọ Mini (.NET 10 Clean Architecture)"
    });

    options.AddSecurityDefinition("Bearer", new OpenApiSecurityScheme
    {
        Description = "Nhập JWT token theo định dạng: Bearer {token}",
        Name = "Authorization",
        In = ParameterLocation.Header,
        Type = SecuritySchemeType.Http,
        Scheme = "Bearer",
        BearerFormat = "JWT"
    });

    options.AddSecurityRequirement(_ => new OpenApiSecurityRequirement
    {
        {
            new OpenApiSecuritySchemeReference("Bearer"),
            new List<string>()
        }
    });
});

// 5. Cấu hình CORS
const string corsPolicyName = "AllowConfiguredOrigins";
var allowedOrigins = builder.Configuration.GetSection("Cors:AllowedOrigins").Get<string[]>()
    ?? new[] { "http://localhost:3000", "http://localhost:3001" };

builder.Services.AddCors(options =>
{
    options.AddPolicy(corsPolicyName, policy =>
    {
        policy.WithOrigins(allowedOrigins)
              .SetIsOriginAllowedToAllowWildcardSubdomains()
              .SetIsOriginAllowed(origin =>
              {
                  if (string.IsNullOrEmpty(origin)) return false;
                  try
                  {
                      var uri = new Uri(origin);
                      return uri.Host.EndsWith("vercel.app", StringComparison.OrdinalIgnoreCase) ||
                             allowedOrigins.Contains(origin);
                  }
                  catch
                  {
                      return false;
                  }
              })
              .AllowAnyHeader()
              .AllowAnyMethod()
              .AllowCredentials();
    });
});

// 6. Cấu hình Authentication & JWT Bearer
var jwtSecret = builder.Configuration["Jwt:Secret"]
    ?? "super_secret_jwt_key_at_least_32_characters_long_for_security_compliance";
var jwtIssuer = builder.Configuration["Jwt:Issuer"] ?? "MBHMS.WebApi";
var jwtAudience = builder.Configuration["Jwt:Audience"] ?? "MBHMS.Client";

builder.Services.AddAuthentication(options =>
{
    options.DefaultAuthenticateScheme = JwtBearerDefaults.AuthenticationScheme;
    options.DefaultChallengeScheme = JwtBearerDefaults.AuthenticationScheme;
})
.AddJwtBearer(options =>
{
    options.MapInboundClaims = false;
    options.TokenValidationParameters = new TokenValidationParameters
    {
        ValidateIssuer = true,
        ValidateAudience = true,
        ValidateLifetime = true,
        ValidateIssuerSigningKey = true,
        ValidIssuer = jwtIssuer,
        ValidAudience = jwtAudience,
        IssuerSigningKey = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(jwtSecret)),
        RoleClaimType = "role",
        NameClaimType = "sub",
        ClockSkew = TimeSpan.Zero
    };
});

// 7. Cấu hình Authorization Policies chuẩn RBAC (NFR-05, BR-14)
builder.Services.AddAuthorizationBuilder()
    .AddPolicy("OwnerOnly", policy => policy.RequireRole("OWNER"))
    .AddPolicy("OwnerOrManager", policy => policy.RequireRole("OWNER", "MANAGER"))
    .AddPolicy("TenantOnly", policy => policy.RequireRole("TENANT"));

// 8. Cấu hình Rate Limiting bảo vệ luồng đăng nhập theo IP (NOTE-02)
builder.Services.AddRateLimiter(options =>
{
    options.RejectionStatusCode = StatusCodes.Status429TooManyRequests;
    options.OnRejected = async (context, cancellationToken) =>
    {
        context.HttpContext.Response.StatusCode = StatusCodes.Status429TooManyRequests;
        context.HttpContext.Response.ContentType = "application/json; charset=utf-8";
        var payload = ApiResponse.FailureResult(
            "Bạn thao tác đăng nhập quá nhanh. Vui lòng chờ 1 phút rồi thử lại.");
        await context.HttpContext.Response.WriteAsJsonAsync(payload, cancellationToken);
    };

    options.AddPolicy("AuthLoginPolicy", httpContext =>
    {
        var remoteIp = httpContext.Connection.RemoteIpAddress?.ToString() ?? "unknown";
        return RateLimitPartition.GetFixedWindowLimiter(
            partitionKey: remoteIp,
            factory: _ => new FixedWindowRateLimiterOptions
            {
                PermitLimit = 10,
                Window = TimeSpan.FromMinutes(1),
                QueueLimit = 0,
                AutoReplenishment = true
            });
    });
});

var app = builder.Build();

// 9. Tự động áp dụng Migration (khi bật Database:AutoMigrate=true) & Khởi tạo dữ liệu mẫu 64 phòng (khi bật Seed:EnableDemoData=true hoặc --seed-demo)
var autoMigrateEnabled = app.Configuration.GetValue<bool>("Database:AutoMigrate");
var seedDemoFromArgs = args.Any(a => string.Equals(a, "--seed-demo", StringComparison.OrdinalIgnoreCase));
var seedDemoEnabled = seedDemoFromArgs || app.Configuration.GetValue<bool>("Seed:EnableDemoData");

if (autoMigrateEnabled || app.Environment.IsDevelopment() || seedDemoEnabled)
{
    using var scope = app.Services.CreateScope();
    var dbContext = scope.ServiceProvider.GetRequiredService<AppDbContext>();
    var logger = scope.ServiceProvider.GetRequiredService<ILoggerFactory>().CreateLogger("DbInitializer");

    if (autoMigrateEnabled && dbContext.Database.IsRelational())
    {
        logger.LogInformation("Đang tự động áp dụng EF Core Migrations lên cơ sở dữ liệu (Database:AutoMigrate=true)...");
        await dbContext.Database.MigrateAsync();
    }

    if (app.Environment.IsDevelopment() || seedDemoEnabled)
    {
        var passwordHasher = scope.ServiceProvider.GetRequiredService<IPasswordHasher>();
        var dateTimeProvider = scope.ServiceProvider.GetRequiredService<IDateTimeProvider>();

        if (seedDemoEnabled)
        {
            await DbInitializer.SeedDemoDatasetAsync(dbContext, passwordHasher, dateTimeProvider, app.Configuration, logger);
        }
        else
        {
            await DbInitializer.SeedOwnerAsync(dbContext, passwordHasher, dateTimeProvider, app.Configuration, logger);
        }
    }
}

// 10. Pipeline xử lý HTTP Requests
app.UseForwardedHeaders();
app.UseExceptionHandler();
app.UseResponseCompression();

var swaggerEnabled = app.Environment.IsDevelopment()
    || app.Environment.IsStaging()
    || app.Configuration.GetValue<bool>("Swagger:Enabled");

if (swaggerEnabled)
{
    app.UseSwagger();
    app.UseSwaggerUI(options =>
    {
        options.SwaggerEndpoint("/swagger/v1/swagger.json", "MBHMS API v1");
        options.RoutePrefix = "swagger";
    });
}

app.UseCors(corsPolicyName);
app.UseStaticFiles();
app.UseStaticFiles(new StaticFileOptions
{
    FileProvider = new PhysicalFileProvider(localUploadsRoot),
    RequestPath = "/uploads"
});
app.UseRateLimiter();

app.UseAuthentication();
app.UseAuthorization();

app.MapControllers();

app.Run();

// Hỗ trợ WebApplicationFactory trong Integration Tests
public partial class Program { }
