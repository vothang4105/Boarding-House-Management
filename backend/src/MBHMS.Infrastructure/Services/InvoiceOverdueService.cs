using System.Globalization;
using MBHMS.Application.Common.Interfaces;
using MBHMS.Application.Features.Invoices.DTOs;
using MBHMS.Application.Features.Invoices.Interfaces;
using MBHMS.Domain.Common;
using MBHMS.Domain.Entities;
using MBHMS.Domain.Enums;
using MBHMS.Domain.Exceptions;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging;

namespace MBHMS.Infrastructure.Services;

public class InvoiceOverdueService : IInvoiceOverdueService
{
    private const int ThreeDayReminderThresholdDays = 3;
    private const string InitialTenantTitleMarker = "đã quá hạn thanh toán";
    private const string InitialStaffTitleMarker = "Công nợ quá hạn";
    private const string FollowUpTitleMarker = "Nhắc nợ quá hạn";

    private readonly IApplicationDbContext _dbContext;
    private readonly ICurrentUserService _currentUserService;
    private readonly IDateTimeProvider _dateTimeProvider;
    private readonly IEmailService _emailService;
    private readonly IConfiguration _configuration;
    private readonly ILogger<InvoiceOverdueService> _logger;

    public InvoiceOverdueService(
        IApplicationDbContext dbContext,
        ICurrentUserService currentUserService,
        IDateTimeProvider dateTimeProvider,
        IEmailService emailService,
        IConfiguration configuration,
        ILogger<InvoiceOverdueService> logger)
    {
        _dbContext = dbContext;
        _currentUserService = currentUserService;
        _dateTimeProvider = dateTimeProvider;
        _emailService = emailService;
        _configuration = configuration;
        _logger = logger;
    }

