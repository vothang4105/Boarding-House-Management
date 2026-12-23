using System.Net;
using FluentValidation;
using MBHMS.Application.Common.Interfaces;
using MBHMS.Application.Common.Models;
using MBHMS.Application.Features.Tickets.DTOs;
using MBHMS.Application.Features.Tickets.Interfaces;
using MBHMS.Domain.Common;
using MBHMS.Domain.Constants;
using MBHMS.Domain.Entities;
using MBHMS.Domain.Enums;
using MBHMS.Domain.Exceptions;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using ValidationException = MBHMS.Domain.Exceptions.ValidationException;

namespace MBHMS.Infrastructure.Services;

public class TicketService : ITicketService
{
    private const string DefaultPrivateDocumentsBucket = "private-documents";

    private static readonly HashSet<string> AllowedImageExtensions = new(StringComparer.OrdinalIgnoreCase)
    {
        ".jpg",
        ".jpeg",
        ".png",
        ".webp"
    };

    private static readonly HashSet<string> AllowedImageContentTypes = new(StringComparer.OrdinalIgnoreCase)
    {
        "image/jpeg",
        "image/jpg",
        "image/png",
        "image/webp"
    };

    private readonly IApplicationDbContext _dbContext;
    private readonly ICurrentUserService _currentUserService;
    private readonly IDateTimeProvider _dateTimeProvider;
    private readonly IStorageService _storageService;
    private readonly IEmailService _emailService;
    private readonly IConfiguration _configuration;
    private readonly IValidator<CreateTicketRequestDto> _createValidator;
    private readonly IValidator<UpdateTicketStatusRequestDto> _updateStatusValidator;
    private readonly IValidator<CreateTicketCommentRequestDto> _createCommentValidator;
    private readonly IValidator<RateTicketRequestDto> _rateValidator;

    public TicketService(
        IApplicationDbContext dbContext,
        ICurrentUserService currentUserService,
        IDateTimeProvider dateTimeProvider,
        IStorageService storageService,
        IEmailService emailService,
        IConfiguration configuration,
        IValidator<CreateTicketRequestDto> createValidator,
        IValidator<UpdateTicketStatusRequestDto> updateStatusValidator,
        IValidator<CreateTicketCommentRequestDto> createCommentValidator,
        IValidator<RateTicketRequestDto> rateValidator)
    {
        _dbContext = dbContext;
        _currentUserService = currentUserService;
        _dateTimeProvider = dateTimeProvider;
        _storageService = storageService;
        _emailService = emailService;
        _configuration = configuration;
        _createValidator = createValidator;
        _updateStatusValidator = updateStatusValidator;
        _createCommentValidator = createCommentValidator;
        _rateValidator = rateValidator;
    }

