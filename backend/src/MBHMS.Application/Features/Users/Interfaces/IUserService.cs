using MBHMS.Application.Features.Users.DTOs;

namespace MBHMS.Application.Features.Users.Interfaces;

public interface IUserService
{
    Task<ManagerListResponseDto> GetManagersAsync(CancellationToken cancellationToken = default);
    Task<ManagerDto> CreateManagerAsync(Guid ownerUserId, CreateManagerRequestDto request, CancellationToken cancellationToken = default);
    Task<ManagerDto> UpdateManagerAsync(Guid ownerUserId, Guid managerId, UpdateManagerRequestDto request, CancellationToken cancellationToken = default);
    Task<ManagerDto> UpdateManagerBuildingsAsync(Guid ownerUserId, Guid managerId, UpdateManagerBuildingsRequestDto request, CancellationToken cancellationToken = default);
    Task<ProvisionTenantAccountResponseDto> ProvisionTenantAccountAsync(ProvisionTenantAccountRequestDto request, CancellationToken cancellationToken = default);
    Task<UserProfileDto> GetProfileAsync(Guid userId, CancellationToken cancellationToken = default);
    Task<UserProfileDto> UpdateProfileAsync(Guid userId, UpdateProfileRequestDto request, CancellationToken cancellationToken = default);
    Task ChangePasswordAsync(Guid userId, ChangePasswordRequestDto request, CancellationToken cancellationToken = default);
}
