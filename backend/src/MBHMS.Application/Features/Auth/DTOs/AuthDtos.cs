namespace MBHMS.Application.Features.Auth.DTOs;

public sealed record LoginRequestDto
{
    public string Email { get; init; } = string.Empty;
    public string Password { get; init; } = string.Empty;
    public bool RememberMe { get; init; }
}

public sealed record AuthUserDto
{
    public Guid Id { get; init; }
    public string Email { get; init; } = string.Empty;
    public string FullName { get; init; } = string.Empty;
    public string PhoneNumber { get; init; } = string.Empty;
    public string Role { get; init; } = string.Empty;
    public IReadOnlyList<Guid> BuildingIds { get; init; } = Array.Empty<Guid>();
    public Guid? TenantId { get; init; }
}

public sealed record AuthResponseDto
{
    public string AccessToken { get; init; } = string.Empty;
    public string TokenType { get; init; } = "Bearer";
    public int ExpiresIn { get; init; }
    public AuthUserDto User { get; init; } = new();
}

public sealed record AuthSessionResult
{
    public AuthResponseDto Response { get; init; } = new();
    public string RawRefreshToken { get; init; } = string.Empty;
    public DateTimeOffset RefreshTokenExpiresAt { get; init; }
    public bool IsPersistent { get; init; }
}

public sealed record ActivateAccountRequestDto
{
    public string ActivationToken { get; init; } = string.Empty;
    public string NewPassword { get; init; } = string.Empty;
    public string ConfirmPassword { get; init; } = string.Empty;
}

public sealed record ActivateAccountResponseDto
{
    public string Email { get; init; } = string.Empty;
    public DateTimeOffset ActivatedAt { get; init; }
}

public sealed record ForgotPasswordRequestDto
{
    public string Email { get; init; } = string.Empty;
}

public sealed record ResetPasswordRequestDto
{
    public string Email { get; init; } = string.Empty;
    public string ResetToken { get; init; } = string.Empty;
    public string NewPassword { get; init; } = string.Empty;
    public string ConfirmPassword { get; init; } = string.Empty;
}

public sealed record ResetPasswordResponseDto
{
    public DateTimeOffset ResetAt { get; init; }
}
