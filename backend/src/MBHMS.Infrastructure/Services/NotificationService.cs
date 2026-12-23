using FluentValidation;
using MBHMS.Application.Common.Interfaces;
using MBHMS.Application.Common.Models;
using MBHMS.Application.Features.Notifications.DTOs;
using MBHMS.Application.Features.Notifications.Interfaces;
using MBHMS.Domain.Common;
using MBHMS.Domain.Entities;
using MBHMS.Domain.Enums;
using MBHMS.Domain.Exceptions;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using ValidationException = MBHMS.Domain.Exceptions.ValidationException;

namespace MBHMS.Infrastructure.Services;

public class NotificationService : INotificationService
{
    private readonly IApplicationDbContext _dbContext;
    private readonly ICurrentUserService _currentUserService;
    private readonly IDateTimeProvider _dateTimeProvider;
    private readonly IEmailService _emailService;
    private readonly IConfiguration _configuration;
    private readonly IValidator<BroadcastBuildingNotificationRequestDto> _broadcastValidator;

    public NotificationService(
        IApplicationDbContext dbContext,
        ICurrentUserService currentUserService,
        IDateTimeProvider dateTimeProvider,
        IEmailService emailService,
        IConfiguration configuration,
        IValidator<BroadcastBuildingNotificationRequestDto> broadcastValidator)
    {
        _dbContext = dbContext;
        _currentUserService = currentUserService;
        _dateTimeProvider = dateTimeProvider;
        _emailService = emailService;
        _configuration = configuration;
        _broadcastValidator = broadcastValidator;
    }

    public async Task<NotificationInboxDto> GetMyNotificationsAsync(
        NotificationListQueryDto query,
        CancellationToken cancellationToken = default)
    {
        var currentUserId = EnsureAuthenticatedUserId();

        var page = Math.Max(1, query.Page);
        var pageSize = Math.Clamp(query.PageSize, 1, 100);

        NotificationType? typeFilter = null;
        if (!string.IsNullOrWhiteSpace(query.Type))
        {
            typeFilter = ParseType(query.Type);
        }

        // Tận dụng Composite Index IX_Notifications_UserId_IsRead để đếm nhanh số tin chưa đọc
        var unreadCount = await _dbContext.Notifications
            .AsNoTracking()
            .CountAsync(n => n.UserId == currentUserId && !n.IsRead, cancellationToken);

        var notificationsQuery = _dbContext.Notifications
            .AsNoTracking()
            .Where(n => n.UserId == currentUserId);

        if (query.UnreadOnly)
        {
            notificationsQuery = notificationsQuery.Where(n => !n.IsRead);
        }

        if (typeFilter.HasValue)
        {
            notificationsQuery = notificationsQuery.Where(n => n.Type == typeFilter.Value);
        }

        var totalCount = await notificationsQuery.CountAsync(cancellationToken);

        var items = await notificationsQuery
            .OrderByDescending(n => n.CreatedAt)
            .ThenByDescending(n => n.Id)
            .Skip((page - 1) * pageSize)
            .Take(pageSize)
            .ToListAsync(cancellationToken);

        var isTenant = _currentUserService.IsTenant;
        var dtos = items.Select(n => new NotificationItemDto
        {
            Id = n.Id,
            Title = n.Title,
            Content = n.Content,
            Type = n.Type.ToString().ToUpperInvariant(),
            TypeLabel = GetTypeLabel(n.Type),
            IsRead = n.IsRead,
            TargetUrl = ResolveTargetUrl(n.Type, isTenant),
            CreatedAt = n.CreatedAt
        }).ToList();

        return new NotificationInboxDto
        {
            UnreadCount = unreadCount,
            Page = new PagedResponse<NotificationItemDto>(dtos, totalCount, page, pageSize)
        };
    }

