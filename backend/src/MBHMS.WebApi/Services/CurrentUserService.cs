using System.Security.Claims;
using System.Text.Json;
using MBHMS.Application.Common.Interfaces;
using MBHMS.Domain.Enums;

namespace MBHMS.WebApi.Services;

public class CurrentUserService : ICurrentUserService
{
    private readonly IHttpContextAccessor _httpContextAccessor;

    public CurrentUserService(IHttpContextAccessor httpContextAccessor)
    {
        _httpContextAccessor = httpContextAccessor;
    }

    private ClaimsPrincipal? Principal => _httpContextAccessor.HttpContext?.User;

    public bool IsAuthenticated => Principal?.Identity?.IsAuthenticated == true;

    public Guid? UserId
    {
        get
        {
            if (!IsAuthenticated || Principal == null)
            {
                return null;
            }

            var rawId = Principal.FindFirstValue(ClaimTypes.NameIdentifier)
                        ?? Principal.FindFirstValue("sub");

            return Guid.TryParse(rawId, out var parsed) ? parsed : null;
        }
    }

    public string? Email => IsAuthenticated
        ? Principal?.FindFirstValue(ClaimTypes.Email) ?? Principal?.FindFirstValue("email")
        : null;

    public UserRole? Role
    {
        get
        {
            if (!IsAuthenticated || Principal == null)
            {
                return null;
            }

            var rawRole = Principal.FindFirstValue(ClaimTypes.Role)
                          ?? Principal.FindFirstValue("role");

            return Enum.TryParse<UserRole>(rawRole, ignoreCase: true, out var parsed)
                ? parsed
                : null;
        }
    }

    public IReadOnlyList<Guid> AssignedBuildingIds
    {
        get
        {
            if (!IsAuthenticated || Principal == null)
            {
                return Array.Empty<Guid>();
            }

            var claims = Principal.FindAll("building_ids").Select(c => c.Value).ToList();
            if (claims.Count == 0)
            {
                return Array.Empty<Guid>();
            }

            var result = new List<Guid>();
            foreach (var claimValue in claims)
            {
                if (string.IsNullOrWhiteSpace(claimValue))
                {
                    continue;
                }

                var trimmed = claimValue.Trim();
                if (trimmed.StartsWith('['))
                {
                    try
                    {
                        var rawArray = JsonSerializer.Deserialize<string[]>(trimmed);
                        if (rawArray != null)
                        {
                            foreach (var item in rawArray)
                            {
                                if (Guid.TryParse(item, out var guidItem))
                                {
                                    result.Add(guidItem);
                                }
                            }
                        }
                    }
                    catch (JsonException)
                    {
                        // Bỏ qua chuỗi JSON không hợp lệ trong claim
                    }
                }
                else
                {
                    foreach (var part in trimmed.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
                    {
                        if (Guid.TryParse(part, out var guidPart))
                        {
                            result.Add(guidPart);
                        }
                    }
                }
            }

            return result;
        }
    }

    public bool IsOwner => IsAuthenticated && Role == UserRole.Owner;
    public bool IsManager => IsAuthenticated && Role == UserRole.Manager;
    public bool IsTenant => IsAuthenticated && Role == UserRole.Tenant;
}
