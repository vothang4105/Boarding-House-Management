using MBHMS.Application.Common.Interfaces;
using MBHMS.Application.Common.Models;
using MBHMS.Application.Features.Auth.DTOs;
using MBHMS.Application.Features.Auth.Interfaces;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;

namespace MBHMS.WebApi.Controllers;

public class AuthController : BaseApiController
{
    public const string RefreshTokenCookieName = "mbhms_refresh_token";

    private readonly IAuthService _authService;
    private readonly ICurrentUserService _currentUserService;
    private readonly IConfiguration? _configuration;

    public AuthController(
        IAuthService authService,
        ICurrentUserService currentUserService,
        IConfiguration? configuration = null)
    {
        _authService = authService;
        _currentUserService = currentUserService;
        _configuration = configuration;
    }

    /// <summary>
    /// Đăng nhập hệ thống bằng Email và Mật khẩu (FR-45, NFR-04, NOTE-01, NOTE-02).
    /// </summary>
    [HttpPost("login")]
    [AllowAnonymous]
    [EnableRateLimiting("AuthLoginPolicy")]
    [ProducesResponseType(typeof(ApiResponse<AuthResponseDto>), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ApiResponse), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ApiResponse), StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(typeof(ApiResponse), StatusCodes.Status423Locked)]
    [ProducesResponseType(typeof(ApiResponse), StatusCodes.Status429TooManyRequests)]
    public async Task<IActionResult> Login(
        [FromBody] LoginRequestDto request,
        CancellationToken cancellationToken)
    {
        var session = await _authService.LoginAsync(request, cancellationToken);
        SetRefreshTokenCookie(session);

        return Ok(ApiResponse<AuthResponseDto>.SuccessResult(session.Response, "Đăng nhập thành công."));
    }

    /// <summary>
    /// Làm mới Access Token thông qua HttpOnly Refresh Token Cookie (NOTE-01, NOTE-03).
    /// </summary>
    [HttpPost("refresh")]
    [AllowAnonymous]
    [ProducesResponseType(typeof(ApiResponse<AuthResponseDto>), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ApiResponse), StatusCodes.Status401Unauthorized)]
    public async Task<IActionResult> Refresh(CancellationToken cancellationToken)
    {
        Request.Cookies.TryGetValue(RefreshTokenCookieName, out var rawRefreshToken);

        var session = await _authService.RefreshAsync(rawRefreshToken, cancellationToken);
        SetRefreshTokenCookie(session);

        return Ok(ApiResponse<AuthResponseDto>.SuccessResult(session.Response, "Làm mới phiên đăng nhập thành công."));
    }

    /// <summary>
    /// Đăng xuất và thu hồi Refresh Token hiện tại (NOTE-03).
    /// </summary>
    [HttpPost("logout")]
    [AllowAnonymous]
    [ProducesResponseType(typeof(ApiResponse), StatusCodes.Status200OK)]
    public async Task<IActionResult> Logout(CancellationToken cancellationToken)
    {
        Request.Cookies.TryGetValue(RefreshTokenCookieName, out var rawRefreshToken);
        await _authService.LogoutAsync(_currentUserService.UserId, rawRefreshToken, cancellationToken);
        ClearRefreshTokenCookie();

        return Ok(ApiResponse.SuccessResult("Đăng xuất thành công."));
    }

    /// <summary>
    /// Lấy thông tin phiên đăng nhập hiện tại từ JWT (NFR-05).
    /// </summary>
    [HttpGet("me")]
    [Authorize]
    [ProducesResponseType(typeof(ApiResponse<AuthUserDto>), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ApiResponse), StatusCodes.Status401Unauthorized)]
    public async Task<IActionResult> Me(CancellationToken cancellationToken)
    {
        if (!_currentUserService.UserId.HasValue)
        {
            throw new UnauthorizedAccessException("Yêu cầu xác thực tài khoản để thực hiện thao tác này.");
        }

        var user = await _authService.GetCurrentUserAsync(_currentUserService.UserId.Value, cancellationToken);
        return Ok(ApiResponse<AuthUserDto>.SuccessResult(user, "Lấy thông tin tài khoản thành công."));
    }

    /// <summary>
    /// Kích hoạt tài khoản Khách thuê lần đầu bằng liên kết trong Email (FR-44).
    /// </summary>
    [HttpPost("activate")]
    [AllowAnonymous]
    [ProducesResponseType(typeof(ApiResponse<ActivateAccountResponseDto>), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ApiResponse), StatusCodes.Status400BadRequest)]
    public async Task<IActionResult> Activate(
        [FromBody] ActivateAccountRequestDto request,
        CancellationToken cancellationToken)
    {
        var result = await _authService.ActivateAccountAsync(request, cancellationToken);
        return Ok(ApiResponse<ActivateAccountResponseDto>.SuccessResult(
            result,
            "Kích hoạt tài khoản thành công. Bạn có thể đăng nhập ngay bây giờ."));
    }

    /// <summary>
    /// Yêu cầu gửi email đặt lại mật khẩu (FR-46). Luôn trả thông báo trung tính chống lộ email.
    /// </summary>
    [HttpPost("forgot-password")]
    [AllowAnonymous]
    [EnableRateLimiting("AuthLoginPolicy")]
    [ProducesResponseType(typeof(ApiResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ApiResponse), StatusCodes.Status400BadRequest)]
    public async Task<IActionResult> ForgotPassword(
        [FromBody] ForgotPasswordRequestDto request,
        CancellationToken cancellationToken)
    {
        await _authService.ForgotPasswordAsync(request, cancellationToken);
        return Ok(ApiResponse.SuccessResult(
            "Nếu email tồn tại trong hệ thống, liên kết đặt lại mật khẩu (hiệu lực 15 phút) đã được gửi."));
    }

    /// <summary>
    /// Đặt lại mật khẩu mới từ liên kết khôi phục qua Email (FR-46).
    /// </summary>
    [HttpPost("reset-password")]
    [AllowAnonymous]
    [ProducesResponseType(typeof(ApiResponse<ResetPasswordResponseDto>), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ApiResponse), StatusCodes.Status400BadRequest)]
    public async Task<IActionResult> ResetPassword(
        [FromBody] ResetPasswordRequestDto request,
        CancellationToken cancellationToken)
    {
        var result = await _authService.ResetPasswordAsync(request, cancellationToken);
        return Ok(ApiResponse<ResetPasswordResponseDto>.SuccessResult(
            result,
            "Đặt lại mật khẩu thành công. Vui lòng đăng nhập bằng mật khẩu mới."));
    }

    private void SetRefreshTokenCookie(AuthSessionResult session)
    {
        // NOTE-01: RememberMe = true -> persistent cookie (14 ngày); false -> Session Cookie (hết hạn khi đóng trình duyệt)
        var expiresAt = session.IsPersistent ? session.RefreshTokenExpiresAt : (DateTimeOffset?)null;
        var cookieOptions = BuildRefreshTokenCookieOptions(expiresAt);

        Response.Cookies.Append(RefreshTokenCookieName, session.RawRefreshToken, cookieOptions);
    }

    private void ClearRefreshTokenCookie()
    {
        Response.Cookies.Delete(RefreshTokenCookieName, BuildRefreshTokenCookieOptions());
    }

    private CookieOptions BuildRefreshTokenCookieOptions(DateTimeOffset? expiresAt = null)
    {
        // Cross-site Cloud HTTPS (Vercel <-> Render/Railway) yêu cầu SameSite=None + Secure=true;
        // HTTP localhost giữ SameSite=Lax + Secure=false để trình duyệt lưu cookie bình thường.
        var useCrossSiteCookie = Request.IsHttps
            || (_configuration?.GetValue<bool>("Auth:CrossSiteCookie") ?? false);

        var cookieOptions = new CookieOptions
        {
            HttpOnly = true,
            Secure = useCrossSiteCookie,
            SameSite = useCrossSiteCookie ? SameSiteMode.None : SameSiteMode.Lax,
            Path = "/api/auth",
            IsEssential = true
        };

        if (expiresAt.HasValue)
        {
            cookieOptions.Expires = expiresAt.Value;
        }

        return cookieOptions;
    }
}
