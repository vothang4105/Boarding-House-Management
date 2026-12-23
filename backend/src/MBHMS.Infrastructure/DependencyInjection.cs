using MBHMS.Application.Common.Interfaces;
using MBHMS.Application.Features.Auth.Interfaces;
using MBHMS.Application.Features.Buildings.Interfaces;
using MBHMS.Application.Features.Contracts.Interfaces;
using MBHMS.Application.Features.Dashboard.Interfaces;
using MBHMS.Application.Features.ElectricityReadings.Interfaces;
using MBHMS.Application.Features.Invoices.Interfaces;
using MBHMS.Application.Features.Notifications.Interfaces;
using MBHMS.Application.Features.Payments.Interfaces;
using MBHMS.Application.Features.Reports.Interfaces;
using MBHMS.Application.Features.Rooms.Interfaces;
using MBHMS.Application.Features.Tenants.Interfaces;
using MBHMS.Application.Features.Tickets.Interfaces;
using MBHMS.Application.Features.Users.Interfaces;
using MBHMS.Domain.Common;
using MBHMS.Infrastructure.Persistence;
using MBHMS.Infrastructure.Persistence.Interceptors;
using MBHMS.Infrastructure.Security;
using MBHMS.Infrastructure.Services;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace MBHMS.Infrastructure;

public static class DependencyInjection
{
    public static IServiceCollection AddInfrastructureServices(
        this IServiceCollection services,
        IConfiguration configuration)
    {
        // 1. Khóa cứng múi giờ Việt Nam (UTC+7 theo NFR-13)
        services.AddSingleton<IDateTimeProvider, DateTimeProvider>();

        // 2. Bảo mật, Xác thực, Quản trị Tài khoản & Email Resend (FR-44..48, NOTE-01..04)
        services.AddSingleton<IPasswordHasher, BcryptPasswordHasher>();
        services.AddSingleton<IJwtTokenService, JwtTokenService>();
        services.AddScoped<IEmailService, EmailService>();
        services.AddScoped<IAuthService, AuthService>();
        services.AddScoped<IUserService, UserService>();

        // 3. Module 1: Quản lý Dãy trọ, Phòng trọ & Lưu trữ Supabase Storage (FR-01..06, BR-10, BR-14, NFR-06)
        services.AddScoped<IStorageService, SupabaseStorageService>();
        services.AddScoped<IBuildingService, BuildingService>();
        services.AddScoped<IRoomService, RoomService>();

        // 4. Module 2: Quản lý Hồ sơ Khách thuê & Hợp đồng (FR-07..14, BR-13, BR-14, NFR-06)
        services.AddScoped<ITenantService, TenantService>();
        services.AddScoped<IContractService, ContractService>();
        services.AddScoped<IContractExpiryReminderService, ContractExpiryReminderService>();

        // 5. Module 3: Quản lý Chỉ số Điện & Dịch vụ (FR-15..20, BR-01, BR-14, NFR-06, NOTE-07)
        services.AddScoped<IUtilityPriceService, UtilityPriceService>();
        services.AddScoped<IElectricityReadingService, ElectricityReadingService>();

        // 6. Module 4: Hóa đơn & Thanh toán (FR-21..29, BR-01..08, CR-01, NFR-02, NFR-11)
        services.AddScoped<IInvoiceService, InvoiceService>();
        services.AddScoped<IInvoiceOverdueService, InvoiceOverdueService>();
        services.AddScoped<IInvoicePdfService, InvoicePdfService>();
        services.AddScoped<ISePayWebhookService, SePayWebhookService>();

        // 7. Module 5: Sự cố & Bảo trì (FR-30..35, BR-14, NFR-06, NOTE-06)
        services.AddScoped<ITicketService, TicketService>();

        // 8. Module 6: Hộp Thông báo In-app & Nhắc nhở (FR-35..38, NOTE-05)
        services.AddScoped<INotificationService, NotificationService>();

        // 9. Module 7: Báo cáo & Dashboard Tổng quan (FR-39..43, NFR-01)
        services.AddScoped<IDashboardService, DashboardService>();
        services.AddScoped<IReportService, ReportService>();

        // 3. Chuỗi Interceptor phục vụ Soft Delete, Timestamp (NFR-13) và Audit Log bất biến (NFR-11)
        services.AddScoped<AuditableEntitySaveChangesInterceptor>();
        services.AddScoped<AuditLogSaveChangesInterceptor>();

        // 4. Cấu hình EF Core DbContext kết nối PostgreSQL
        var connectionString = configuration.GetConnectionString("DefaultConnection");

        services.AddDbContext<AppDbContext>((sp, options) =>
        {
            if (!string.IsNullOrEmpty(connectionString))
            {
                options.UseNpgsql(connectionString, builder =>
                {
                    builder.MigrationsAssembly(typeof(AppDbContext).Assembly.FullName);
                    builder.EnableRetryOnFailure(
                        maxRetryCount: 3,
                        maxRetryDelay: TimeSpan.FromSeconds(5),
                        errorCodesToAdd: null);
                });
            }
        });

        services.AddScoped<IApplicationDbContext>(provider =>
            provider.GetRequiredService<AppDbContext>());

        return services;
    }
}