    public async Task<TicketDetailDto> CreateTicketAsync(
        CreateTicketRequestDto request,
        IReadOnlyList<TicketImageUploadItem>? images = null,
        CancellationToken cancellationToken = default)
    {
        EnsureAuthenticated();

        if (!_currentUserService.IsTenant)
        {
            throw new ForbiddenAccessException("Chỉ khách thuê mới có quyền gửi phiếu báo cáo sự cố.");
        }

        var validationResult = await _createValidator.ValidateAsync(request, cancellationToken);
        if (!validationResult.IsValid)
        {
            var errors = validationResult.Errors
                .GroupBy(e => e.PropertyName)
                .ToDictionary(g => g.Key, g => g.Select(e => e.ErrorMessage).ToArray());
            throw new ValidationException(errors);
        }

        var imageItems = images ?? Array.Empty<TicketImageUploadItem>();
        ValidateImages(imageItems);

        var currentUserId = _currentUserService.UserId!.Value;

        var tenant = await _dbContext.Tenants
            .IgnoreQueryFilters()
            .AsNoTracking()
            .FirstOrDefaultAsync(t => !t.IsDeleted && t.UserId == currentUserId, cancellationToken);

        if (tenant is null)
        {
            throw new BusinessRuleException("FR-30", "Tài khoản của bạn chưa được gắn với hồ sơ khách thuê hợp lệ.");
        }

        var activeContract = await _dbContext.Contracts
            .IgnoreQueryFilters()
            .Include(c => c.Room)
                .ThenInclude(r => r.Building)
            .AsNoTracking()
            .Where(c => !c.IsDeleted
                && c.Status == ContractStatus.Active
                && c.RepresentativeTenantId == tenant.Id
                && !c.Room.IsDeleted
                && !c.Room.Building.IsDeleted)
            .OrderByDescending(c => c.StartDate)
            .FirstOrDefaultAsync(cancellationToken);

        if (activeContract is null)
        {
            throw new BusinessRuleException(
                "FR-30",
                "Bạn hiện chưa có hợp đồng thuê phòng đang hiệu lực để gửi báo cáo sự cố.");
        }

        var severity = ParseSeverity(request.Severity);
        var now = _dateTimeProvider.NowOffset;
        var ticketCode = await GenerateNextTicketCodeAsync(now, cancellationToken);

        var privateBucket = GetPrivateBucketName();
        var uploadedKeys = new List<string>(imageItems.Count);

        try
        {
            foreach (var image in imageItems)
            {
                var ext = Path.GetExtension(image.FileName).ToLowerInvariant();
                if (string.IsNullOrWhiteSpace(ext))
                {
                    ext = ResolveExtensionFromContentType(image.ContentType);
                }

                var objectKey = $"tickets/{ticketCode}/{Guid.CreateVersion7():N}{ext}";
                var storedKey = await _storageService.UploadPrivateFileAsync(
                    privateBucket,
                    objectKey,
                    image.Content,
                    string.IsNullOrWhiteSpace(image.ContentType) ? "image/jpeg" : image.ContentType,
                    cancellationToken);

                uploadedKeys.Add(storedKey);
            }
        }
        catch
        {
            foreach (var key in uploadedKeys)
            {
                try
                {
                    await _storageService.DeleteFileAsync(privateBucket, key, cancellationToken);
                }
                catch
                {
                    // Bỏ qua lỗi dọn tệp tạm khi rollback upload
                }
            }

            throw;
        }

        var trimmedTitle = request.Title.Trim();
        var trimmedDescription = request.Description.Trim();

        var ticket = new Ticket
        {
            Id = Guid.CreateVersion7(),
            TicketCode = ticketCode,
            RoomId = activeContract.RoomId,
            TenantId = tenant.Id,
            Title = trimmedTitle,
            Description = trimmedDescription,
            Severity = severity,
            Status = TicketStatus.New,
            ImageKey1 = uploadedKeys.ElementAtOrDefault(0),
            ImageKey2 = uploadedKeys.ElementAtOrDefault(1),
            ImageKey3 = uploadedKeys.ElementAtOrDefault(2),
            CreatedAt = now,
            UpdatedAt = now
        };

        _dbContext.Tickets.Add(ticket);

        // Tự động gửi thông báo In-app cho Quản lý phụ trách dãy và Chủ trọ (UC-09 Bước 2)
        var recipientIds = new HashSet<Guid>();
        if (activeContract.Room.Building.ManagerId != Guid.Empty)
        {
            recipientIds.Add(activeContract.Room.Building.ManagerId);
        }

        var activeOwnerIds = await _dbContext.Users
            .IgnoreQueryFilters()
            .AsNoTracking()
            .Where(u => !u.IsDeleted && u.IsActive && u.Role == UserRole.Owner)
            .Select(u => u.Id)
            .ToListAsync(cancellationToken);

        foreach (var ownerId in activeOwnerIds)
        {
            recipientIds.Add(ownerId);
        }

        foreach (var recipientId in recipientIds)
        {
            _dbContext.Notifications.Add(new Notification
            {
                Id = Guid.CreateVersion7(),
                UserId = recipientId,
                Title = $"Sự cố mới phòng {activeContract.Room.RoomNumber} ({ticketCode})",
                Content = $"Khách {tenant.FullName} báo cáo [{GetSeverityLabel(severity)}]: {trimmedTitle}",
                Type = NotificationType.Ticket,
                IsRead = false,
                CreatedAt = now
            });
        }

        await _dbContext.SaveChangesAsync(cancellationToken);

        var signedImages = await BuildSignedImagesAsync(
            ticket.ImageKey1,
            ticket.ImageKey2,
            ticket.ImageKey3,
            cancellationToken);

        return new TicketDetailDto
        {
            Id = ticket.Id,
            TicketCode = ticket.TicketCode,
            RoomId = activeContract.Room.Id,
            RoomNumber = activeContract.Room.RoomNumber,
            BuildingId = activeContract.Room.Building.Id,
            BuildingName = activeContract.Room.Building.Name,
            TenantId = tenant.Id,
            TenantName = tenant.FullName,
            TenantPhone = tenant.PhoneNumber,
            Title = ticket.Title,
            Description = ticket.Description,
            Severity = FormatSeverityCode(ticket.Severity),
            SeverityLabel = GetSeverityLabel(ticket.Severity),
            Status = FormatStatusCode(ticket.Status),
            StatusLabel = GetStatusLabel(ticket.Status),
            Images = signedImages,
            Rating = ticket.Rating,
            RatingComment = ticket.RatingComment,
            ResolvedAt = ticket.ResolvedAt,
            CreatedAt = ticket.CreatedAt,
            UpdatedAt = ticket.UpdatedAt,
            Comments = Array.Empty<TicketCommentDto>()
        };
    }

