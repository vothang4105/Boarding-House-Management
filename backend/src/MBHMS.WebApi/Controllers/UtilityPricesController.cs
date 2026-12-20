using MBHMS.Application.Common.Models;
using MBHMS.Application.Features.ElectricityReadings.DTOs;
using MBHMS.Application.Features.ElectricityReadings.Interfaces;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace MBHMS.WebApi.Controllers;

[Authorize]
[Route("api/utility-prices")]
public class UtilityPricesController : BaseApiController
{
    private readonly IUtilityPriceService _utilityPriceService;

    public UtilityPricesController(IUtilityPriceService utilityPriceService)
    {
        _utilityPriceService = utilityPriceService;
    }

    /// <summary>
    /// Lấy bảng đơn giá dịch vụ hiện hành (Điện, Nước, Internet, Rác, Giữ xe) áp dụng cho các kỳ mới (BR-01..BR-05, NOTE-07).
    /// </summary>
    [HttpGet]
    [ProducesResponseType(typeof(ApiResponse<UtilityPricesDto>), StatusCodes.Status200OK)]
    public async Task<IActionResult> GetCurrentPrices(CancellationToken cancellationToken = default)
    {
        var prices = await _utilityPriceService.GetCurrentPricesAsync(cancellationToken);
        return Ok(ApiResponse<UtilityPricesDto>.SuccessResult(
            prices,
            "Lấy bảng đơn giá dịch vụ hiện hành thành công."));
    }

    /// <summary>
    /// Chủ nhà (OWNER) điều chỉnh đơn giá Điện, Nước, Internet, Rác, Giữ xe cho các kỳ mới (không ảnh hưởng hóa đơn lịch sử đã chốt).
    /// </summary>
    [HttpPut]
    [Authorize(Policy = "OwnerOnly")]
    [ProducesResponseType(typeof(ApiResponse<UtilityPricesDto>), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ApiResponse), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ApiResponse), StatusCodes.Status403Forbidden)]
    public async Task<IActionResult> UpdatePrices(
        [FromBody] UpdateUtilityPricesRequestDto request,
        CancellationToken cancellationToken = default)
    {
        var updated = await _utilityPriceService.UpdatePricesAsync(request, cancellationToken);
        return Ok(ApiResponse<UtilityPricesDto>.SuccessResult(
            updated,
            "Cập nhật đơn giá dịch vụ thành công."));
    }
}
