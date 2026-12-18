using MBHMS.Application.Common.Models;
using MBHMS.Application.Features.Contracts.DTOs;
using MBHMS.Application.Features.Contracts.Interfaces;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace MBHMS.WebApi.Controllers;

[Authorize(Policy = "OwnerOrManager")]
public class ContractsController : BaseApiController
{
    private readonly IContractService _contractService;

    public ContractsController(IContractService contractService)
    {
        _contractService = contractService;
    }

    /// <summary>
    /// Lấy danh sách hợp đồng thuê phòng có lọc và phân trang (FR-08, BR-14).
    /// </summary>
    [HttpGet]
    [ProducesResponseType(typeof(ApiResponse<PagedResponse<ContractListItemDto>>), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ApiResponse), StatusCodes.Status403Forbidden)]
    public async Task<IActionResult> GetContracts(
        [FromQuery] Guid? buildingId,
        [FromQuery] Guid? roomId,
        [FromQuery] string? status,
        [FromQuery] string? search,
        [FromQuery] int page = 1,
        [FromQuery] int pageSize = 20,
        CancellationToken cancellationToken = default)
    {
        var result = await _contractService.GetContractsAsync(
            new ContractListQueryDto
            {
                BuildingId = buildingId,
                RoomId = roomId,
                Status = status,
                Search = search,
                Page = page,
                PageSize = pageSize
            },
            cancellationToken);

        return Ok(ApiResponse<PagedResponse<ContractListItemDto>>.SuccessResult(
            result,
            "Lấy danh sách hợp đồng thuê phòng thành công."));
    }

    /// <summary>
    /// Lấy chi tiết hợp đồng thuê phòng kèm danh sách thành viên ở cùng (FR-08, BR-14).
    /// </summary>
    [HttpGet("{id:guid}")]
    [ProducesResponseType(typeof(ApiResponse<ContractDetailDto>), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ApiResponse), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ApiResponse), StatusCodes.Status404NotFound)]
    public async Task<IActionResult> GetContractById(Guid id, CancellationToken cancellationToken)
    {
        var detail = await _contractService.GetContractByIdAsync(id, cancellationToken);
        return Ok(ApiResponse<ContractDetailDto>.SuccessResult(detail, "Lấy chi tiết hợp đồng thành công."));
    }

    /// <summary>
    /// Lập hợp đồng thuê phòng mới, kiểm tra sức chứa phòng và tự động chuyển trạng thái phòng Đang thuê (FR-08, FR-12, BR-10, BR-12).
    /// </summary>
    [HttpPost]
    [ProducesResponseType(typeof(ApiResponse<ContractDetailDto>), StatusCodes.Status201Created)]
    [ProducesResponseType(typeof(ApiResponse), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ApiResponse), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ApiResponse), StatusCodes.Status404NotFound)]
    [ProducesResponseType(typeof(ApiResponse), StatusCodes.Status409Conflict)]
    public async Task<IActionResult> CreateContract(
        [FromBody] CreateContractRequestDto request,
        CancellationToken cancellationToken)
    {
        var created = await _contractService.CreateContractAsync(request, cancellationToken);
        var message = created.Status == "ACTIVE"
            ? $"Lập và kích hoạt hợp đồng {created.ContractCode} thành công. Phòng {created.Room.RoomNumber} đã chuyển sang Đang thuê."
            : $"Đã lưu bản nháp hợp đồng {created.ContractCode} thành công.";

        return CreatedAtAction(
            nameof(GetContractById),
            new { id = created.Id },
            ApiResponse<ContractDetailDto>.SuccessResult(created, message));
    }

    /// <summary>
    /// Kích hoạt hợp đồng đang ở trạng thái Bản nháp và tự động chuyển phòng sang Đang thuê (FR-12).
    /// </summary>
    [HttpPost("{id:guid}/activate")]
    [ProducesResponseType(typeof(ApiResponse<ContractDetailDto>), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ApiResponse), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ApiResponse), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ApiResponse), StatusCodes.Status404NotFound)]
    [ProducesResponseType(typeof(ApiResponse), StatusCodes.Status409Conflict)]
    public async Task<IActionResult> ActivateContract(Guid id, CancellationToken cancellationToken)
    {
        var activated = await _contractService.ActivateContractAsync(id, cancellationToken);
        return Ok(ApiResponse<ContractDetailDto>.SuccessResult(
            activated,
            $"Đã kích hoạt hợp đồng {activated.ContractCode}. Phòng {activated.Room.RoomNumber} đã chuyển sang Đang thuê."));
    }
}