    public async Task<PagedResponse<TicketSummaryDto>> GetTicketsAsync(
        TicketListQueryDto query,
        CancellationToken cancellationToken = default)
    {
        EnsureAuthenticated();

        var page = Math.Max(1, query.Page);
        var pageSize = Math.Clamp(query.PageSize, 1, 100);

        TicketStatus? statusFilter = null;
        if (!string.IsNullOrWhiteSpace(query.Status))
        {
            statusFilter = ParseStatus(query.Status);
        }

        TicketSeverity? severityFilter = null;
        if (!string.IsNullOrWhiteSpace(query.Severity))
        {
            severityFilter = ParseSeverity(query.Severity);
        }

        if (query.BuildingId.HasValue && _currentUserService.IsManager)
        {
            await EnsureManagerBuildingScopeAsync(query.BuildingId.Value, cancellationToken);
        }

        var ticketsQuery = _dbContext.Tickets
            .Include(t => t.Room)
                .ThenInclude(r => r.Building)
            .Include(t => t.Tenant)
            .Include(t => t.Comments)
            .AsNoTracking()
            .AsQueryable();

        if (query.BuildingId.HasValue && !_currentUserService.IsTenant)
        {
            ticketsQuery = ticketsQuery.Where(t => t.Room.BuildingId == query.BuildingId.Value);
        }

        if (statusFilter.HasValue)
        {
            ticketsQuery = ticketsQuery.Where(t => t.Status == statusFilter.Value);
        }

        if (severityFilter.HasValue)
        {
            ticketsQuery = ticketsQuery.Where(t => t.Severity == severityFilter.Value);
        }

        if (!string.IsNullOrWhiteSpace(query.Search))
        {
            var keyword = query.Search.Trim().ToLowerInvariant();
            ticketsQuery = ticketsQuery.Where(t =>
                t.TicketCode.ToLower().Contains(keyword)
                || t.Title.ToLower().Contains(keyword)
                || t.Room.RoomNumber.ToLower().Contains(keyword)
                || t.Tenant.FullName.ToLower().Contains(keyword));
        }

        var totalCount = await ticketsQuery.CountAsync(cancellationToken);

        var items = await ticketsQuery
            .OrderByDescending(t => t.CreatedAt)
            .ThenByDescending(t => t.Id)
            .Skip((page - 1) * pageSize)
            .Take(pageSize)
            .ToListAsync(cancellationToken);

        var dtos = items.Select(t => new TicketSummaryDto
        {
            Id = t.Id,
            TicketCode = t.TicketCode,
            RoomId = t.RoomId,
            RoomNumber = t.Room.RoomNumber,
            BuildingId = t.Room.BuildingId,
            BuildingName = t.Room.Building.Name,
            TenantId = t.TenantId,
            TenantName = t.Tenant.FullName,
            TenantPhone = t.Tenant.PhoneNumber,
            Title = t.Title,
            Severity = FormatSeverityCode(t.Severity),
            SeverityLabel = GetSeverityLabel(t.Severity),
            Status = FormatStatusCode(t.Status),
            StatusLabel = GetStatusLabel(t.Status),
            ImageCount = CountImages(t.ImageKey1, t.ImageKey2, t.ImageKey3),
            CommentCount = t.Comments.Count,
            Rating = t.Rating,
            CreatedAt = t.CreatedAt,
            UpdatedAt = t.UpdatedAt,
            ResolvedAt = t.ResolvedAt
        }).ToList();

        return new PagedResponse<TicketSummaryDto>(dtos, totalCount, page, pageSize);
    }

    public async Task<TicketDetailDto> GetTicketByIdAsync(
        Guid ticketId,
        CancellationToken cancellationToken = default)
    {
        EnsureAuthenticated();

        var ticket = await _dbContext.Tickets
            .IgnoreQueryFilters()
            .Include(t => t.Room)
                .ThenInclude(r => r.Building)
            .Include(t => t.Tenant)
            .Include(t => t.Comments)
                .ThenInclude(c => c.User)
            .AsNoTracking()
            .FirstOrDefaultAsync(
                t => t.Id == ticketId && !t.Room.IsDeleted && !t.Tenant.IsDeleted,
                cancellationToken);

        if (ticket is null)
        {
            throw new NotFoundException("Phiếu sự cố", ticketId);
        }

        EnsureTicketReadAccess(ticket);

        var signedImages = await BuildSignedImagesAsync(
            ticket.ImageKey1,
            ticket.ImageKey2,
            ticket.ImageKey3,
            cancellationToken);

        var comments = ticket.Comments
            .Where(c => !c.User.IsDeleted)
            .OrderBy(c => c.CreatedAt)
            .Select(c => new TicketCommentDto
            {
                Id = c.Id,
                UserId = c.UserId,
                AuthorName = c.User.FullName,
                AuthorRole = c.User.Role.ToString().ToUpperInvariant(),
                Content = c.Content,
                CreatedAt = c.CreatedAt
            })
            .ToList();

        return new TicketDetailDto
        {
            Id = ticket.Id,
            TicketCode = ticket.TicketCode,
            RoomId = ticket.RoomId,
            RoomNumber = ticket.Room.RoomNumber,
            BuildingId = ticket.Room.BuildingId,
            BuildingName = ticket.Room.Building.Name,
            TenantId = ticket.TenantId,
            TenantName = ticket.Tenant.FullName,
            TenantPhone = ticket.Tenant.PhoneNumber,
            Title = ticket.Title,
            Description = ticket.Description,
            Severity = FormatSeverityCode(ticket.Severity),
            SeverityLabel = GetSeverityLabel(ticket.Severity),
            Status = FormatStatusCode(ticket.Status),
            StatusLabel = GetStatusLabel(ticket.Status),
            Images = signedImages,
            Rating = ticket.Rating,
            RatingComment = ticket.RatingComment,
            ResolvedAt = ticket.ResolvedAt,
            CreatedAt = ticket.CreatedAt,
            UpdatedAt = ticket.UpdatedAt,
            Comments = comments
        };
    }

