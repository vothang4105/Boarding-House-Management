using System.Text.RegularExpressions;
using MBHMS.Domain.Entities;
using MBHMS.Infrastructure.Persistence;
using MBHMS.Infrastructure.Persistence.Interceptors;
using MBHMS.Infrastructure.Services;
using MBHMS.WebApi.BackgroundServices;
using Microsoft.EntityFrameworkCore;
using Xunit;

namespace MBHMS.UnitTests.Infrastructure;

public class TimezoneAndBackupPolicyTests
{
    private static string ResolveRepoRoot()
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir is not null)
        {
            if (File.Exists(Path.Combine(dir.FullName, "docker-compose.yml"))
                && Directory.Exists(Path.Combine(dir.FullName, "backend")))
            {
                return dir.FullName;
            }
            dir = dir.Parent;
        }

        throw new DirectoryNotFoundException("Không tìm thấy thư mục gốc repository MBHMS.");
    }

    [Fact]
    public void DateTimeProvider_AlwaysReturnsVietnamUtcPlus7Offset()
    {
        var provider = new DateTimeProvider();

        Assert.Equal(TimeSpan.FromHours(7), provider.NowOffset.Offset);
        var diffSeconds = Math.Abs((provider.NowOffset.UtcDateTime - provider.UtcNow).TotalSeconds);
        Assert.True(diffSeconds < 2, $"Lệch thời gian giữa NowOffset và UtcNow quá lớn: {diffSeconds}s");
    }

    [Fact]
    public void DateTimeProvider_TodayMatchesVietnamLocalDate_NotUtcDate()
    {
        var provider = new DateTimeProvider();
        var expectedVietnamToday = DateOnly.FromDateTime(provider.NowOffset.DateTime);

        Assert.Equal(expectedVietnamToday, provider.Today);
        Assert.Equal(DateOnly.FromDateTime(provider.Now), provider.Today);
    }

    [Fact]
    public void VietnamDateTimeOffsetConverter_NormalizesToUtcOnWrite_AndRestoresUtcPlus7OnRead()
    {
        var clock = new DateTimeProvider();
        var options = new DbContextOptionsBuilder<AppDbContext>()
            .UseInMemoryDatabase(Guid.NewGuid().ToString("N"))
            .Options;
        using var db = new AppDbContext(options, new AuditableEntitySaveChangesInterceptor(clock));

        var createdAtProperty = db.Model
            .FindEntityType(typeof(Notification))!
            .FindProperty(nameof(Notification.CreatedAt))!;
        var converter = createdAtProperty.GetValueConverter();

        Assert.NotNull(converter);

        // 01:30 ngày 28/01/2027 giờ Việt Nam (+07:00) == 18:30 ngày 27/01/2027 UTC
        var vietnamTime = new DateTimeOffset(2027, 1, 28, 1, 30, 0, TimeSpan.FromHours(7));
        var storedUtc = Assert.IsType<DateTimeOffset>(converter!.ConvertToProvider(vietnamTime));

        Assert.Equal(TimeSpan.Zero, storedUtc.Offset);
        Assert.Equal(new DateTime(2027, 1, 27, 18, 30, 0), storedUtc.DateTime);

        var restoredVietnam = Assert.IsType<DateTimeOffset>(converter.ConvertFromProvider(storedUtc));
        Assert.Equal(TimeSpan.FromHours(7), restoredVietnam.Offset);
        Assert.Equal(vietnamTime, restoredVietnam);
        Assert.Equal(28, restoredVietnam.Day);
        Assert.Equal(1, restoredVietnam.Hour);
    }

    [Fact]
    public void MonthlyInvoiceGeneration_ScheduleCalculation_RespectsUtcPlus7Day28Midnight()
    {
        // Lúc 23:00 ngày 27/01/2027 UTC+7 -> còn đúng 1 giờ tới 00:00 ngày 28/01/2027 UTC+7
        var beforeMidnight = new DateTimeOffset(2027, 1, 27, 23, 0, 0, TimeSpan.FromHours(7));
        var delay = MonthlyInvoiceGenerationBackgroundService.CalculateDelayUntilNextRun(beforeMidnight);
        Assert.Equal(TimeSpan.FromHours(1), delay);

        // Lúc 00:01 ngày 28/01/2027 UTC+7 -> lịch kế tiếp là 00:00 ngày 28/02/2027 UTC+7
        var afterMidnight = new DateTimeOffset(2027, 1, 28, 0, 1, 0, TimeSpan.FromHours(7));
        var nextMonthDelay = MonthlyInvoiceGenerationBackgroundService.CalculateDelayUntilNextRun(afterMidnight);
        var nextRun = afterMidnight + nextMonthDelay;
        Assert.Equal(new DateTimeOffset(2027, 2, 28, 0, 0, 0, TimeSpan.FromHours(7)), nextRun);
    }

    [Fact]
    public void InvoiceOverdue_ScheduleCalculation_RespectsUtcPlus7At0005()
    {
        var justBefore = new DateTimeOffset(2027, 2, 6, 0, 0, 0, TimeSpan.FromHours(7));
        var delay = InvoiceOverdueBackgroundService.CalculateDelayUntilNextRun(justBefore);
        Assert.Equal(TimeSpan.FromMinutes(5), delay);

        var afterRun = new DateTimeOffset(2027, 2, 6, 0, 10, 0, TimeSpan.FromHours(7));
        var nextDayDelay = InvoiceOverdueBackgroundService.CalculateDelayUntilNextRun(afterRun);
        Assert.Equal(new DateTimeOffset(2027, 2, 7, 0, 5, 0, TimeSpan.FromHours(7)), afterRun + nextDayDelay);
    }

    [Fact]
    public void ContractExpiryReminder_ScheduleCalculation_RespectsUtcPlus7At0800()
    {
        var morningBefore = new DateTimeOffset(2027, 1, 11, 7, 30, 0, TimeSpan.FromHours(7));
        var delay = ContractExpiryReminderBackgroundService.CalculateDelayUntilNextRun(morningBefore);
        Assert.Equal(TimeSpan.FromMinutes(30), delay);

        var morningAfter = new DateTimeOffset(2027, 1, 11, 8, 15, 0, TimeSpan.FromHours(7));
        var nextDayDelay = ContractExpiryReminderBackgroundService.CalculateDelayUntilNextRun(morningAfter);
        Assert.Equal(new DateTimeOffset(2027, 1, 12, 8, 0, 0, TimeSpan.FromHours(7)), morningAfter + nextDayDelay);
    }

    [Fact]
    public void BackupWorkflow_EnforcesDailyScheduleAnd30DayRetention_NFR10()
    {
        var repoRoot = ResolveRepoRoot();
        var workflowPath = Path.Combine(repoRoot, ".github", "workflows", "db-backup.yml");

        Assert.True(File.Exists(workflowPath), "Thiếu tệp .github/workflows/db-backup.yml");
        var yaml = File.ReadAllText(workflowPath);

        Assert.Contains("cron: \"0 19 * * *\"", yaml);
        Assert.Contains("TZ: Asia/Ho_Chi_Minh", yaml);
        Assert.Contains("pg_dump", yaml);
        Assert.Contains("retention-days: 30", yaml);
        Assert.Contains("SUPABASE_DB_URL", yaml);
        Assert.DoesNotContain("Password=", yaml);
    }

    [Fact]
    public void LocalBackupScript_ExistsAndDefaultsTo30DayRetention_NFR10()
    {
        var repoRoot = ResolveRepoRoot();
        var scriptPath = Path.Combine(repoRoot, "scripts", "backup-db.ps1");

        Assert.True(File.Exists(scriptPath), "Thiếu tệp scripts/backup-db.ps1");
        var content = File.ReadAllText(scriptPath);

        Assert.Contains("$RetentionDays = 30", content);
        Assert.Contains("TimeSpan]::FromHours(7)", content);
        Assert.Contains("SHA256", content);
        Assert.Contains("GZipStream", content);
    }

    [Fact]
    public void DockerAndDockerfile_EnforceAsiaHoChiMinhTimezone_NFR13()
    {
        var repoRoot = ResolveRepoRoot();
        var composeText = File.ReadAllText(Path.Combine(repoRoot, "docker-compose.yml"));
        var dockerfileText = File.ReadAllText(Path.Combine(repoRoot, "backend", "Dockerfile"));

        Assert.Contains("TZ: Asia/Ho_Chi_Minh", composeText);
        Assert.Contains("TZ=Asia/Ho_Chi_Minh", composeText);
        Assert.Contains("TZ=Asia/Ho_Chi_Minh", dockerfileText);
        Assert.Contains("tzdata", dockerfileText);
    }

    [Fact]
    public void InfrastructureServices_DoNotCallRawDateTimeNow_NFR13()
    {
        var repoRoot = ResolveRepoRoot();
        var servicesDir = Path.Combine(repoRoot, "backend", "src", "MBHMS.Infrastructure", "Services");
        var csFiles = Directory.GetFiles(servicesDir, "*.cs");

        Assert.NotEmpty(csFiles);

        var forbiddenPattern = new Regex(@"\bDateTime\.Now\b|\bDateTimeOffset\.Now\b", RegexOptions.Compiled);
        var violations = new List<string>();

        foreach (var file in csFiles)
        {
            var fileName = Path.GetFileName(file);
            if (fileName.Equals("DateTimeProvider.cs", StringComparison.OrdinalIgnoreCase))
            {
                continue;
            }

            var content = File.ReadAllText(file);
            if (forbiddenPattern.IsMatch(content))
            {
                violations.Add(fileName);
            }
        }

        Assert.Empty(violations);
    }
}