    public async Task<MarkNotificationsReadResultDto> MarkAsReadAsync(
        Guid notificationId,
        CancellationToken cancellationToken = default)
    {
        var currentUserId = EnsureAuthenticatedUserId();

        var notification = await _dbContext.Notifications
            .IgnoreQueryFilters()
            .Include(n => n.User)
            .FirstOrDefaultAsync(
                n => n.Id == notificationId && !n.User.IsDeleted,
                cancellationToken);

        if (notification is null)
        {
            throw new NotFoundException("Thông báo", notificationId);
        }

        if (notification.UserId != currentUserId)
        {
            throw new ForbiddenAccessException("Bạn không có quyền thao tác trên thông báo của người dùng khác.");
        }

        var markedCount = 0;
        if (!notification.IsRead)
        {
            notification.IsRead = true;
            await _dbContext.SaveChangesAsync(cancellationToken);
            markedCount = 1;
        }

        var unreadCount = await _dbContext.Notifications
            .AsNoTracking()
            .CountAsync(n => n.UserId == currentUserId && !n.IsRead, cancellationToken);

        return new MarkNotificationsReadResultDto
        {
            UnreadCount = unreadCount,
            MarkedCount = markedCount
        };
    }

    public async Task<MarkNotificationsReadResultDto> MarkAllAsReadAsync(
        CancellationToken cancellationToken = default)
    {
        var currentUserId = EnsureAuthenticatedUserId();

        var unreadNotifications = await _dbContext.Notifications
            .Where(n => n.UserId == currentUserId && !n.IsRead)
            .ToListAsync(cancellationToken);

        if (unreadNotifications.Count > 0)
        {
            foreach (var item in unreadNotifications)
            {
                item.IsRead = true;
            }

            await _dbContext.SaveChangesAsync(cancellationToken);
        }

        return new MarkNotificationsReadResultDto
        {
            UnreadCount = 0,
            MarkedCount = unreadNotifications.Count
        };
    }

    public async Task<BroadcastNotificationResultDto> BroadcastToBuildingAsync(
        BroadcastBuildingNotificationRequestDto request,
        CancellationToken cancellationToken = default)
    {
        var currentUserId = EnsureAuthenticatedUserId();

        if (!_currentUserService.IsOwner)
        {
            throw new ForbiddenAccessException("Chỉ Chủ trọ mới có quyền gửi thông báo chung cho cả dãy.");
        }

        var validationResult = await _broadcastValidator.ValidateAsync(request, cancellationToken);
        if (!validationResult.IsValid)
        {
            var errors = validationResult.Errors
                .GroupBy(e => e.PropertyName)
                .ToDictionary(g => g.Key, g => g.Select(e => e.ErrorMessage).ToArray());
            throw new ValidationException(errors);
        }

        var building = await _dbContext.Buildings
            .IgnoreQueryFilters()
            .AsNoTracking()
            .FirstOrDefaultAsync(b => b.Id == request.BuildingId && !b.IsDeleted, cancellationToken);

        if (building is null)
        {
            throw new NotFoundException("Dãy trọ", request.BuildingId);
        }

        var activeContracts = await _dbContext.Contracts
            .IgnoreQueryFilters()
            .AsNoTracking()
            .Include(c => c.Room)
            .Include(c => c.RepresentativeTenant)
                .ThenInclude(t => t.User)
            .Where(c => !c.IsDeleted
                && c.Status == ContractStatus.Active
                && !c.Room.IsDeleted
                && c.Room.BuildingId == building.Id
                && !c.RepresentativeTenant.IsDeleted)
            .ToListAsync(cancellationToken);

        var uniqueTenants = activeContracts
            .Select(c => c.RepresentativeTenant)
            .GroupBy(t => t.Id)
            .Select(g => g.First())
            .ToList();

        if (uniqueTenants.Count == 0)
        {
            throw new BusinessRuleException(
                "FR-38",
                $"Dãy trọ '{building.Name}' hiện chưa có khách thuê đang ở để gửi thông báo.");
        }

        var now = _dateTimeProvider.NowOffset;
        var trimmedTitle = request.Title.Trim();
        var trimmedContent = request.Content.Trim();
        var inAppContent = $"[{building.Name}] {trimmedContent}";

        var notificationsToInsert = new List<Notification>();
        foreach (var tenant in uniqueTenants)
        {
            if (tenant.UserId.HasValue
                && tenant.User is not null
                && !tenant.User.IsDeleted
                && tenant.User.IsActive)
            {
                notificationsToInsert.Add(new Notification
                {
                    Id = Guid.CreateVersion7(),
                    UserId = tenant.UserId.Value,
                    Title = trimmedTitle,
                    Content = inAppContent,
                    Type = NotificationType.System,
                    IsRead = false,
                    CreatedAt = now
                });
            }
        }

        if (notificationsToInsert.Count > 0)
        {
            _dbContext.Notifications.AddRange(notificationsToInsert);
            await _dbContext.SaveChangesAsync(cancellationToken);
        }

        var emailSentCount = 0;
        var emailFailedCount = 0;

        if (request.SendEmail)
        {
            var senderName = await _dbContext.Users
                .IgnoreQueryFilters()
                .AsNoTracking()
                .Where(u => u.Id == currentUserId && !u.IsDeleted)
                .Select(u => u.FullName)
                .FirstOrDefaultAsync(cancellationToken) ?? "Chủ trọ";

            var frontendBaseUrl = (_configuration["Frontend:BaseUrl"] ?? "http://localhost:3000").TrimEnd('/');
            var portalUrl = $"{frontendBaseUrl}/portal";

            foreach (var tenant in uniqueTenants)
            {
                var recipientEmail = !string.IsNullOrWhiteSpace(tenant.User?.Email)
                    ? tenant.User.Email
                    : tenant.Email;

                if (string.IsNullOrWhiteSpace(recipientEmail))
                {
                    continue;
                }

                try
                {
                    var (subject, htmlBody) = EmailTemplateBuilder.BuildBuildingBroadcastEmail(
                        recipientName: tenant.FullName,
                        buildingName: building.Name,
                        title: trimmedTitle,
                        content: trimmedContent,
                        senderName: senderName,
                        sentAt: now,
                        actionUrl: portalUrl);

                    await _emailService.SendEmailAsync(
                        recipientEmail,
                        subject,
                        htmlBody,
                        isHtml: true,
                        cancellationToken);

                    emailSentCount++;
                }
                catch
                {
                    emailFailedCount++;
                }
            }
        }

        return new BroadcastNotificationResultDto
        {
            BuildingId = building.Id,
            BuildingName = building.Name,
            Title = trimmedTitle,
            RecipientCount = uniqueTenants.Count,
            InAppSentCount = notificationsToInsert.Count,
            EmailSentCount = emailSentCount,
            EmailFailedCount = emailFailedCount,
            SentAt = now
        };
    }