    public async Task<TicketDetailDto> UpdateTicketStatusAsync(
        Guid ticketId,
        UpdateTicketStatusRequestDto request,
        CancellationToken cancellationToken = default)
    {
        EnsureAuthenticated();

        var validationResult = await _updateStatusValidator.ValidateAsync(request, cancellationToken);
        if (!validationResult.IsValid)
        {
            var errors = validationResult.Errors
                .GroupBy(e => e.PropertyName)
                .ToDictionary(g => g.Key, g => g.Select(e => e.ErrorMessage).ToArray());
            throw new ValidationException(errors);
        }

        var ticket = await _dbContext.Tickets
            .IgnoreQueryFilters()
            .Include(t => t.Room)
                .ThenInclude(r => r.Building)
            .Include(t => t.Tenant)
                .ThenInclude(tn => tn.User)
            .Include(t => t.Comments)
                .ThenInclude(c => c.User)
            .FirstOrDefaultAsync(
                t => t.Id == ticketId && !t.Room.IsDeleted && !t.Tenant.IsDeleted,
                cancellationToken);

        if (ticket is null)
        {
            throw new NotFoundException("Phiếu sự cố", ticketId);
        }

        EnsureTicketReadAccess(ticket);

        var targetStatus = ParseStatus(request.Status);
        var previousStatus = ticket.Status;

        if (previousStatus == TicketStatus.Closed)
        {
            throw new BusinessRuleException("FR-31", "Phiếu sự cố đã đóng, không thể thay đổi trạng thái.");
        }

        if (_currentUserService.IsTenant)
        {
            if (previousStatus != TicketStatus.Resolved || targetStatus != TicketStatus.Closed)
            {
                throw new ForbiddenAccessException(
                    "Khách thuê chỉ có quyền xác nhận đóng phiếu khi sự cố đã được xử lý xong.");
            }
        }

        if (previousStatus == targetStatus)
        {
            throw new BusinessRuleException(
                "FR-31",
                $"Phiếu sự cố hiện đã ở trạng thái '{GetStatusLabel(targetStatus)}'.");
        }

        var isAllowedTransition = (previousStatus, targetStatus) switch
        {
            (TicketStatus.New, TicketStatus.InProgress) => true,
            (TicketStatus.InProgress, TicketStatus.Resolved) => true,
            (TicketStatus.Resolved, TicketStatus.InProgress) => true,
            (TicketStatus.Resolved, TicketStatus.Closed) => true,
            _ => false
        };

        if (!isAllowedTransition)
        {
            throw new BusinessRuleException(
                "FR-31",
                $"Không thể chuyển trạng thái phiếu từ '{GetStatusLabel(previousStatus)}' sang '{GetStatusLabel(targetStatus)}'.");
        }

        var now = _dateTimeProvider.NowOffset;

        if (!_currentUserService.IsTenant
            && previousStatus == TicketStatus.Resolved
            && targetStatus == TicketStatus.Closed)
        {
            var resolvedAt = ticket.ResolvedAt ?? ticket.UpdatedAt;
            var earliestStaffCloseAt = resolvedAt.AddDays(BusinessRulesConstants.TicketCloseWaitDays);
            if (now < earliestStaffCloseAt)
            {
                var earliestLocal = earliestStaffCloseAt.ToOffset(TimeSpan.FromHours(7));
                throw new BusinessRuleException(
                    "FR-31",
                    $"Phiếu đang chờ khách thuê xác nhận đã xử lý xong. Chỉ có thể tự đóng phiếu sau {BusinessRulesConstants.TicketCloseWaitDays} ngày kể từ lúc hoàn tất, bắt đầu từ {earliestLocal:HH:mm dd/MM/yyyy}.");
            }
        }

        ticket.Status = targetStatus;
        ticket.UpdatedAt = now;

        if (targetStatus == TicketStatus.Resolved)
        {
            ticket.ResolvedAt = now;
        }
        else if (targetStatus == TicketStatus.Closed)
        {
            ticket.ResolvedAt ??= now;
        }
        else if (targetStatus == TicketStatus.InProgress && previousStatus == TicketStatus.Resolved)
        {
            ticket.ResolvedAt = null;
        }

        if (_currentUserService.IsTenant)
        {
            await AddManagerAndOwnerNotificationsAsync(
                ticket.Room.Building.ManagerId,
                $"Khách đã xác nhận đóng phiếu {ticket.TicketCode}",
                $"Phòng {ticket.Room.RoomNumber} ({ticket.Tenant.FullName}) đã xác nhận nghiệm thu và đóng phiếu: {ticket.Title}",
                now,
                cancellationToken);
        }
        else
        {
            // Tự động tắt (đánh dấu đã đọc) thông báo sự cố mới ở chuông Header khi Quản lý/Chủ trọ đã tiếp nhận xử lý
            var staffUserIds = new HashSet<Guid>();
            if (_currentUserService.UserId.HasValue)
            {
                staffUserIds.Add(_currentUserService.UserId.Value);
            }
            if (ticket.Room.Building.ManagerId != Guid.Empty)
            {
                staffUserIds.Add(ticket.Room.Building.ManagerId);
            }

            var activeOwnerIds = await _dbContext.Users
                .IgnoreQueryFilters()
                .AsNoTracking()
                .Where(u => !u.IsDeleted && u.IsActive && u.Role == UserRole.Owner)
                .Select(u => u.Id)
                .ToListAsync(cancellationToken);

            foreach (var ownerId in activeOwnerIds)
            {
                staffUserIds.Add(ownerId);
            }

            var staffTicketNotifications = await _dbContext.Notifications
                .IgnoreQueryFilters()
                .Where(n => !n.IsRead
                    && n.Type == NotificationType.Ticket
                    && staffUserIds.Contains(n.UserId)
                    && n.Title.Contains(ticket.TicketCode))
                .ToListAsync(cancellationToken);

            foreach (var notif in staffTicketNotifications)
            {
                notif.IsRead = true;
            }

            if (ticket.Tenant.UserId.HasValue)
            {
                _dbContext.Notifications.Add(new Notification
                {
                    Id = Guid.CreateVersion7(),
                    UserId = ticket.Tenant.UserId.Value,
                    Title = $"Cập nhật phiếu sự cố {ticket.TicketCode}",
                    Content = $"Phiếu '{ticket.Title}' đã chuyển sang trạng thái {GetStatusLabel(targetStatus)}.",
                    Type = NotificationType.Ticket,
                    IsRead = false,
                    CreatedAt = now
                });
            }
        }

        await _dbContext.SaveChangesAsync(cancellationToken);

        // Gửi Email thông báo cập nhật tiến độ cho Khách thuê (chịu lỗi độc lập — FR-35)
        if (!_currentUserService.IsTenant)
        {
            var tenantEmail = !string.IsNullOrWhiteSpace(ticket.Tenant.User?.Email)
                ? ticket.Tenant.User.Email
                : ticket.Tenant.Email;

            if (!string.IsNullOrWhiteSpace(tenantEmail))
            {
                try
                {
                    var safeTitle = WebUtility.HtmlEncode(ticket.Title);
                    var safeRoom = WebUtility.HtmlEncode(ticket.Room.RoomNumber);
                    var safeStatus = WebUtility.HtmlEncode(GetStatusLabel(targetStatus));
                    var safeCode = WebUtility.HtmlEncode(ticket.TicketCode);
                    var safeTenantName = WebUtility.HtmlEncode(ticket.Tenant.FullName);

                    var htmlBody =
                        $"<p>Xin chào <strong>{safeTenantName}</strong>,</p>" +
                        $"<p>Phiếu báo cáo sự cố <strong>{safeCode}</strong> tại phòng <strong>{safeRoom}</strong> đã được cập nhật trạng thái:</p>" +
                        $"<ul><li><strong>Sự cố:</strong> {safeTitle}</li>" +
                        $"<li><strong>Trạng thái mới:</strong> {safeStatus}</li></ul>" +
                        $"<p>Vui lòng đăng nhập Cổng cư dân để theo dõi chi tiết hoặc phản hồi thêm nếu cần.</p>";

                    await _emailService.SendEmailAsync(
                        tenantEmail,
                        $"[MBHMS] Cập nhật sự cố {ticket.TicketCode}: {GetStatusLabel(targetStatus)}",
                        htmlBody,
                        isHtml: true,
                        cancellationToken);
                }
                catch
                {
                    // Chịu lỗi độc lập dịch vụ Email, không làm hỏng giao dịch cập nhật trạng thái
                }
            }
        }

        return await MapToDetailDtoAsync(ticket, cancellationToken);
    }

