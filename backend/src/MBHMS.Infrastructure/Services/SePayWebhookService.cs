using System.Globalization;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;
using MBHMS.Application.Common.Interfaces;
using MBHMS.Application.Features.Payments.DTOs;
using MBHMS.Application.Features.Payments.Interfaces;
using MBHMS.Domain.Common;
using MBHMS.Domain.Entities;
using MBHMS.Domain.Enums;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging;

namespace MBHMS.Infrastructure.Services;

public class SePayWebhookService : ISePayWebhookService
{
    private const string ApiKeyPrefix = "Apikey ";
    private static readonly Regex InvoiceCodeRegex = new(@"HD\d{6}[A-Z0-9]+", RegexOptions.IgnoreCase | RegexOptions.Compiled);
    private static readonly TimeSpan VietnamOffset = TimeSpan.FromHours(7);

    private readonly IApplicationDbContext _dbContext;
    private readonly IDateTimeProvider _dateTimeProvider;
    private readonly IEmailService _emailService;
    private readonly IConfiguration _configuration;
    private readonly ILogger<SePayWebhookService> _logger;

    public SePayWebhookService(
        IApplicationDbContext dbContext,
        IDateTimeProvider dateTimeProvider,
        IEmailService emailService,
        IConfiguration configuration,
        ILogger<SePayWebhookService> logger)
    {
        _dbContext = dbContext;
        _dateTimeProvider = dateTimeProvider;
        _emailService = emailService;
        _configuration = configuration;
        _logger = logger;
    }

    public bool VerifyWebhookApiKey(string? authorizationHeader)
    {
        var configuredSecret = (_configuration["SePay:WebhookSecret"] ?? string.Empty).Trim();
        if (string.IsNullOrWhiteSpace(configuredSecret)
            || configuredSecret.Equals("YOUR_SEPAY_WEBHOOK_SECRET", StringComparison.OrdinalIgnoreCase))
        {
            return false;
        }

        if (string.IsNullOrWhiteSpace(authorizationHeader))
        {
            return false;
        }

        var trimmedHeader = authorizationHeader.Trim();
        if (!trimmedHeader.StartsWith(ApiKeyPrefix, StringComparison.OrdinalIgnoreCase))
        {
            return false;
        }

        var providedSecret = trimmedHeader[ApiKeyPrefix.Length..].Trim();
        if (string.IsNullOrEmpty(providedSecret))
        {
            return false;
        }

        var expectedBytes = Encoding.UTF8.GetBytes(configuredSecret);
        var providedBytes = Encoding.UTF8.GetBytes(providedSecret);

        return CryptographicOperations.FixedTimeEquals(expectedBytes, providedBytes);
    }

    public string? ExtractInvoiceCode(string? code, string? content, string? description)
    {
        foreach (var candidate in new[] { code, content, description })
        {
            if (string.IsNullOrWhiteSpace(candidate))
            {
                continue;
            }

            var match = InvoiceCodeRegex.Match(candidate);
            if (match.Success)
            {
                return match.Value.ToUpperInvariant();
            }
        }

        return null;
    }