    private Guid EnsureAuthenticatedUserId()
    {
        if (!_currentUserService.IsAuthenticated || !_currentUserService.UserId.HasValue)
        {
            throw new UnauthorizedAccessException("Vui lòng đăng nhập để xem thông báo.");
        }

        return _currentUserService.UserId.Value;
    }

    private static NotificationType ParseType(string raw)
    {
        return raw.Trim().ToUpperInvariant() switch
        {
            "INVOICE" => NotificationType.Invoice,
            "TICKET" => NotificationType.Ticket,
            "CONTRACT" => NotificationType.Contract,
            "SYSTEM" => NotificationType.System,
            _ => throw new BusinessRuleException(
                "FR-36",
                "Loại thông báo không hợp lệ. Chỉ chấp nhận INVOICE, TICKET, CONTRACT hoặc SYSTEM.")
        };
    }

    private static string GetTypeLabel(NotificationType type)
    {
        return type switch
        {
            NotificationType.Invoice => "Hóa đơn",
            NotificationType.Ticket => "Sự cố",
            NotificationType.Contract => "Hợp đồng",
            NotificationType.System => "Hệ thống",
            _ => "Hệ thống"
        };
    }

    private static string ResolveTargetUrl(NotificationType type, bool isTenant)
    {
        return type switch
        {
            NotificationType.Invoice => isTenant ? "/my-invoices" : "/invoices",
            NotificationType.Ticket => isTenant ? "/my-tickets" : "/tickets",
            NotificationType.Contract => isTenant ? "/my-contracts" : "/contracts",
            _ => isTenant ? "/portal" : "/dashboard"
        };
    }
}