    public async Task<TicketCommentDto> AddCommentAsync(
        Guid ticketId,
        CreateTicketCommentRequestDto request,
        CancellationToken cancellationToken = default)
    {
        EnsureAuthenticated();

        var validationResult = await _createCommentValidator.ValidateAsync(request, cancellationToken);
        if (!validationResult.IsValid)
        {
            var errors = validationResult.Errors
                .GroupBy(e => e.PropertyName)
                .ToDictionary(g => g.Key, g => g.Select(e => e.ErrorMessage).ToArray());
            throw new ValidationException(errors);
        }

        var ticket = await _dbContext.Tickets
            .IgnoreQueryFilters()
            .Include(t => t.Room)
                .ThenInclude(r => r.Building)
            .Include(t => t.Tenant)
            .FirstOrDefaultAsync(
                t => t.Id == ticketId && !t.Room.IsDeleted && !t.Tenant.IsDeleted,
                cancellationToken);

        if (ticket is null)
        {
            throw new NotFoundException("Phiếu sự cố", ticketId);
        }

        EnsureTicketReadAccess(ticket);

        if (ticket.Status == TicketStatus.Closed)
        {
            throw new BusinessRuleException("FR-33", "Phiếu sự cố đã đóng, không thể gửi thêm bình luận.");
        }

        var currentUserId = _currentUserService.UserId!.Value;
        var author = await _dbContext.Users
            .IgnoreQueryFilters()
            .AsNoTracking()
            .FirstOrDefaultAsync(u => !u.IsDeleted && u.Id == currentUserId, cancellationToken);

        var now = _dateTimeProvider.NowOffset;
        var trimmedContent = request.Content.Trim();

        var comment = new TicketComment
        {
            Id = Guid.CreateVersion7(),
            TicketId = ticket.Id,
            UserId = currentUserId,
            Content = trimmedContent,
            CreatedAt = now
        };

        _dbContext.TicketComments.Add(comment);
        ticket.UpdatedAt = now;

        var authorName = author?.FullName ?? _currentUserService.Email ?? "Người dùng";
        var authorRole = (author?.Role ?? _currentUserService.Role ?? UserRole.Tenant)
            .ToString()
            .ToUpperInvariant();

        if (_currentUserService.IsTenant)
        {
            await AddManagerAndOwnerNotificationsAsync(
                ticket.Room.Building.ManagerId,
                $"Phản hồi mới từ phòng {ticket.Room.RoomNumber} ({ticket.TicketCode})",
                $"{authorName}: {trimmedContent}",
                now,
                cancellationToken);
        }
        else if (ticket.Tenant.UserId.HasValue)
        {
            _dbContext.Notifications.Add(new Notification
            {
                Id = Guid.CreateVersion7(),
                UserId = ticket.Tenant.UserId.Value,
                Title = $"Quản lý phản hồi phiếu {ticket.TicketCode}",
                Content = $"{authorName}: {trimmedContent}",
                Type = NotificationType.Ticket,
                IsRead = false,
                CreatedAt = now
            });
        }

        await _dbContext.SaveChangesAsync(cancellationToken);

        return new TicketCommentDto
        {
            Id = comment.Id,
            UserId = comment.UserId,
            AuthorName = authorName,
            AuthorRole = authorRole,
            Content = comment.Content,
            CreatedAt = comment.CreatedAt
        };
    }