    public async Task<SePayWebhookResultDto> ProcessWebhookAsync(
        SePayWebhookPayloadDto payload,
        string rawPayloadJson,
        CancellationToken cancellationToken = default)
    {
        // 1. Bỏ qua giao dịch chi ra hoặc số tiền không hợp lệ
        if (!string.Equals(payload.TransferType?.Trim(), "in", StringComparison.OrdinalIgnoreCase)
            || payload.TransferAmount <= 0m)
        {
            return new SePayWebhookResultDto
            {
                Success = true,
                Ignored = true,
                Reason = "OUTGOING_OR_NON_POSITIVE_TRANSFER"
            };
        }

        var externalTransactionId = payload.Id > 0
            ? payload.Id.ToString(CultureInfo.InvariantCulture)
            : payload.ReferenceCode?.Trim();

        if (string.IsNullOrWhiteSpace(externalTransactionId))
        {
            return new SePayWebhookResultDto
            {
                Success = true,
                Ignored = true,
                Reason = "MISSING_TRANSACTION_ID"
            };
        }

        // 2. Chống trùng Idempotent qua ExternalTransactionId
        var alreadyProcessed = await _dbContext.PaymentTransactions
            .IgnoreQueryFilters()
            .AsNoTracking()
            .AnyAsync(pt => pt.ExternalTransactionId == externalTransactionId, cancellationToken);

        if (alreadyProcessed)
        {
            _logger.LogInformation(
                "Bỏ qua SePay Webhook trùng lặp cho ExternalTransactionId={ExternalTxId}.",
                externalTransactionId);

            return new SePayWebhookResultDto
            {
                Success = true,
                Duplicate = true,
                Reason = "DUPLICATE_TRANSACTION"
            };
        }

        // 3. Bóc tách mã hóa đơn (HD\d{6}[A-Z0-9]+)
        var extractedCode = ExtractInvoiceCode(payload.Code, payload.Content, payload.Description);
        var now = _dateTimeProvider.NowOffset;

        if (string.IsNullOrWhiteSpace(extractedCode))
        {
            _logger.LogWarning(
                "SePay Webhook #{ExternalTxId} ({Amount}đ) không chứa mã hóa đơn hợp lệ. Nội dung: {Content}",
                externalTransactionId,
                payload.TransferAmount,
                payload.Content);

            await NotifyActiveOwnersAsync(
                title: "Giao dịch SePay không khớp mã hóa đơn",
                content: $"Nhận {FormatVnd(payload.TransferAmount)} (GD #{externalTransactionId}) nhưng không tìm thấy mã hóa đơn trong nội dung: \"{payload.Content ?? "Trống"}\".",
                now: now,
                cancellationToken: cancellationToken);
            await _dbContext.SaveChangesAsync(cancellationToken);

            return new SePayWebhookResultDto
            {
                Success = true,
                Matched = false,
                Reason = "INVOICE_NOT_FOUND"
            };
        }

        // 4. Tra cứu hóa đơn (.IgnoreQueryFilters() vì Webhook chạy ngoài ngữ cảnh JWT)
        var invoice = await _dbContext.Invoices
            .IgnoreQueryFilters()
            .Include(i => i.Room)
                .ThenInclude(r => r.Building)
            .Include(i => i.Contract)
                .ThenInclude(c => c.RepresentativeTenant)
                    .ThenInclude(t => t.User)
            .FirstOrDefaultAsync(
                i => !i.IsDeleted && i.InvoiceCode.ToUpper() == extractedCode,
                cancellationToken);

        if (invoice is null)
        {
            _logger.LogWarning(
                "SePay Webhook #{ExternalTxId}: Không tìm thấy hóa đơn mã {InvoiceCode}.",
                externalTransactionId,
                extractedCode);

            await NotifyActiveOwnersAsync(
                title: $"Không tìm thấy hóa đơn {extractedCode}",
                content: $"Nhận {FormatVnd(payload.TransferAmount)} (GD #{externalTransactionId}) mang mã {extractedCode} nhưng hóa đơn không tồn tại trong hệ thống.",
                now: now,
                cancellationToken: cancellationToken);
            await _dbContext.SaveChangesAsync(cancellationToken);

            return new SePayWebhookResultDto
            {
                Success = true,
                Matched = false,
                InvoiceCode = extractedCode,
                Reason = "INVOICE_NOT_FOUND"
            };
        }

        // 5. Kiểm tra trạng thái hợp lệ (chỉ đối soát SENT hoặc OVERDUE)
        if (invoice.Status is not (InvoiceStatus.Sent or InvoiceStatus.Overdue))
        {
            _logger.LogWarning(
                "SePay Webhook #{ExternalTxId}: Hóa đơn {InvoiceCode} đang ở trạng thái {Status}, bỏ qua ghi nhận.",
                externalTransactionId,
                invoice.InvoiceCode,
                invoice.Status);

            await NotifyActiveOwnersAsync(
                title: $"Giao dịch trùng cho hóa đơn {invoice.InvoiceCode}",
                content: $"Nhận thêm {FormatVnd(payload.TransferAmount)} (GD #{externalTransactionId}) cho hóa đơn {invoice.InvoiceCode} vốn đang ở trạng thái {invoice.Status}.",
                now: now,
                cancellationToken: cancellationToken);
            await _dbContext.SaveChangesAsync(cancellationToken);

            return new SePayWebhookResultDto
            {
                Success = true,
                Matched = false,
                InvoiceCode = invoice.InvoiceCode,
                Reason = "INVOICE_NOT_PAYABLE"
            };
        }

        // 6. Kiểm tra thiếu tiền
        if (payload.TransferAmount < invoice.TotalAmount)
        {
            var shortage = invoice.TotalAmount - payload.TransferAmount;
            _logger.LogWarning(
                "SePay Webhook #{ExternalTxId}: Chuyển thiếu tiền cho hóa đơn {InvoiceCode} (Nhận {Received} / Cần {Expected}).",
                externalTransactionId,
                invoice.InvoiceCode,
                payload.TransferAmount,
                invoice.TotalAmount);

            await NotifyActiveOwnersAsync(
                title: $"Chuyển khoản thiếu tiền · {invoice.InvoiceCode}",
                content: $"Phòng {invoice.Room.RoomNumber} chuyển {FormatVnd(payload.TransferAmount)} / cần thu {FormatVnd(invoice.TotalAmount)} (thiếu {FormatVnd(shortage)}, GD #{externalTransactionId}).",
                now: now,
                cancellationToken: cancellationToken);
            await _dbContext.SaveChangesAsync(cancellationToken);

            return new SePayWebhookResultDto
            {
                Success = true,
                Matched = false,
                InvoiceCode = invoice.InvoiceCode,
                Reason = "UNDERPAID"
            };
        }

        // 7. Khớp mã & đủ/dư tiền -> Ghi giao dịch, đổi PAID, bắn thông báo & AuditLogs (PerformedByUserId = null)
        var transactionTime = ParseVietnamTransactionDate(payload.TransactionDate, now);
        var normalizedRawJson = string.IsNullOrWhiteSpace(rawPayloadJson)
            ? JsonSerializer.Serialize(payload)
            : rawPayloadJson;

        var transaction = new PaymentTransaction
        {
            Id = Guid.CreateVersion7(),
            InvoiceId = invoice.Id,
            ExternalTransactionId = externalTransactionId,
            Amount = payload.TransferAmount,
            PaymentMethod = PaymentMethod.SePayVietQR,
            TransactionDate = transactionTime,
            GatewayResponsePayload = normalizedRawJson,
            CreatedAt = now
        };

        await _dbContext.PaymentTransactions.AddAsync(transaction, cancellationToken);

        invoice.Status = InvoiceStatus.Paid;
        invoice.PaymentMethod = PaymentMethod.SePayVietQR;
        invoice.PaidAt = transactionTime;

        var tenant = invoice.Contract.RepresentativeTenant;
        if (tenant.UserId.HasValue && (tenant.User is null || !tenant.User.IsDeleted))
        {
            await _dbContext.Notifications.AddAsync(new Notification
            {
                Id = Guid.CreateVersion7(),
                UserId = tenant.UserId.Value,
                Title = $"Thanh toán VietQR thành công · {invoice.InvoiceCode}",
                Content = $"Hệ thống đã tự động xác nhận {FormatVnd(payload.TransferAmount)} cho Phòng {invoice.Room.RoomNumber} (GD #{externalTransactionId}).",
                Type = NotificationType.Invoice,
                IsRead = false,
                CreatedAt = now
            }, cancellationToken);
        }

        await NotifyActiveOwnersAsync(
            title: $"Đã thu VietQR · Phòng {invoice.Room.RoomNumber}",
            content: $"Hóa đơn {invoice.InvoiceCode} đã thanh toán tự động {FormatVnd(payload.TransferAmount)} qua {payload.Gateway ?? "SePay"} (GD #{externalTransactionId}).",
            now: now,
            cancellationToken: cancellationToken);

        await _dbContext.SaveChangesAsync(cancellationToken);

        await TrySendReceiptEmailAsync(invoice, transactionTime, externalTransactionId, cancellationToken);

        return new SePayWebhookResultDto
        {
            Success = true,
            Matched = true,
            InvoiceCode = invoice.InvoiceCode,
            TransactionId = transaction.Id
        };
    }

