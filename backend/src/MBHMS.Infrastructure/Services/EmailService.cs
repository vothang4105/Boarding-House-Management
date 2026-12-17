using System.Net.Http.Headers;
using System.Text;
using System.Text.Encodings.Web;
using System.Text.Json;
using MBHMS.Application.Common.Interfaces;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging;

namespace MBHMS.Infrastructure.Services;

public class EmailService : IEmailService
{
    private const string ResendEndpoint = "https://api.resend.com/emails";

    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping
    };

    private static readonly HttpClient SharedHttpClient = new(new SocketsHttpHandler
    {
        PooledConnectionLifetime = TimeSpan.FromMinutes(5)
    })
    {
        Timeout = TimeSpan.FromSeconds(15)
    };

    private readonly IConfiguration _configuration;
    private readonly ILogger<EmailService> _logger;
    private readonly HttpClient _httpClient;

    public EmailService(
        IConfiguration configuration,
        ILogger<EmailService> logger,
        HttpClient? httpClient = null)
    {
        _configuration = configuration;
        _logger = logger;
        _httpClient = httpClient ?? SharedHttpClient;
    }

    public Task SendEmailAsync(
        string to,
        string subject,
        string body,
        bool isHtml = true,
        CancellationToken cancellationToken = default)
    {
        return SendInternalAsync(to, subject, body, isHtml, attachmentBytes: null, attachmentFileName: null, cancellationToken);
    }

    public Task SendEmailWithAttachmentAsync(
        string to,
        string subject,
        string body,
        byte[] attachmentBytes,
        string attachmentFileName,
        CancellationToken cancellationToken = default)
    {
        return SendInternalAsync(to, subject, body, isHtml: true, attachmentBytes, attachmentFileName, cancellationToken);
    }

    private async Task SendInternalAsync(
        string to,
        string subject,
        string body,
        bool isHtml,
        byte[]? attachmentBytes,
        string? attachmentFileName,
        CancellationToken cancellationToken)
    {
        var apiKey = _configuration["Email:Resend:ApiKey"]
                     ?? _configuration["Email:ResendApiKey"];

        var fromEmail = _configuration["Email:FromEmail"] ?? "onboarding@resend.dev";
        var fromName = _configuration["Email:FromName"] ?? "Nhà Trọ Chị Lan (MBHMS)";
        var fromHeader = fromEmail.Contains('<') ? fromEmail : $"{fromName} <{fromEmail}>";

        if (string.IsNullOrWhiteSpace(apiKey)
            || apiKey.StartsWith("re_YOUR_", StringComparison.OrdinalIgnoreCase)
            || apiKey.Equals("re_your_api_key", StringComparison.OrdinalIgnoreCase))
        {
            _logger.LogWarning(
                "Resend API Key chưa được cấu hình trong User Secrets. Bỏ qua gửi email thực tế tới {Recipient} (Tiêu đề: {Subject}).",
                to,
                subject);
            return;
        }

        var payload = new Dictionary<string, object>
        {
            ["from"] = fromHeader,
            ["to"] = new[] { to },
            ["subject"] = subject
        };

        if (isHtml)
        {
            payload["html"] = body;
        }
        else
        {
            payload["text"] = body;
        }

        if (attachmentBytes is { Length: > 0 } && !string.IsNullOrWhiteSpace(attachmentFileName))
        {
            payload["attachments"] = new[]
            {
                new
                {
                    filename = attachmentFileName,
                    content = Convert.ToBase64String(attachmentBytes)
                }
            };
        }

        using var requestMessage = new HttpRequestMessage(HttpMethod.Post, ResendEndpoint)
        {
            Content = new StringContent(JsonSerializer.Serialize(payload, JsonOptions), Encoding.UTF8, "application/json")
        };
        requestMessage.Headers.Authorization = new AuthenticationHeaderValue("Bearer", apiKey);

        using var response = await _httpClient.SendAsync(requestMessage, cancellationToken);
        if (!response.IsSuccessStatusCode)
        {
            var errorBody = await response.Content.ReadAsStringAsync(cancellationToken);
            _logger.LogError(
                "Gửi email Resend thất bại tới {Recipient}. HTTP {StatusCode}: {ResponseBody}",
                to,
                (int)response.StatusCode,
                errorBody);

            throw new InvalidOperationException(
                $"Không thể gửi email qua dịch vụ Resend (mã lỗi {(int)response.StatusCode}). Vui lòng kiểm tra cấu hình Email.");
        }

        _logger.LogInformation("Đã gửi email qua Resend thành công tới {Recipient} (Tiêu đề: {Subject}).", to, subject);
    }
}
