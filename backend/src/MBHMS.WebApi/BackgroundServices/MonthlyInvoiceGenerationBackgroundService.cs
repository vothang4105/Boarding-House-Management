using MBHMS.Application.Features.Invoices.DTOs;
using MBHMS.Application.Features.Invoices.Interfaces;
using MBHMS.Domain.Common;
using MBHMS.Domain.Constants;

namespace MBHMS.WebApi.BackgroundServices;

/// <summary>
/// Background Job chạy tự động lúc 00:00 ngày 28 hàng tháng (Asia/Ho_Chi_Minh UTC+7)
/// để sinh hóa đơn hàng loạt cho toàn bộ hợp đồng đang hiệu lực (FR-21, BR-07, NFR-02, NFR-13).
/// </summary>
public class MonthlyInvoiceGenerationBackgroundService : BackgroundService
{
    private static readonly TimeSpan MaxSingleDelay = TimeSpan.FromDays(1);

    private readonly IServiceScopeFactory _scopeFactory;
    private readonly IDateTimeProvider _dateTimeProvider;
    private readonly IConfiguration _configuration;
    private readonly ILogger<MonthlyInvoiceGenerationBackgroundService> _logger;

    public MonthlyInvoiceGenerationBackgroundService(
        IServiceScopeFactory scopeFactory,
        IDateTimeProvider dateTimeProvider,
        IConfiguration configuration,
        ILogger<MonthlyInvoiceGenerationBackgroundService> logger)
    {
        _scopeFactory = scopeFactory;
        _dateTimeProvider = dateTimeProvider;
        _configuration = configuration;
        _logger = logger;
    }

    public static TimeSpan CalculateDelayUntilNextRun(
        DateTimeOffset nowUtcPlus7,
        int targetDay = BusinessRulesConstants.InvoiceGenerationDay,
        int targetHour = 0)
    {
        var clampedDay = Math.Clamp(targetDay, 1, 28);
        var clampedHour = Math.Clamp(targetHour, 0, 23);

        var currentMonthTarget = new DateTimeOffset(
            nowUtcPlus7.Year,
            nowUtcPlus7.Month,
            clampedDay,
            clampedHour,
            0,
            0,
            nowUtcPlus7.Offset);

        var nextRun = nowUtcPlus7 < currentMonthTarget
            ? currentMonthTarget
            : currentMonthTarget.AddMonths(1);

        return nextRun - nowUtcPlus7;
    }

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        var enabled = _configuration.GetValue("BackgroundJobs:MonthlyInvoiceGeneration:Enabled", true);
        if (!enabled)
        {
            _logger.LogInformation("Background Job tự động sinh hóa đơn ngày 28 (FR-21) đang tạm tắt qua cấu hình.");
            return;
        }

        var runDay = _configuration.GetValue(
            "BackgroundJobs:MonthlyInvoiceGeneration:RunDay",
            BusinessRulesConstants.InvoiceGenerationDay);
        var runHour = _configuration.GetValue("BackgroundJobs:MonthlyInvoiceGeneration:RunHour", 0);

        while (!stoppingToken.IsCancellationRequested)
        {
            var remaining = CalculateDelayUntilNextRun(_dateTimeProvider.NowOffset, runDay, runHour);
            _logger.LogInformation(
                "Đã lập lịch sinh hóa đơn tự động sau {DelayDays:F2} ngày (lúc {RunHour:00}:00 ngày {RunDay} UTC+7).",
                remaining.TotalDays,
                runHour,
                runDay);

            try
            {
                while (remaining > TimeSpan.Zero)
                {
                    var chunk = remaining > MaxSingleDelay ? MaxSingleDelay : remaining;
                    await Task.Delay(chunk, stoppingToken);
                    remaining -= chunk;
                }
            }
            catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
            {
                break;
            }

            try
            {
                var billingMonth = _dateTimeProvider.NowOffset.ToString("yyyy-MM");
                using var scope = _scopeFactory.CreateScope();
                var invoiceService = scope.ServiceProvider.GetRequiredService<IInvoiceService>();

                var result = await invoiceService.GenerateMonthlyInvoicesAsync(
                    new GenerateMonthlyInvoicesRequestDto
                    {
                        BillingMonth = billingMonth,
                        BuildingId = null,
                        AllowPartial = true
                    },
                    isSystemCronjob: true,
                    cancellationToken: stoppingToken);

                _logger.LogInformation(
                    "Hoàn tất Cronjob sinh hóa đơn kỳ {BillingMonth} (FR-21): Tạo mới {Generated}, bỏ qua trùng {Skipped}, thiếu số điện {Missing}, thời gian {ElapsedMs}ms.",
                    result.BillingMonth,
                    result.GeneratedCount,
                    result.SkippedExistingCount,
                    result.MissingElectricityReadingRooms.Count,
                    result.ExecutionTimeMs);
            }
            catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
            {
                break;
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Lỗi không mong muốn khi chạy Background Job sinh hóa đơn ngày 28 (FR-21).");
            }
        }
    }
}
