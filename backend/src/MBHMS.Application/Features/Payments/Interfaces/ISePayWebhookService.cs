using MBHMS.Application.Features.Payments.DTOs;

namespace MBHMS.Application.Features.Payments.Interfaces;

public interface ISePayWebhookService
{
    /// <summary>
    /// Xác thực Header "Authorization: Apikey <SEPAY_WEBHOOK_SECRET>" bằng so sánh hằng thời gian (FR-26, CR-01).
    /// </summary>
    bool VerifyWebhookApiKey(string? authorizationHeader);

    /// <summary>
    /// Bóc tách mã hóa đơn theo chuẩn Regex HD\d{6}[A-Z0-9]+ từ code, content hoặc description.
    /// </summary>
    string? ExtractInvoiceCode(string? code, string? content, string? description);

    /// <summary>
    /// Xử lý đối soát thanh toán tự động Idempotent từ SePay Webhook (FR-26, CR-01, NFR-11).
    /// </summary>
    Task<SePayWebhookResultDto> ProcessWebhookAsync(
        SePayWebhookPayloadDto payload,
        string rawPayloadJson,
        CancellationToken cancellationToken = default);
}
