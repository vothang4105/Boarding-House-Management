using MBHMS.Application.Features.Auth.DTOs;

namespace MBHMS.Application.Features.Auth.Interfaces;

public interface IAuthService
{
    Task<AuthSessionResult> LoginAsync(LoginRequestDto request, CancellationToken cancellationToken = default);
    Task<AuthSessionResult> RefreshAsync(string? rawRefreshToken, CancellationToken cancellationToken = default);
    Task LogoutAsync(Guid? currentUserId, string? rawRefreshToken, CancellationToken cancellationToken = default);
    Task<AuthUserDto> GetCurrentUserAsync(Guid userId, CancellationToken cancellationToken = default);
    Task<ActivateAccountResponseDto> ActivateAccountAsync(ActivateAccountRequestDto request, CancellationToken cancellationToken = default);
    Task ForgotPasswordAsync(ForgotPasswordRequestDto request, CancellationToken cancellationToken = default);
    Task<ResetPasswordResponseDto> ResetPasswordAsync(ResetPasswordRequestDto request, CancellationToken cancellationToken = default);
}
