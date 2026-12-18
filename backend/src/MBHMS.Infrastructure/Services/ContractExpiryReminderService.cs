using MBHMS.Application.Common.Interfaces;
using MBHMS.Application.Features.Contracts.DTOs;
using MBHMS.Application.Features.Contracts.Interfaces;
using MBHMS.Domain.Common;
using MBHMS.Domain.Constants;
using MBHMS.Domain.Entities;
using MBHMS.Domain.Enums;
using MBHMS.Domain.Exceptions;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging;

namespace MBHMS.Infrastructure.Services;

public class ContractExpiryReminderService : IContractExpiryReminderService
{
    private readonly IApplicationDbContext _dbContext;
    private readonly ICurrentUserService _currentUserService;
    private readonly IDateTimeProvider _dateTimeProvider;
    private readonly IEmailService _emailService;
    private readonly IConfiguration _configuration;
    private readonly ILogger<ContractExpiryReminderService> _logger;

    public ContractExpiryReminderService(
        IApplicationDbContext dbContext,
        ICurrentUserService currentUserService,
        IDateTimeProvider dateTimeProvider,
        IEmailService emailService,
        IConfiguration configuration,
        ILogger<ContractExpiryReminderService> logger)
    {
        _dbContext = dbContext;
        _currentUserService = currentUserService;
        _dateTimeProvider = dateTimeProvider;
        _emailService = emailService;
        _configuration = configuration;
        _logger = logger;
    }

    public async Task<IReadOnlyList<ExpiringContractSummaryDto>> GetExpiringContractsAsync(
        int withinDays = BusinessRulesConstants.ContractExpiryReminderDays,
        CancellationToken cancellationToken = default)
    {
        if (!_currentUserService.IsOwner && !_currentUserService.IsManager && !_currentUserService.IsTenant)
        {
            throw new ForbiddenAccessException("Bạn không có quyền xem danh sách hợp đồng sắp hết hạn.");
        }

        var normalizedDays = Math.Clamp(withinDays, 1, 90);
        var today = _dateTimeProvider.Today;
        var maxEndDate = today.AddDays(normalizedDays);

        var renewedPreviousIds = await _dbContext.Contracts
            .IgnoreQueryFilters()
            .AsNoTracking()
            .Where(c => !c.IsDeleted && c.PreviousContractId.HasValue)
            .Select(c => c.PreviousContractId!.Value)
            .ToListAsync(cancellationToken);
        var renewedIdSet = renewedPreviousIds.ToHashSet();

        // Global Query Filter trên AppDbContext tự động lọc !IsDeleted, dãy Manager (BR-14) và hợp đồng chính chủ Tenant (FR-14)
        var contracts = await _dbContext.Contracts
            .AsNoTracking()
            .Where(c => c.Status == ContractStatus.Active
                        && c.EndDate >= today
                        && c.EndDate <= maxEndDate)
            .Include(c => c.Room)
                .ThenInclude(r => r.Building)
            .Include(c => c.RepresentativeTenant)
            .OrderBy(c => c.EndDate)
            .ThenBy(c => c.Room.RoomNumber)
            .ToListAsync(cancellationToken);

        return contracts
            .Where(c => !renewedIdSet.Contains(c.Id))
            .Select(c => MapToSummaryDto(c, today))
            .ToList();
    }

