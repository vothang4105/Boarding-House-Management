namespace MBHMS.Application.Features.Users.DTOs;

public sealed record BuildingSummaryDto
{
    public Guid Id { get; init; }
    public string Name { get; init; } = string.Empty;
    public string Address { get; init; } = string.Empty;
    public int TotalRooms { get; init; }
    public Guid ManagerId { get; init; }
    public string ManagerName { get; init; } = string.Empty;
}

public sealed record ManagerDto
{
    public Guid Id { get; init; }
    public string FullName { get; init; } = string.Empty;
    public string Email { get; init; } = string.Empty;
    public string PhoneNumber { get; init; } = string.Empty;
    public string Role { get; init; } = "MANAGER";
    public bool IsActive { get; init; }
    public IReadOnlyList<BuildingSummaryDto> AssignedBuildings { get; init; } = Array.Empty<BuildingSummaryDto>();
}

public sealed record ManagerListResponseDto
{
    public IReadOnlyList<ManagerDto> Managers { get; init; } = Array.Empty<ManagerDto>();
    public IReadOnlyList<BuildingSummaryDto> AvailableBuildings { get; init; } = Array.Empty<BuildingSummaryDto>();
}

public sealed record CreateManagerRequestDto
{
    public string FullName { get; init; } = string.Empty;
    public string Email { get; init; } = string.Empty;
    public string PhoneNumber { get; init; } = string.Empty;
    public string InitialPassword { get; init; } = string.Empty;
    public IReadOnlyList<Guid> BuildingIds { get; init; } = Array.Empty<Guid>();
}

public sealed record UpdateManagerRequestDto
{
    public string FullName { get; init; } = string.Empty;
    public string PhoneNumber { get; init; } = string.Empty;
    public bool IsActive { get; init; } = true;
    public IReadOnlyList<Guid> BuildingIds { get; init; } = Array.Empty<Guid>();
}

public sealed record UpdateManagerBuildingsRequestDto
{
    public IReadOnlyList<Guid> BuildingIds { get; init; } = Array.Empty<Guid>();
}

public sealed record ProvisionTenantAccountRequestDto
{
    public Guid TenantId { get; init; }
    public string Email { get; init; } = string.Empty;
}

public sealed record ProvisionTenantAccountResponseDto
{
    public Guid UserId { get; init; }
    public Guid TenantId { get; init; }
    public string Email { get; init; } = string.Empty;
    public bool ActivationEmailSent { get; init; }
}

public sealed record UserProfileDto
{
    public Guid Id { get; init; }
    public string Email { get; init; } = string.Empty;
    public string FullName { get; init; } = string.Empty;
    public string PhoneNumber { get; init; } = string.Empty;
    public string Role { get; init; } = string.Empty;
    public DateTimeOffset UpdatedAt { get; init; }
}

public sealed record UpdateProfileRequestDto
{
    public string FullName { get; init; } = string.Empty;
    public string PhoneNumber { get; init; } = string.Empty;
}

public sealed record ChangePasswordRequestDto
{
    public string CurrentPassword { get; init; } = string.Empty;
    public string NewPassword { get; init; } = string.Empty;
    public string ConfirmPassword { get; init; } = string.Empty;
}