    public async Task<TicketDetailDto> RateTicketAsync(
        Guid ticketId,
        RateTicketRequestDto request,
        CancellationToken cancellationToken = default)
    {
        EnsureAuthenticated();

        if (!_currentUserService.IsTenant)
        {
            throw new ForbiddenAccessException("Chỉ khách thuê mới có quyền đánh giá chất lượng xử lý sự cố.");
        }

        var validationResult = await _rateValidator.ValidateAsync(request, cancellationToken);
        if (!validationResult.IsValid)
        {
            var errors = validationResult.Errors
                .GroupBy(e => e.PropertyName)
                .ToDictionary(g => g.Key, g => g.Select(e => e.ErrorMessage).ToArray());
            throw new ValidationException(errors);
        }

        var ticket = await _dbContext.Tickets
            .IgnoreQueryFilters()
            .Include(t => t.Room)
                .ThenInclude(r => r.Building)
            .Include(t => t.Tenant)
            .Include(t => t.Comments)
                .ThenInclude(c => c.User)
            .FirstOrDefaultAsync(
                t => t.Id == ticketId && !t.Room.IsDeleted && !t.Tenant.IsDeleted,
                cancellationToken);

        if (ticket is null)
        {
            throw new NotFoundException("Phiếu sự cố", ticketId);
        }

        if (ticket.Tenant.UserId != _currentUserService.UserId)
        {
            throw new ForbiddenAccessException("Bạn chỉ được đánh giá phiếu sự cố do chính mình gửi.");
        }

        if (ticket.Status != TicketStatus.Closed)
        {
            throw new BusinessRuleException(
                "FR-34",
                "Chỉ có thể đánh giá sau khi phiếu sự cố đã chuyển sang trạng thái Đã đóng.");
        }

        if (ticket.Rating.HasValue)
        {
            throw new BusinessRuleException("FR-34", "Phiếu sự cố này đã được đánh giá trước đó.");
        }

        var now = _dateTimeProvider.NowOffset;
        ticket.Rating = request.Rating;
        ticket.RatingComment = string.IsNullOrWhiteSpace(request.RatingComment)
            ? null
            : request.RatingComment.Trim();
        ticket.UpdatedAt = now;

        var ratingSummary = string.IsNullOrWhiteSpace(ticket.RatingComment)
            ? $"Khách {ticket.Tenant.FullName} chấm {request.Rating}/5 sao cho phiếu {ticket.TicketCode}."
            : $"Khách {ticket.Tenant.FullName} chấm {request.Rating}/5 sao: \"{ticket.RatingComment}\"";

        await AddManagerAndOwnerNotificationsAsync(
            ticket.Room.Building.ManagerId,
            $"Đánh giá {request.Rating}/5 sao phiếu {ticket.TicketCode}",
            ratingSummary,
            now,
            cancellationToken);

        await _dbContext.SaveChangesAsync(cancellationToken);

        return await MapToDetailDtoAsync(ticket, cancellationToken);
    }

    private async Task AddManagerAndOwnerNotificationsAsync(
        Guid managerId,
        string title,
        string content,
        DateTimeOffset now,
        CancellationToken cancellationToken)
    {
        var recipientIds = new HashSet<Guid>();
        if (managerId != Guid.Empty)
        {
            recipientIds.Add(managerId);
        }

        var activeOwnerIds = await _dbContext.Users
            .IgnoreQueryFilters()
            .AsNoTracking()
            .Where(u => !u.IsDeleted && u.IsActive && u.Role == UserRole.Owner)
            .Select(u => u.Id)
            .ToListAsync(cancellationToken);

        foreach (var ownerId in activeOwnerIds)
        {
            recipientIds.Add(ownerId);
        }

        foreach (var recipientId in recipientIds)
        {
            _dbContext.Notifications.Add(new Notification
            {
                Id = Guid.CreateVersion7(),
                UserId = recipientId,
                Title = title,
                Content = content,
                Type = NotificationType.Ticket,
                IsRead = false,
                CreatedAt = now
            });
        }
    }

