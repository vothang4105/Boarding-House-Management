using System.Text.Json;
using MBHMS.Application.Features.Payments.DTOs;
using MBHMS.Application.Features.Payments.Interfaces;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace MBHMS.WebApi.Controllers;

[ApiController]
[Route("api/webhooks")]
public class WebhooksController : ControllerBase
{
    private static readonly JsonSerializerOptions WebhookJsonOptions = new()
    {
        PropertyNameCaseInsensitive = true
    };

    private readonly ISePayWebhookService _sePayWebhookService;

    public WebhooksController(ISePayWebhookService sePayWebhookService)
    {
        _sePayWebhookService = sePayWebhookService;
    }

    /// <summary>
    /// Nhận Webhook đối soát thanh toán tự động từ cổng SePay (FR-26, CR-01).
    /// Xác thực bằng Header "Authorization: Apikey &lt;SEPAY_WEBHOOK_SECRET&gt;".
    /// </summary>
    [HttpPost("sepay")]
    [AllowAnonymous]
    [ProducesResponseType(typeof(SePayWebhookResultDto), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    public async Task<IActionResult> HandleSePayWebhook(
        [FromBody] JsonElement rawBody,
        CancellationToken cancellationToken = default)
    {
        var authHeader = Request?.Headers.Authorization.ToString();
        if (!_sePayWebhookService.VerifyWebhookApiKey(authHeader))
        {
            return Unauthorized(new
            {
                success = false,
                message = "Xác thực Apikey SePay không hợp lệ."
            });
        }

        var rawJson = rawBody.GetRawText();
        SePayWebhookPayloadDto? payload;
        try
        {
            payload = JsonSerializer.Deserialize<SePayWebhookPayloadDto>(rawJson, WebhookJsonOptions);
        }
        catch (JsonException)
        {
            return BadRequest(new
            {
                success = false,
                message = "Định dạng dữ liệu SePay Webhook không hợp lệ."
            });
        }

        if (payload is null)
        {
            return BadRequest(new
            {
                success = false,
                message = "Thiếu nội dung giao dịch SePay Webhook."
            });
        }

        var result = await _sePayWebhookService.ProcessWebhookAsync(payload, rawJson, cancellationToken);
        return Ok(result);
    }
}