    public async Task<ProcessOverdueInvoicesResultDto> ProcessOverdueInvoicesAsync(
        CancellationToken cancellationToken = default)
    {
        var nowOffset = _dateTimeProvider.NowOffset;
        var today = DateOnly.FromDateTime(nowOffset.DateTime);

        // Quét bằng IgnoreQueryFilters() để Cronjob (không có User) bao phủ toàn hệ thống (BR-08, FR-27, FR-28).
        // Chỉ lấy SENT hoặc OVERDUE có DueDate < today (sau 23:59 ngày DueDate theo UTC+7);
        // tuyệt đối không đụng DRAFT, PAID, CANCELLED.
        var candidateInvoices = await _dbContext.Invoices
            .IgnoreQueryFilters()
            .Where(i => !i.IsDeleted
                        && (i.Status == InvoiceStatus.Sent || i.Status == InvoiceStatus.Overdue)
                        && i.DueDate < today)
            .Include(i => i.Contract)
                .ThenInclude(c => c.Room)
                    .ThenInclude(r => r.Building)
            .Include(i => i.Contract)
                .ThenInclude(c => c.RepresentativeTenant)
                    .ThenInclude(t => t.User)
            .OrderBy(i => i.DueDate)
            .ThenBy(i => i.InvoiceCode)
            .ToListAsync(cancellationToken);

        if (candidateInvoices.Count == 0)
        {
            return new ProcessOverdueInvoicesResultDto
            {
                ScannedCount = 0,
                TransitionedToOverdueCount = 0,
                Overdue3DayRemindersSentCount = 0,
                NotificationsCreated = 0,
                EmailsSent = 0,
                EmailsFailedOrSkipped = 0,
                ProcessedAt = nowOffset
            };
        }

        var managerIds = candidateInvoices
            .Select(i => i.Contract.Room.Building.ManagerId)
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
        var activeManagersById = staffUsers.ToDictionary(u => u.Id);

        var existingInvoiceNotifications = await _dbContext.Notifications
            .IgnoreQueryFilters()
            .AsNoTracking()
            .Where(n => n.Type == NotificationType.Invoice)
            .Select(n => new { n.UserId, n.Title })
            .ToListAsync(cancellationToken);

        var frontendBaseUrl = GetFrontendBaseUrl();
        var newNotifications = new List<Notification>();
        var pendingEmails = new List<(string Email, string Subject, string HtmlBody, string InvoiceCode)>();
        var transitionedCodes = new List<string>();
        var remindedCodes = new List<string>();
        var createdKeys = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var emailsFailedOrSkipped = 0;

        foreach (var invoice in candidateInvoices)
        {
            var overdueDays = Math.Max(1, today.DayNumber - invoice.DueDate.DayNumber);
            var roomNumber = invoice.Contract.Room.RoomNumber;
            var buildingName = invoice.Contract.Room.Building?.Name ?? string.Empty;
            var tenant = invoice.Contract.RepresentativeTenant;
            var tenantUser = tenant.User;
            var hasActiveTenantUser = tenantUser is not null && !tenantUser.IsDeleted && tenantUser.IsActive;

            var staffRecipients = CollectStaffRecipients(
                activeOwners,
                activeManagersById,
                invoice.Contract.Room.Building?.ManagerId ?? Guid.Empty);

            if (invoice.Status == InvoiceStatus.Sent)
            {
                // BR-08 & BR-09: Chuyển SENT -> OVERDUE và giữ nguyên TotalAmount (không cộng lãi phạt).
                invoice.Status = InvoiceStatus.Overdue;
                transitionedCodes.Add(invoice.InvoiceCode);

                // 1. Thông báo & Email cho Khách thuê
                if (hasActiveTenantUser && tenantUser is not null)
                {
                    var tenantKey = $"{tenantUser.Id}|{invoice.InvoiceCode}|{InitialTenantTitleMarker}";
                    var alreadySentToTenant = createdKeys.Contains(tenantKey)
                        || existingInvoiceNotifications.Any(n =>
                            n.UserId == tenantUser.Id
                            && n.Title.Contains(invoice.InvoiceCode, StringComparison.OrdinalIgnoreCase)
                            && n.Title.Contains(InitialTenantTitleMarker, StringComparison.OrdinalIgnoreCase));

                    if (!alreadySentToTenant)
                    {
                        createdKeys.Add(tenantKey);
                        newNotifications.Add(new Notification
                        {
                            Id = Guid.CreateVersion7(),
                            UserId = tenantUser.Id,
                            Title = $"Hóa đơn {invoice.InvoiceCode} {InitialTenantTitleMarker}",
                            Content = $"Hóa đơn kỳ {invoice.BillingMonth} Phòng {roomNumber} ({FormatVnd(invoice.TotalAmount)}) đã quá hạn {overdueDays} ngày (hạn {invoice.DueDate:dd/MM/yyyy}). Vui lòng thanh toán sớm.",
                            Type = NotificationType.Invoice,
                            IsRead = false,
                            CreatedAt = nowOffset
                        });

                        if (!string.IsNullOrWhiteSpace(tenantUser.Email))
                        {
                            var (subject, htmlBody) = EmailTemplateBuilder.BuildInvoiceOverdueReminderEmail(
                                tenant.FullName,
                                invoice.InvoiceCode,
                                invoice.BillingMonth,
                                roomNumber,
                                buildingName,
                                invoice.DueDate,
                                overdueDays,
                                invoice.TotalAmount,
                                isThreeDayFollowUp: false,
                                actionUrl: $"{frontendBaseUrl}/my-invoices");

                            pendingEmails.Add((tenantUser.Email, subject, htmlBody, invoice.InvoiceCode));
                        }
                        else
                        {
                            emailsFailedOrSkipped++;
                        }
                    }
                }
                else
                {
                    emailsFailedOrSkipped++;
                }

                // 2. Thông báo In-app cho Chủ nhà & Quản lý dãy
                foreach (var staff in staffRecipients)
                {
                    var staffKey = $"{staff.Id}|{invoice.InvoiceCode}|{InitialStaffTitleMarker}";
                    var alreadySentToStaff = createdKeys.Contains(staffKey)
                        || existingInvoiceNotifications.Any(n =>
                            n.UserId == staff.Id
                            && n.Title.Contains(invoice.InvoiceCode, StringComparison.OrdinalIgnoreCase)
                            && n.Title.Contains(InitialStaffTitleMarker, StringComparison.OrdinalIgnoreCase));

                    if (alreadySentToStaff)
                    {
                        continue;
                    }

                    createdKeys.Add(staffKey);
                    newNotifications.Add(new Notification
                    {
                        Id = Guid.CreateVersion7(),
                        UserId = staff.Id,
                        Title = $"{InitialStaffTitleMarker}: Phòng {roomNumber} ({invoice.InvoiceCode})",
                        Content = $"Hóa đơn kỳ {invoice.BillingMonth} của {tenant.FullName} đã quá hạn {overdueDays} ngày (hạn {invoice.DueDate:dd/MM/yyyy}, số tiền {FormatVnd(invoice.TotalAmount)}).",
                        Type = NotificationType.Invoice,
                        IsRead = false,
                        CreatedAt = nowOffset
                    });
                }

                continue;
            }

            // FR-37: Nhắc nợ tự động mốc quá hạn >= 3 ngày cho các hóa đơn đã ở trạng thái OVERDUE (Idempotent 1 lần)
            if (invoice.Status == InvoiceStatus.Overdue && overdueDays >= ThreeDayReminderThresholdDays)
            {
                var sentFollowUpForInvoice = false;

                if (hasActiveTenantUser && tenantUser is not null)
                {
                    var followUpTenantKey = $"{tenantUser.Id}|{invoice.InvoiceCode}|{FollowUpTitleMarker}";
                    var alreadyRemindedTenant = createdKeys.Contains(followUpTenantKey)
                        || existingInvoiceNotifications.Any(n =>
                            n.UserId == tenantUser.Id
                            && n.Title.Contains(invoice.InvoiceCode, StringComparison.OrdinalIgnoreCase)
                            && n.Title.Contains(FollowUpTitleMarker, StringComparison.OrdinalIgnoreCase));

                    if (!alreadyRemindedTenant)
                    {
                        createdKeys.Add(followUpTenantKey);
                        sentFollowUpForInvoice = true;

                        newNotifications.Add(new Notification
                        {
                            Id = Guid.CreateVersion7(),
                            UserId = tenantUser.Id,
                            Title = $"{FollowUpTitleMarker} {overdueDays} ngày: {invoice.InvoiceCode}",
                            Content = $"Hóa đơn kỳ {invoice.BillingMonth} Phòng {roomNumber} ({FormatVnd(invoice.TotalAmount)}) đã trễ hạn {overdueDays} ngày. Vui lòng hoàn tất thanh toán.",
                            Type = NotificationType.Invoice,
                            IsRead = false,
                            CreatedAt = nowOffset
                        });

                        if (!string.IsNullOrWhiteSpace(tenantUser.Email))
                        {
                            var (subject, htmlBody) = EmailTemplateBuilder.BuildInvoiceOverdueReminderEmail(
                                tenant.FullName,
                                invoice.InvoiceCode,
                                invoice.BillingMonth,
                                roomNumber,
                                buildingName,
                                invoice.DueDate,
                                overdueDays,
                                invoice.TotalAmount,
                                isThreeDayFollowUp: true,
                                actionUrl: $"{frontendBaseUrl}/my-invoices");

                            pendingEmails.Add((tenantUser.Email, subject, htmlBody, invoice.InvoiceCode));
                        }
                        else
                        {
                            emailsFailedOrSkipped++;
                        }
                    }
                }

                foreach (var staff in staffRecipients)
                {
                    var followUpStaffKey = $"{staff.Id}|{invoice.InvoiceCode}|{FollowUpTitleMarker}";
                    var alreadyRemindedStaff = createdKeys.Contains(followUpStaffKey)
                        || existingInvoiceNotifications.Any(n =>
                            n.UserId == staff.Id
                            && n.Title.Contains(invoice.InvoiceCode, StringComparison.OrdinalIgnoreCase)
                            && n.Title.Contains(FollowUpTitleMarker, StringComparison.OrdinalIgnoreCase));

                    if (alreadyRemindedStaff)
                    {
                        continue;
                    }

                    createdKeys.Add(followUpStaffKey);
                    sentFollowUpForInvoice = true;

                    newNotifications.Add(new Notification
                    {
                        Id = Guid.CreateVersion7(),
                        UserId = staff.Id,
                        Title = $"{FollowUpTitleMarker}: Phòng {roomNumber} ({invoice.InvoiceCode})",
                        Content = $"Hóa đơn {invoice.InvoiceCode} của {tenant.FullName} đã quá hạn {overdueDays} ngày ({FormatVnd(invoice.TotalAmount)}) chưa được thanh toán.",
                        Type = NotificationType.Invoice,
                        IsRead = false,
                        CreatedAt = nowOffset
                    });
                }

                if (sentFollowUpForInvoice)
                {
                    remindedCodes.Add(invoice.InvoiceCode);
                }
            }
        }

        if (newNotifications.Count > 0)
        {
            await _dbContext.Notifications.AddRangeAsync(newNotifications, cancellationToken);
        }

        if (transitionedCodes.Count > 0 || newNotifications.Count > 0)
        {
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
                emailsFailedOrSkipped++;
                _logger.LogWarning(
                    ex,
                    "Không thể gửi email nhắc hóa đơn quá hạn {InvoiceCode} tới {Email}. Trạng thái OVERDUE và thông báo In-app đã được lưu.",
                    email.InvoiceCode,
                    email.Email);
            }
        }