    private async Task<TicketDetailDto> MapToDetailDtoAsync(
        Ticket ticket,
        CancellationToken cancellationToken)
    {
        var signedImages = await BuildSignedImagesAsync(
            ticket.ImageKey1,
            ticket.ImageKey2,
            ticket.ImageKey3,
            cancellationToken);

        var comments = ticket.Comments
            .Where(c => c.User is not null && !c.User.IsDeleted)
            .OrderBy(c => c.CreatedAt)
            .Select(c => new TicketCommentDto
            {
                Id = c.Id,
                UserId = c.UserId,
                AuthorName = c.User.FullName,
                AuthorRole = c.User.Role.ToString().ToUpperInvariant(),
                Content = c.Content,
                CreatedAt = c.CreatedAt
            })
            .ToList();

        return new TicketDetailDto
        {
            Id = ticket.Id,
            TicketCode = ticket.TicketCode,
            RoomId = ticket.RoomId,
            RoomNumber = ticket.Room.RoomNumber,
            BuildingId = ticket.Room.BuildingId,
            BuildingName = ticket.Room.Building.Name,
            TenantId = ticket.TenantId,
            TenantName = ticket.Tenant.FullName,
            TenantPhone = ticket.Tenant.PhoneNumber,
            Title = ticket.Title,
            Description = ticket.Description,
            Severity = FormatSeverityCode(ticket.Severity),
            SeverityLabel = GetSeverityLabel(ticket.Severity),
            Status = FormatStatusCode(ticket.Status),
            StatusLabel = GetStatusLabel(ticket.Status),
            Images = signedImages,
            Rating = ticket.Rating,
            RatingComment = ticket.RatingComment,
            ResolvedAt = ticket.ResolvedAt,
            CreatedAt = ticket.CreatedAt,
            UpdatedAt = ticket.UpdatedAt,
            Comments = comments
        };
    }

    private void EnsureAuthenticated()
    {
        if (!_currentUserService.IsAuthenticated || !_currentUserService.UserId.HasValue)
        {
            throw new UnauthorizedAccessException("Vui lòng đăng nhập để tiếp tục.");
        }
    }

    private async Task EnsureManagerBuildingScopeAsync(Guid buildingId, CancellationToken cancellationToken)
    {
        if (_currentUserService.AssignedBuildingIds.Contains(buildingId))
        {
            return;
        }

        var isAssignedInDb = await _dbContext.Buildings
            .IgnoreQueryFilters()
            .AsNoTracking()
            .AnyAsync(
                b => !b.IsDeleted && b.Id == buildingId && b.ManagerId == _currentUserService.UserId,
                cancellationToken);

        if (!isAssignedInDb)
        {
            throw new ForbiddenAccessException("Bạn không có quyền xem sự cố của dãy trọ không được phân công.");
        }
    }

    private void EnsureTicketReadAccess(Ticket ticket)
    {
        if (_currentUserService.IsOwner)
        {
            return;
        }

        if (_currentUserService.IsManager)
        {
            var isSameManager = ticket.Room.Building.ManagerId == _currentUserService.UserId
                || _currentUserService.AssignedBuildingIds.Contains(ticket.Room.BuildingId);

            if (!isSameManager)
            {
                throw new ForbiddenAccessException("Bạn không có quyền truy cập phiếu sự cố thuộc dãy trọ khác.");
            }

            return;
        }

        if (_currentUserService.IsTenant)
        {
            if (ticket.Tenant.UserId != _currentUserService.UserId)
            {
                throw new ForbiddenAccessException("Bạn chỉ được xem phiếu sự cố do chính mình gửi.");
            }

            return;
        }

        throw new ForbiddenAccessException("Bạn không có quyền truy cập phiếu sự cố này.");
    }

    private static void ValidateImages(IReadOnlyList<TicketImageUploadItem> images)
    {
        if (images.Count > BusinessRulesConstants.MaxTicketImagesCount)
        {
            throw new BusinessRuleException(
                "FR-30",
                $"Mỗi phiếu sự cố chỉ được đính kèm tối đa {BusinessRulesConstants.MaxTicketImagesCount} ảnh.");
        }

        foreach (var image in images)
        {
            if (image.Length <= 0)
            {
                throw new BusinessRuleException("FR-30", "Ảnh đính kèm không hợp lệ hoặc bị rỗng.");
            }

            if (image.Length > BusinessRulesConstants.MaxTicketImageSizeBytes)
            {
                throw new BusinessRuleException(
                    "FR-30",
                    $"Ảnh '{image.FileName}' vượt quá dung lượng tối đa 5MB.");
            }

            var ext = Path.GetExtension(image.FileName);
            var hasValidExt = !string.IsNullOrWhiteSpace(ext) && AllowedImageExtensions.Contains(ext);
            var hasValidMime = !string.IsNullOrWhiteSpace(image.ContentType)
                && AllowedImageContentTypes.Contains(image.ContentType);

            if (!hasValidExt || !hasValidMime)
            {
                throw new BusinessRuleException(
                    "FR-30",
                    "Ảnh sự cố chỉ hỗ trợ định dạng JPG, JPEG, PNG hoặc WEBP.");
            }
        }
    }

