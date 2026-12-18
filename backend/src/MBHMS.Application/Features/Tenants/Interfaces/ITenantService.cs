using MBHMS.Application.Common.Models;
using MBHMS.Application.Features.Tenants.DTOs;

namespace MBHMS.Application.Features.Tenants.Interfaces;

public interface ITenantService
{
    Task<PagedResponse<TenantListItemDto>> GetTenantsAsync(
        TenantListQueryDto query,
        CancellationToken cancellationToken = default);

    Task<TenantDetailDto> GetTenantByIdAsync(
        Guid id,
        CancellationToken cancellationToken = default);

    Task<TenantDetailDto> CreateTenantAsync(
        CreateTenantRequestDto request,
        CancellationToken cancellationToken = default);

    Task<TenantDetailDto> UpdateTenantAsync(
        Guid id,
        UpdateTenantRequestDto request,
        CancellationToken cancellationToken = default);

    Task<TenantIdCardStatusDto> UploadIdCardAsync(
        Guid id,
        TenantIdCardUploadItem? frontImage,
        TenantIdCardUploadItem? backImage,
        CancellationToken cancellationToken = default);

    Task<TenantIdCardSignedUrlDto> GetIdCardSignedUrlsAsync(
        Guid id,
        CancellationToken cancellationToken = default);
}