    public async Task<ContractExpiryReminderRunResultDto> ProcessExpiringContractsAsync(
        CancellationToken cancellationToken = default)
    {
        var nowOffset = _dateTimeProvider.NowOffset;
        var today = _dateTimeProvider.Today;
        var windowDays = BusinessRulesConstants.ContractExpiryReminderDays;
        var maxEndDate = today.AddDays(windowDays);

        var renewedPreviousIds = await _dbContext.Contracts
            .IgnoreQueryFilters()
            .AsNoTracking()
            .Where(c => !c.IsDeleted && c.PreviousContractId.HasValue)
            .Select(c => c.PreviousContractId!.Value)
            .ToListAsync(cancellationToken);
        var renewedIdSet = renewedPreviousIds.ToHashSet();

        var expiringContracts = await _dbContext.Contracts
            .IgnoreQueryFilters()
            .AsNoTracking()
            .Where(c => !c.IsDeleted
                        && c.Status == ContractStatus.Active
                        && c.EndDate >= today
                        && c.EndDate <= maxEndDate)
            .Include(c => c.Room)
                .ThenInclude(r => r.Building)
            .Include(c => c.RepresentativeTenant)
                .ThenInclude(t => t.User)
            .OrderBy(c => c.EndDate)
            .ThenBy(c => c.Room.RoomNumber)
            .ToListAsync(cancellationToken);

        expiringContracts = expiringContracts
            .Where(c => !renewedIdSet.Contains(c.Id))
            .ToList();

        var summaries = expiringContracts
            .Select(c => MapToSummaryDto(c, today))
            .ToList();

        if (expiringContracts.Count == 0)
        {
            return new ContractExpiryReminderRunResultDto
            {
                ScannedContracts = 0,
                NotificationsCreated = 0,
                EmailsSent = 0,
                SkippedDuplicates = 0,
                ProcessedAt = nowOffset,
                ExpiringContracts = summaries
            };
        }

        var managerIds = expiringContracts
            .Select(c => c.Room.Building.ManagerId)
            .Distinct()
            .ToList();

        var staffUsers = await _dbContext.Users
            .IgnoreQueryFilters()
            .AsNoTracking()
            .Where(u => !u.IsDeleted && u.IsActive && (u.Role == UserRole.Owner || managerIds.Contains(u.Id)))
            .ToListAsync(cancellationToken);

        var activeOwners = staffUsers
            .Where(u => u.Role == UserRole.Owner)
            .ToList();
        var activeManagersById = staffUsers
            .ToDictionary(u => u.Id);

        var dedupCutoff = nowOffset.AddDays(-windowDays);
        var recentContractNotifications = await _dbContext.Notifications
            .IgnoreQueryFilters()
            .AsNoTracking()
            .Where(n => n.Type == NotificationType.Contract && n.CreatedAt >= dedupCutoff)
            .Select(n => new { n.UserId, n.Title })
            .ToListAsync(cancellationToken);

        var frontendBaseUrl = GetFrontendBaseUrl();
        var newNotifications = new List<Notification>();
        var pendingEmails = new List<(string Email, string Subject, string HtmlBody, string ContractCode)>();
        var createdInThisRun = new HashSet<(Guid UserId, string ContractCode)>();
        var skippedDuplicates = 0;

        foreach (var contract in expiringContracts)
        {
            var daysRemaining = contract.EndDate.DayNumber - today.DayNumber;
            var recipients = new List<(User User, bool IsStaff)>();
            var addedUserIds = new HashSet<Guid>();

            foreach (var owner in activeOwners)
            {
                if (addedUserIds.Add(owner.Id))
                {
                    recipients.Add((owner, true));
                }
            }

            if (activeManagersById.TryGetValue(contract.Room.Building.ManagerId, out var manager)
                && addedUserIds.Add(manager.Id))
            {
                recipients.Add((manager, true));
            }

            var tenantUser = contract.RepresentativeTenant.User;
            if (tenantUser is not null
                && !tenantUser.IsDeleted
                && tenantUser.IsActive
                && addedUserIds.Add(tenantUser.Id))
            {
                recipients.Add((tenantUser, false));
            }

            var title = $"Hợp đồng {contract.ContractCode} sắp hết hạn";
            var remainingPhrase = daysRemaining == 0
                ? "hết hạn hôm nay"
                : $"còn {daysRemaining} ngày nữa hết hạn";

            foreach (var (recipient, isStaff) in recipients)
            {
                var alreadyNotified = createdInThisRun.Contains((recipient.Id, contract.ContractCode))
                    || recentContractNotifications.Any(n =>
                        n.UserId == recipient.Id
                        && n.Title.Contains(contract.ContractCode, StringComparison.OrdinalIgnoreCase));

                if (alreadyNotified)
                {
                    skippedDuplicates++;
                    continue;
                }

                createdInThisRun.Add((recipient.Id, contract.ContractCode));

                var content = isStaff
                    ? $"Phòng {contract.Room.RoomNumber} ({contract.Room.Building.Name}) của khách {contract.RepresentativeTenant.FullName} {remainingPhrase} (ngày {contract.EndDate:dd/MM/yyyy}). Vui lòng liên hệ gia hạn hoặc chuẩn bị trả phòng."
                    : $"Hợp đồng {contract.ContractCode} tại Phòng {contract.Room.RoomNumber} ({contract.Room.Building.Name}) {remainingPhrase} (ngày {contract.EndDate:dd/MM/yyyy}). Vui lòng liên hệ quản lý nếu muốn gia hạn.";

                newNotifications.Add(new Notification
                {
                    Id = Guid.CreateVersion7(),
                    UserId = recipient.Id,
                    Title = title,
                    Content = content,
                    Type = NotificationType.Contract,
                    IsRead = false,
                    CreatedAt = nowOffset
                });

                if (!string.IsNullOrWhiteSpace(recipient.Email))
                {
                    var actionPath = isStaff ? "/contracts" : "/my-contracts";
                    var (subject, htmlBody) = EmailTemplateBuilder.BuildContractExpiringReminderEmail(
                        recipient.FullName,
                        contract.ContractCode,
                        contract.Room.RoomNumber,
                        contract.Room.Building.Name,
                        contract.EndDate,
                        daysRemaining,
                        isStaff,
                        $"{frontendBaseUrl}{actionPath}");

                    pendingEmails.Add((recipient.Email, subject, htmlBody, contract.ContractCode));
                }
            }
        }

        if (newNotifications.Count > 0)
        {
            await _dbContext.Notifications.AddRangeAsync(newNotifications, cancellationToken);
            await _dbContext.SaveChangesAsync(cancellationToken);
        }

        var emailsSent = 0;
        foreach (var email in pendingEmails)
        {
            try
            {
                await _emailService.SendEmailAsync(
                    email.Email,
                    email.Subject,
                    email.HtmlBody,
                    isHtml: true,
                    cancellationToken: cancellationToken);
                emailsSent++;
            }
            catch (Exception ex)
            {
                _logger.LogWarning(
                    ex,
                    "Không thể gửi email nhắc hết hạn hợp đồng {ContractCode} tới {Email}. Thông báo In-app đã được lưu.",
                    email.ContractCode,
                    email.Email);
            }
        }

        return new ContractExpiryReminderRunResultDto
        {
            ScannedContracts = expiringContracts.Count,
            NotificationsCreated = newNotifications.Count,
            EmailsSent = emailsSent,
            SkippedDuplicates = skippedDuplicates,
            ProcessedAt = nowOffset,
            ExpiringContracts = summaries
        };
    }

    private string GetFrontendBaseUrl()
    {
        var configured = _configuration["App:FrontendUrl"]
            ?? _configuration["Cors:AllowedOrigins:0"]
            ?? "http://localhost:3000";
        return configured.TrimEnd('/');
    }

    private static ExpiringContractSummaryDto MapToSummaryDto(Contract contract, DateOnly today)
    {
        return new ExpiringContractSummaryDto
        {
            ContractId = contract.Id,
            ContractCode = contract.ContractCode,
            RoomId = contract.RoomId,
            RoomNumber = contract.Room.RoomNumber,
            BuildingId = contract.Room.BuildingId,
            BuildingName = contract.Room.Building?.Name ?? string.Empty,
            RepresentativeName = contract.RepresentativeTenant.FullName,
            RepresentativePhone = contract.RepresentativeTenant.PhoneNumber,
            EndDate = contract.EndDate,
            DaysRemaining = contract.EndDate.DayNumber - today.DayNumber,
            MonthlyRent = contract.MonthlyRent
        };
    }
}