        return new ProcessOverdueInvoicesResultDto
        {
            ScannedCount = candidateInvoices.Count,
            TransitionedToOverdueCount = transitionedCodes.Count,
            Overdue3DayRemindersSentCount = remindedCodes.Count,
            NotificationsCreated = newNotifications.Count,
            EmailsSent = emailsSent,
            EmailsFailedOrSkipped = emailsFailedOrSkipped,
            ProcessedAt = nowOffset,
            TransitionedInvoiceCodes = transitionedCodes,
            RemindedInvoiceCodes = remindedCodes
        };
    }

    public async Task<IReadOnlyList<OverdueInvoiceSummaryDto>> GetOverdueInvoicesAsync(
        Guid? buildingId = null,
        CancellationToken cancellationToken = default)
    {
        if (!_currentUserService.IsOwner && !_currentUserService.IsManager && !_currentUserService.IsTenant)
        {
            throw new ForbiddenAccessException("Bạn không có quyền xem danh sách hóa đơn quá hạn.");
        }

        if (buildingId.HasValue
            && _currentUserService.IsManager
            && !_currentUserService.AssignedBuildingIds.Contains(buildingId.Value))
        {
            throw new ForbiddenAccessException("Bạn không có quyền xem hóa đơn quá hạn của dãy trọ này.");
        }

        var today = DateOnly.FromDateTime(_dateTimeProvider.NowOffset.DateTime);

        // Global Query Filter trên AppDbContext tự động lọc !IsDeleted, phạm vi dãy Manager (BR-14) và chính chủ Tenant (FR-14).
        var query = _dbContext.Invoices
            .AsNoTracking()
            .Where(i => i.Status == InvoiceStatus.Overdue);

        if (buildingId.HasValue)
        {
            query = query.Where(i => i.Room.BuildingId == buildingId.Value);
        }

        var overdueInvoices = await query
            .Include(i => i.Room)
                .ThenInclude(r => r.Building)
            .Include(i => i.Contract)
                .ThenInclude(c => c.RepresentativeTenant)
            .OrderBy(i => i.DueDate)
            .ThenBy(i => i.Room.RoomNumber)
            .ToListAsync(cancellationToken);

        return overdueInvoices
            .Select(i => new OverdueInvoiceSummaryDto
            {
                Id = i.Id,
                InvoiceCode = i.InvoiceCode,
                BillingMonth = i.BillingMonth,
                RoomId = i.RoomId,
                RoomNumber = i.Room.RoomNumber,
                BuildingId = i.Room.BuildingId,
                BuildingName = i.Room.Building?.Name ?? string.Empty,
                RepresentativeTenantName = i.Contract.RepresentativeTenant.FullName,
                RepresentativeTenantPhone = i.Contract.RepresentativeTenant.PhoneNumber,
                DueDate = i.DueDate,
                OverdueDays = Math.Max(0, today.DayNumber - i.DueDate.DayNumber),
                TotalAmount = i.TotalAmount
            })
            .ToList();
    }

    private static List<User> CollectStaffRecipients(
        List<User> activeOwners,
        Dictionary<Guid, User> activeManagersById,
        Guid buildingManagerId)
    {
        var recipients = new List<User>();
        var seen = new HashSet<Guid>();

        foreach (var owner in activeOwners)
        {
            if (seen.Add(owner.Id))
            {
                recipients.Add(owner);
            }
        }

        if (buildingManagerId != Guid.Empty
            && activeManagersById.TryGetValue(buildingManagerId, out var manager)
            && seen.Add(manager.Id))
        {
            recipients.Add(manager);
        }

        return recipients;
    }

    private string GetFrontendBaseUrl()
    {
        var configured = _configuration["App:FrontendUrl"]
            ?? _configuration["Cors:AllowedOrigins:0"]
            ?? "http://localhost:3000";
        return configured.TrimEnd('/');
    }

    private static string FormatVnd(decimal amount)
    {
        return string.Format(CultureInfo.InvariantCulture, "{0:N0}", Math.Round(amount, 0, MidpointRounding.AwayFromZero))
            .Replace(",", ".") + "₫";
    }
}
