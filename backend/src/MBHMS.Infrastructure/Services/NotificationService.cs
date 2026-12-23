using MBHMS.Application.Common.Interfaces;
using MBHMS.Application.Common.Models;
using MBHMS.Application.Features.Notifications.DTOs;
using MBHMS.Application.Features.Notifications.Interfaces;
using MBHMS.Domain.Enums;
using MBHMS.Domain.Exceptions;
using Microsoft.EntityFrameworkCore;

namespace MBHMS.Infrastructure.Services;

public class NotificationService : INotificationService
{
    private readonly IApplicationDbContext _dbContext;
    private readonly ICurrentUserService _currentUserService;

    public NotificationService(
        IApplicationDbContext dbContext,
        ICurrentUserService currentUserService)
    {
        _dbContext = dbContext;
        _currentUserService = currentUserService;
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
