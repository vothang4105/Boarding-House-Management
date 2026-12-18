using MBHMS.Application.Features.Contracts.Interfaces;
using MBHMS.Domain.Common;
using MBHMS.Domain.Constants;

namespace MBHMS.WebApi.BackgroundServices;

/// <summary>
/// Background Job chạy tự động lúc 08:00 hàng ngày (UTC+7) quét hợp đồng sắp hết hạn trong 30 ngày (FR-13, NFR-13).
/// </summary>
public class ContractExpiryReminderBackgroundService : BackgroundService
{
    private readonly IServiceScopeFactory _scopeFactory;
    private readonly IDateTimeProvider _dateTimeProvider;
    private readonly IConfiguration _configuration;
    private readonly ILogger<ContractExpiryReminderBackgroundService> _logger;

    public ContractExpiryReminderBackgroundService(
        IServiceScopeFactory scopeFactory,
        IDateTimeProvider dateTimeProvider,
        IConfiguration configuration,
        ILogger<ContractExpiryReminderBackgroundService> logger)
    {
        _scopeFactory = scopeFactory;
        _dateTimeProvider = dateTimeProvider;
        _configuration = configuration;
        _logger = logger;
    }

    public static TimeSpan CalculateDelayUntilNextRun(
        DateTimeOffset nowUtcPlus7,
        int targetHour = BusinessRulesConstants.ContractExpiryReminderRunHour)
    {
        var clampedHour = Math.Clamp(targetHour, 0, 23);
        var todayTarget = new DateTimeOffset(
            nowUtcPlus7.Year,
            nowUtcPlus7.Month,
            nowUtcPlus7.Day,
            clampedHour,
            0,
            0,
            nowUtcPlus7.Offset);

        var nextRun = nowUtcPlus7 < todayTarget
            ? todayTarget
            : todayTarget.AddDays(1);

        return nextRun - nowUtcPlus7;
    }

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        var enabled = _configuration.GetValue("BackgroundJobs:ContractExpiryReminder:Enabled", true);
        if (!enabled)
        {
            _logger.LogInformation("Background Job nhắc hợp đồng sắp hết hạn (FR-13) đang tạm tắt qua cấu hình.");
            return;
        }

        var runHour = _configuration.GetValue(
            "BackgroundJobs:ContractExpiryReminder:RunHour",
            BusinessRulesConstants.ContractExpiryReminderRunHour);

        while (!stoppingToken.IsCancellationRequested)
        {
            var delay = CalculateDelayUntilNextRun(_dateTimeProvider.NowOffset, runHour);
            _logger.LogInformation(
                "Đã lập lịch quét hợp đồng sắp hết hạn sau {DelayHours:F2} giờ (lúc {RunHour:00}:00 UTC+7).",
                delay.TotalHours,
                runHour);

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
                var reminderService = scope.ServiceProvider.GetRequiredService<IContractExpiryReminderService>();
                var result = await reminderService.ProcessExpiringContractsAsync(stoppingToken);

                _logger.LogInformation(
                    "Hoàn tất quét hợp đồng sắp hết hạn (FR-13): Quét {Scanned} HĐ, tạo {Created} thông báo, gửi {Sent} email, bỏ qua trùng {Skipped}.",
                    result.ScannedContracts,
                    result.NotificationsCreated,
                    result.EmailsSent,
                    result.SkippedDuplicates);
            }
            catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
            {
                break;
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Lỗi không mong muốn khi chạy Background Job nhắc hợp đồng sắp hết hạn (FR-13).");
            }
        }
    }
}
