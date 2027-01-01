using MBHMS.Application.Common.Models;
using MBHMS.Application.Features.Tenants.DTOs;
using MBHMS.Application.Features.Tenants.Interfaces;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace MBHMS.WebApi.Controllers;

[Authorize(Policy = "OwnerOrManager")]
public class TenantsController : BaseApiController
{
    private readonly ITenantService _tenantService;

    public TenantsController(ITenantService tenantService)
    {
        _tenantService = tenantService;
    }

    /// <summary>
    /// Lấy danh sách hồ sơ khách thuê có tìm kiếm, lọc và phân trang (FR-07, BR-14).
    /// </summary>
    [HttpGet]
    [ProducesResponseType(typeof(ApiResponse<PagedResponse<TenantListItemDto>>), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ApiResponse), StatusCodes.Status403Forbidden)]
    public async Task<IActionResult> GetTenants(
        [FromQuery] string? search,
        [FromQuery] Guid? buildingId,
        [FromQuery] bool? hasUserAccount,
        [FromQuery] int page = 1,
        [FromQuery] int pageSize = 20,
        CancellationToken cancellationToken = default)
    {
        var result = await _tenantService.GetTenantsAsync(
            new TenantListQueryDto
            {
                Search = search,
                BuildingId = buildingId,
                HasUserAccount = hasUserAccount,
                Page = page,
                PageSize = pageSize
            },
            cancellationToken);

        return Ok(ApiResponse<PagedResponse<TenantListItemDto>>.SuccessResult(
            result,
            "Lấy danh sách khách thuê thành công."));
    }

    /// <summary>
    /// Lấy chi tiết hồ sơ khách thuê kèm tóm tắt hợp đồng (FR-07, BR-14).
    /// </summary>
    [HttpGet("{id:guid}")]
    [ProducesResponseType(typeof(ApiResponse<TenantDetailDto>), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ApiResponse), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ApiResponse), StatusCodes.Status404NotFound)]
    public async Task<IActionResult> GetTenantById(Guid id, CancellationToken cancellationToken)
    {
        var detail = await _tenantService.GetTenantByIdAsync(id, cancellationToken);
        return Ok(ApiResponse<TenantDetailDto>.SuccessResult(detail, "Lấy chi tiết hồ sơ khách thuê thành công."));
    }

    /// <summary>
    /// Tạo mới hồ sơ khách thuê kiểm tra CCCD 12 số duy nhất toàn hệ thống (FR-07, BR-13).
    /// </summary>
    [HttpPost]
    [ProducesResponseType(typeof(ApiResponse<TenantDetailDto>), StatusCodes.Status201Created)]
    [ProducesResponseType(typeof(ApiResponse), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ApiResponse), StatusCodes.Status409Conflict)]
    public async Task<IActionResult> CreateTenant(
        [FromBody] CreateTenantRequestDto request,
        CancellationToken cancellationToken)
    {
        var created = await _tenantService.CreateTenantAsync(request, cancellationToken);
        return CreatedAtAction(
            nameof(GetTenantById),
            new { id = created.Id },
            ApiResponse<TenantDetailDto>.SuccessResult(created, "Tạo hồ sơ khách thuê thành công."));
    }

    /// <summary>
    /// Cập nhật thông tin hồ sơ khách thuê (FR-07, BR-13, BR-14).
    /// </summary>
    [HttpPut("{id:guid}")]
    [ProducesResponseType(typeof(ApiResponse<TenantDetailDto>), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ApiResponse), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ApiResponse), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ApiResponse), StatusCodes.Status404NotFound)]
    [ProducesResponseType(typeof(ApiResponse), StatusCodes.Status409Conflict)]
    public async Task<IActionResult> UpdateTenant(
        Guid id,
        [FromBody] UpdateTenantRequestDto request,
        CancellationToken cancellationToken)
    {
        var updated = await _tenantService.UpdateTenantAsync(id, request, cancellationToken);
        return Ok(ApiResponse<TenantDetailDto>.SuccessResult(updated, "Cập nhật hồ sơ khách thuê thành công."));
    }

    /// <summary>
    /// Tải ảnh CCCD mặt trước / mặt sau lên Private Bucket private-documents (FR-07, NFR-06).
    /// </summary>
    [HttpPost("{id:guid}/id-card")]
    [RequestSizeLimit(12_000_000)]
    [Consumes("multipart/form-data")]
    [ProducesResponseType(typeof(ApiResponse<TenantIdCardStatusDto>), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ApiResponse), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ApiResponse), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ApiResponse), StatusCodes.Status404NotFound)]
    public async Task<IActionResult> UploadIdCard(
        Guid id,
        [FromForm] UploadTenantIdCardFormRequest request,
        CancellationToken cancellationToken)
    {
        var frontImage = request.FrontImage;
        var backImage = request.BackImage;
        await using var frontStream = frontImage?.OpenReadStream();
        await using var backStream = backImage?.OpenReadStream();

        var frontItem = frontImage is not null && frontStream is not null
            ? new TenantIdCardUploadItem
            {
                FileName = frontImage.FileName,
                ContentType = frontImage.ContentType,
                Length = frontImage.Length,
                Content = frontStream
            }
            : null;

        var backItem = backImage is not null && backStream is not null
            ? new TenantIdCardUploadItem
            {
                FileName = backImage.FileName,
                ContentType = backImage.ContentType,
                Length = backImage.Length,
                Content = backStream
            }
            : null;

        var status = await _tenantService.UploadIdCardAsync(id, frontItem, backItem, cancellationToken);
        return Ok(ApiResponse<TenantIdCardStatusDto>.SuccessResult(status, "Tải lên ảnh CCCD thành công."));
    }

    /// <summary>
    /// Lấy Signed URL thời hạn ngắn (15 phút) để xem ảnh CCCD trực tiếp trên màn hình (FR-07, NFR-06, NOTE-06).
    /// </summary>
    [HttpGet("{id:guid}/id-card-url")]
    [ProducesResponseType(typeof(ApiResponse<TenantIdCardSignedUrlDto>), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ApiResponse), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ApiResponse), StatusCodes.Status404NotFound)]
    public async Task<IActionResult> GetIdCardUrls(Guid id, CancellationToken cancellationToken)
    {
        var urls = await _tenantService.GetIdCardSignedUrlsAsync(id, cancellationToken);
        return Ok(ApiResponse<TenantIdCardSignedUrlDto>.SuccessResult(
            urls,
            "Tạo liên kết bảo mật xem ảnh CCCD thành công."));
    }
}

public sealed class UploadTenantIdCardFormRequest
{
    public IFormFile? FrontImage { get; set; }
    public IFormFile? BackImage { get; set; }
}