    private async Task<string> GenerateNextTicketCodeAsync(DateTimeOffset now, CancellationToken cancellationToken)
    {
        var prefix = $"TK-{now:yyyyMM}-";

        var existingCodes = await _dbContext.Tickets
            .IgnoreQueryFilters()
            .AsNoTracking()
            .Where(t => t.TicketCode.StartsWith(prefix))
            .Select(t => t.TicketCode)
            .ToListAsync(cancellationToken);

        var maxSequence = 0;
        foreach (var code in existingCodes)
        {
            var suffix = code[prefix.Length..];
            if (int.TryParse(suffix, out var seq) && seq > maxSequence)
            {
                maxSequence = seq;
            }
        }

        return $"{prefix}{(maxSequence + 1):D3}";
    }

    private async Task<IReadOnlyList<TicketImageDto>> BuildSignedImagesAsync(
        string? key1,
        string? key2,
        string? key3,
        CancellationToken cancellationToken)
    {
        var keys = new[] { key1, key2, key3 }
            .Where(k => !string.IsNullOrWhiteSpace(k))
            .Select(k => k!)
            .ToList();

        if (keys.Count == 0)
        {
            return Array.Empty<TicketImageDto>();
        }

        var bucket = GetPrivateBucketName();
        var expiry = BusinessRulesConstants.DefaultSignedUrlExpirySeconds;
        var results = new List<TicketImageDto>(keys.Count);

        for (var i = 0; i < keys.Count; i++)
        {
            var signedUrl = await _storageService.GetSignedUrlAsync(bucket, keys[i], expiry, cancellationToken);
            results.Add(new TicketImageDto
            {
                Index = i + 1,
                SignedUrl = signedUrl,
                ExpiresInSeconds = expiry
            });
        }

        return results;
    }

    private string GetPrivateBucketName()
    {
        return _configuration["Supabase:Storage:PrivateDocumentsBucket"]
            ?? _configuration["Supabase:PrivateBucket"]
            ?? _configuration["Storage:PrivateBucket"]
            ?? DefaultPrivateDocumentsBucket;
    }

    private static string ResolveExtensionFromContentType(string? contentType)
    {
        return contentType?.ToLowerInvariant() switch
        {
            "image/png" => ".png",
            "image/webp" => ".webp",
            _ => ".jpg"
        };
    }

    private static int CountImages(string? k1, string? k2, string? k3)
    {
        var count = 0;
        if (!string.IsNullOrWhiteSpace(k1)) count++;
        if (!string.IsNullOrWhiteSpace(k2)) count++;
        if (!string.IsNullOrWhiteSpace(k3)) count++;
        return count;
    }

    private static TicketSeverity ParseSeverity(string raw)
    {
        return raw.Trim().ToUpperInvariant() switch
        {
            "LOW" => TicketSeverity.Low,
            "MEDIUM" => TicketSeverity.Medium,
            "HIGH" => TicketSeverity.High,
            "URGENT" => TicketSeverity.Urgent,
            _ => throw new BusinessRuleException(
                "FR-30",
                "Mức độ khẩn cấp không hợp lệ. Chỉ chấp nhận LOW, MEDIUM, HIGH hoặc URGENT.")
        };
    }

    private static TicketStatus ParseStatus(string raw)
    {
        return raw.Trim().ToUpperInvariant() switch
        {
            "NEW" => TicketStatus.New,
            "IN_PROGRESS" or "INPROGRESS" => TicketStatus.InProgress,
            "RESOLVED" => TicketStatus.Resolved,
            "CLOSED" => TicketStatus.Closed,
            _ => throw new BusinessRuleException(
                "FR-32",
                "Trạng thái sự cố không hợp lệ. Chỉ chấp nhận NEW, IN_PROGRESS, RESOLVED hoặc CLOSED.")
        };
    }

    private static string FormatSeverityCode(TicketSeverity severity)
    {
        return severity.ToString().ToUpperInvariant();
    }

    private static string GetSeverityLabel(TicketSeverity severity)
    {
        return severity switch
        {
            TicketSeverity.Low => "Thấp",
            TicketSeverity.Medium => "Trung bình",
            TicketSeverity.High => "Cao",
            TicketSeverity.Urgent => "Khẩn cấp",
            _ => "Trung bình"
        };
    }

    private static string FormatStatusCode(TicketStatus status)
    {
        return status == TicketStatus.InProgress
            ? "IN_PROGRESS"
            : status.ToString().ToUpperInvariant();
    }

    private static string GetStatusLabel(TicketStatus status)
    {
        return status switch
        {
            TicketStatus.New => "Mới",
            TicketStatus.InProgress => "Đang xử lý",
            TicketStatus.Resolved => "Đã xử lý",
            TicketStatus.Closed => "Đã đóng",
            _ => "Mới"
        };
    }
}
