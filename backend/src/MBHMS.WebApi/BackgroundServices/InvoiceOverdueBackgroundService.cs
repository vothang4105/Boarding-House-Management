using MBHMS.Application.Features.Invoices.Interfaces;
using MBHMS.Domain.Common;

namespace MBHMS.WebApi.BackgroundServices;

/// <summary>
/// Background Job chạy tự động hàng ngày lúc 00:05 (Asia/Ho_Chi_Minh UTC+7) — ngay sau mốc 23:59 ngày 05 —
/// để chuyển hóa đơn SENT quá hạn sang OVERDUE (FR-27, FR-28, BR-08, BR-09) và nhắc nợ mốc >= 3 ngày (FR-37).
/// </summary>
public class InvoiceOverdueBackgroundService : BackgroundService
{
    public const int DefaultRunHour = 0;
    public const int DefaultRunMinute = 5;

    private readonly IServiceScopeFactory _scopeFactory;
    private readonly IDateTimeProvider _dateTimeProvider;
    private readonly IConfiguration _configuration;
    private readonly ILogger<InvoiceOverdueBackgroundService> _logger;

    public InvoiceOverdueBackgroundService(
        IServiceScopeFactory scopeFactory,
        IDateTimeProvider dateTimeProvider,
        IConfiguration configuration,
        ILogger<InvoiceOverdueBackgroundService> logger)
    {
        _scopeFactory = scopeFactory;
        _dateTimeProvider = dateTimeProvider;
        _configuration = configuration;
        _logger = logger;
    }

    public static TimeSpan CalculateDelayUntilNextRun(
        DateTimeOffset nowUtcPlus7,
        int targetHour = DefaultRunHour,
        int targetMinute = DefaultRunMinute)
    {
        var clampedHour = Math.Clamp(targetHour, 0, 23);
        var clampedMinute = Math.Clamp(targetMinute, 0, 59);

        var todayTarget = new DateTimeOffset(
            nowUtcPlus7.Year,
            nowUtcPlus7.Month,
            nowUtcPlus7.Day,
            clampedHour,
            clampedMinute,
            0,
            nowUtcPlus7.Offset);

        var nextRun = nowUtcPlus7 < todayTarget
            ? todayTarget
            : todayTarget.AddDays(1);

        return nextRun - nowUtcPlus7;
    }

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        var enabled = _configuration.GetValue("BackgroundJobs:InvoiceOverdue:Enabled", true);
        if (!enabled)
        {
            _logger.LogInformation("Background Job quét hóa đơn quá hạn (FR-28) đang tạm tắt qua cấu hình.");
            return;
        }

        var runHour = _configuration.GetValue("BackgroundJobs:InvoiceOverdue:RunHour", DefaultRunHour);
        var runMinute = _configuration.GetValue("BackgroundJobs:InvoiceOverdue:RunMinute", DefaultRunMinute);

        while (!stoppingToken.IsCancellationRequested)
        {
            var delay = CalculateDelayUntilNextRun(_dateTimeProvider.NowOffset, runHour, runMinute);
            _logger.LogInformation(
                "Đã lập lịch quét hóa đơn quá hạn sau {DelayHours:F2} giờ (lúc {RunHour:00}:{RunMinute:00} UTC+7).",
                delay.TotalHours,
                runHour,
                runMinute);

            try
            {
                await Task.Delay(delay, stoppingToken);
            }
            catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
            {
                break;
            }

            try
            {
                using var scope = _scopeFactory.CreateScope();
                var overdueService = scope.ServiceProvider.GetRequiredService<IInvoiceOverdueService>();
                var result = await overdueService.ProcessOverdueInvoicesAsync(stoppingToken);

                _logger.LogInformation(
                    "Hoàn tất quét hóa đơn quá hạn (FR-28): Quét {Scanned}, chuyển OVERDUE {Transitioned}, nhắc nợ >=3 ngày {Reminded}, tạo {Notifications} thông báo, gửi {Emails} email.",
                    result.ScannedCount,
                    result.TransitionedToOverdueCount,
                    result.Overdue3DayRemindersSentCount,
                    result.NotificationsCreated,
                    result.EmailsSent);
            }
            catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
            {
                break;
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Lỗi không mong muốn khi chạy Background Job quét hóa đơn quá hạn (FR-28).");
            }
        }
    }
}
