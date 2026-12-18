using MBHMS.Application.Common.Models;
using MBHMS.Domain.Exceptions;
using Microsoft.AspNetCore.Diagnostics;

namespace MBHMS.WebApi.Middlewares;

public class GlobalExceptionHandler : IExceptionHandler
{
    private readonly ILogger<GlobalExceptionHandler> _logger;

    public GlobalExceptionHandler(ILogger<GlobalExceptionHandler> logger)
    {
        _logger = logger;
    }

    public async ValueTask<bool> TryHandleAsync(
        HttpContext httpContext,
        Exception exception,
        CancellationToken cancellationToken)
    {
        _logger.LogError(exception, "Đã xảy ra ngoại lệ chưa được xử lý: {Message}", exception.Message);

        var (statusCode, message, errors) = exception switch
        {
            ValidationException validationEx => (
                StatusCodes.Status400BadRequest,
                validationEx.Message,
                validationEx.Errors.Count > 0 ? (object)validationEx.Errors : null
            ),
            BusinessRuleException brEx => (
                StatusCodes.Status400BadRequest,
                brEx.Message,
                !string.IsNullOrEmpty(brEx.RuleCode) ? (object)new { ruleCode = brEx.RuleCode } : null
            ),
            NotFoundException notFoundEx => (
                StatusCodes.Status404NotFound,
                notFoundEx.Message,
                null
            ),
            ConflictException conflictEx => (
                StatusCodes.Status409Conflict,
                conflictEx.Message,
                BuildConflictErrors(conflictEx)
            ),
            AccountLockedException lockedEx => (
                StatusCodes.Status423Locked,
                lockedEx.Message,
                (object)new
                {
                    lockoutEndAt = lockedEx.LockoutEndAt,
                    remainingMinutes = lockedEx.RemainingMinutes
                }
            ),
            ForbiddenAccessException forbiddenEx => (
                StatusCodes.Status403Forbidden,
                forbiddenEx.Message,
                null
            ),
            UnauthorizedAccessException unauthEx => (
                StatusCodes.Status401Unauthorized,
                string.IsNullOrWhiteSpace(unauthEx.Message)
                    ? "Yêu cầu xác thực tài khoản để thực hiện thao tác này."
                    : unauthEx.Message,
                null
            ),
            _ => (
                StatusCodes.Status500InternalServerError,
                "Đã xảy ra lỗi nội bộ máy chủ. Vui lòng thử lại sau.",
                null
            )
        };

        httpContext.Response.StatusCode = statusCode;
        httpContext.Response.ContentType = "application/json; charset=utf-8";

        var response = ApiResponse.FailureResult(message, errors);

        await httpContext.Response.WriteAsJsonAsync(response, cancellationToken);

        return true;
    }

    private static object? BuildConflictErrors(ConflictException conflictEx)
    {
        var hasRuleCode = !string.IsNullOrEmpty(conflictEx.RuleCode);
        var hasDetails = conflictEx.Details is { Count: > 0 };

        if (!hasRuleCode && !hasDetails)
        {
            return null;
        }

        var payload = new Dictionary<string, object?>();
        if (hasRuleCode)
        {
            payload["ruleCode"] = conflictEx.RuleCode;
        }

        if (hasDetails)
        {
            foreach (var kv in conflictEx.Details!)
            {
                payload[kv.Key] = kv.Value;
            }
        }

        return payload;
    }
}