    private async Task NotifyActiveOwnersAsync(
        string title,
        string content,
        DateTimeOffset now,
        CancellationToken cancellationToken)
    {
        var ownerIds = await _dbContext.Users
            .IgnoreQueryFilters()
            .AsNoTracking()
            .Where(u => !u.IsDeleted && u.IsActive && u.Role == UserRole.Owner)
            .Select(u => u.Id)
            .ToListAsync(cancellationToken);

        foreach (var ownerId in ownerIds)
        {
            await _dbContext.Notifications.AddAsync(new Notification
            {
                Id = Guid.CreateVersion7(),
                UserId = ownerId,
                Title = title,
                Content = content,
                Type = NotificationType.Invoice,
                IsRead = false,
                CreatedAt = now
            }, cancellationToken);
        }
    }

    private async Task TrySendReceiptEmailAsync(
        Invoice invoice,
        DateTimeOffset paidAt,
        string externalTransactionId,
        CancellationToken cancellationToken)
    {
        var tenant = invoice.Contract.RepresentativeTenant;
        var recipientEmail = !string.IsNullOrWhiteSpace(tenant.User?.Email)
            ? tenant.User.Email.Trim()
            : tenant.Email?.Trim();

        if (string.IsNullOrWhiteSpace(recipientEmail))
        {
            return;
        }

        var frontendUrl = (_configuration["Frontend:BaseUrl"]
            ?? _configuration["FrontendUrl"]
            ?? "http://localhost:3000").TrimEnd('/');
        var actionUrl = $"{frontendUrl}/my-invoices";

        var (subject, htmlBody) = EmailTemplateBuilder.BuildPaymentReceiptEmail(
            recipientName: tenant.FullName,
            invoiceCode: invoice.InvoiceCode,
            billingMonth: invoice.BillingMonth,
            roomNumber: invoice.Room.RoomNumber,
            buildingName: invoice.Room.Building.Name,
            totalAmount: invoice.TotalAmount,
            paymentMethodLabel: "Chuyển khoản VietQR",
            paidAt: paidAt,
            note: $"Mã giao dịch SePay #{externalTransactionId}",
            actionUrl: actionUrl);

        try
        {
            await _emailService.SendEmailAsync(
                recipientEmail,
                subject,
                htmlBody,
                isHtml: true,
                cancellationToken: cancellationToken);
        }
        catch (Exception ex)
        {
            _logger.LogWarning(
                ex,
                "Không thể gửi email biên lai SePay cho hóa đơn {InvoiceCode} tới {RecipientEmail}. Trạng thái PAID vẫn được bảo toàn.",
                invoice.InvoiceCode,
                recipientEmail);
        }
    }

    private static DateTimeOffset ParseVietnamTransactionDate(string? rawDate, DateTimeOffset fallback)
    {
        if (string.IsNullOrWhiteSpace(rawDate))
        {
            return fallback;
        }

        var trimmed = rawDate.Trim();
        var formats = new[] { "yyyy-MM-dd HH:mm:ss", "yyyy-MM-ddTHH:mm:ss", "dd/MM/yyyy HH:mm:ss" };
        if (DateTime.TryParseExact(trimmed, formats, CultureInfo.InvariantCulture, DateTimeStyles.None, out var localDt))
        {
            return new DateTimeOffset(localDt, VietnamOffset);
        }

        if (DateTimeOffset.TryParse(trimmed, CultureInfo.InvariantCulture, DateTimeStyles.AssumeUniversal, out var parsedOffset))
        {
            return parsedOffset.ToOffset(VietnamOffset);
        }

        return fallback;
    }

    private static string FormatVnd(decimal amount)
    {
        return string.Format(
            CultureInfo.InvariantCulture,
            "{0:N0}",
            Math.Round(amount, 0, MidpointRounding.AwayFromZero))
            .Replace(",", ".") + "₫";
    }
}
