using System.Buffers.Text;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using MBHMS.Application.Common.Interfaces;
using MBHMS.Domain.Common;
using MBHMS.Domain.Constants;
using MBHMS.Domain.Entities;
using Microsoft.Extensions.Configuration;

namespace MBHMS.Infrastructure.Services;

public class JwtTokenService : IJwtTokenService
{
    private const string DefaultDevSecret = "super_secret_jwt_key_at_least_32_characters_long_for_security_compliance";

    private readonly IConfiguration _configuration;
    private readonly IDateTimeProvider _dateTimeProvider;

    public JwtTokenService(IConfiguration configuration, IDateTimeProvider dateTimeProvider)
    {
        _configuration = configuration;
        _dateTimeProvider = dateTimeProvider;
    }

    public (string Token, int ExpiresInSeconds) GenerateAccessToken(
        User user,
        IReadOnlyCollection<Guid> assignedBuildingIds)
    {
        var secret = _configuration["Jwt:Secret"] ?? DefaultDevSecret;
        if (Encoding.UTF8.GetByteCount(secret) < 32)
        {
            throw new InvalidOperationException("Cấu hình Jwt:Secret phải có độ dài tối thiểu 32 ký tự.");
        }

        var issuer = _configuration["Jwt:Issuer"] ?? "MBHMS.WebApi";
        var audience = _configuration["Jwt:Audience"] ?? "MBHMS.Client";

        var expiryMinutes = BusinessRulesConstants.DefaultAccessTokenMinutes;
        if (int.TryParse(_configuration["Jwt:AccessTokenMinutes"], out var configuredAccess) && configuredAccess > 0)
        {
            expiryMinutes = configuredAccess;
        }
        else if (int.TryParse(_configuration["Jwt:ExpiryMinutes"], out var configuredExpiry) && configuredExpiry > 0)
        {
            expiryMinutes = configuredExpiry;
        }

        var nowUtc = _dateTimeProvider.NowOffset.ToUniversalTime();
        var expUtc = nowUtc.AddMinutes(expiryMinutes);

        var headerJson = JsonSerializer.Serialize(new
        {
            alg = "HS256",
            typ = "JWT"
        });

        var payload = new Dictionary<string, object>
        {
            ["sub"] = user.Id.ToString(),
            ["email"] = user.Email,
            ["role"] = user.Role.ToString().ToUpperInvariant(),
            ["building_ids"] = assignedBuildingIds.Select(id => id.ToString()).ToArray(),
            ["jti"] = Guid.NewGuid().ToString("N"),
            ["iss"] = issuer,
            ["aud"] = audience,
            ["iat"] = nowUtc.ToUnixTimeSeconds(),
            ["nbf"] = nowUtc.ToUnixTimeSeconds(),
            ["exp"] = expUtc.ToUnixTimeSeconds()
        };

        var payloadJson = JsonSerializer.Serialize(payload);

        var headerSegment = Base64Url.EncodeToString(Encoding.UTF8.GetBytes(headerJson));
        var payloadSegment = Base64Url.EncodeToString(Encoding.UTF8.GetBytes(payloadJson));
        var signingInput = $"{headerSegment}.{payloadSegment}";

        var keyBytes = Encoding.UTF8.GetBytes(secret);
        var signatureBytes = HMACSHA256.HashData(keyBytes, Encoding.ASCII.GetBytes(signingInput));
        var signatureSegment = Base64Url.EncodeToString(signatureBytes);

        return ($"{signingInput}.{signatureSegment}", expiryMinutes * 60);
    }

    public string GenerateSecureToken()
    {
        var bytes = RandomNumberGenerator.GetBytes(64);
        return Base64Url.EncodeToString(bytes);
    }

    public string HashToken(string rawToken)
    {
        if (string.IsNullOrWhiteSpace(rawToken))
        {
            return string.Empty;
        }

        var hashBytes = SHA256.HashData(Encoding.UTF8.GetBytes(rawToken));
        return Convert.ToHexString(hashBytes);
    }
}
