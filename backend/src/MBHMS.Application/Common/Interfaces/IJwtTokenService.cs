using MBHMS.Domain.Entities;

namespace MBHMS.Application.Common.Interfaces;

public interface IJwtTokenService
{
    (string Token, int ExpiresInSeconds) GenerateAccessToken(User user, IReadOnlyCollection<Guid> assignedBuildingIds);
    string GenerateSecureToken();
    string HashToken(string rawToken);
}
