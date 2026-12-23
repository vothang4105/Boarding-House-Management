using MBHMS.Application.Common.Models;
using MBHMS.Application.Features.Tickets.DTOs;
using MBHMS.Application.Features.Tickets.Interfaces;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace MBHMS.WebApi.Controllers;

[Authorize]
[Route("api/tickets")]
public class TicketsController : BaseApiController
{
    private readonly ITicketService _ticketService;

    public TicketsController(ITicketService ticketService)
    {
        _ticketService = ticketService;
    }

    /// <summary>
    /// Lấy danh sách phiếu sự cố theo phạm vi vai trò (OWNER toàn hệ thống, MANAGER theo dãy BR-14, TENANT chỉ phiếu của mình — FR-30, FR-32).
    /// </summary>
    [HttpGet]
    [ProducesResponseType(typeof(ApiResponse<PagedResponse<TicketSummaryDto>>), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ApiResponse), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ApiResponse), StatusCodes.Status403Forbidden)]
    public async Task<IActionResult> GetTickets(
        [FromQuery] Guid? buildingId,
        [FromQuery] string? status,
        [FromQuery] string? severity,
        [FromQuery] string? search,
        [FromQuery] int page = 1,
        [FromQuery] int pageSize = 20,
        CancellationToken cancellationToken = default)
    {
        var result = await _ticketService.GetTicketsAsync(
            new TicketListQueryDto
            {
                BuildingId = buildingId,
                Status = status,
                Severity = severity,
                Search = search,
                Page = page,
                PageSize = pageSize
            },
            cancellationToken);

        return Ok(ApiResponse<PagedResponse<TicketSummaryDto>>.SuccessResult(
            result,
            "Lấy danh sách phiếu sự cố thành công."));
    }

    /// <summary>
    /// Lấy chi tiết phiếu sự cố kèm Signed URL 15 phút cho các ảnh hiện trường (FR-30, NFR-06, NOTE-06, BR-14).
    /// </summary>
    [HttpGet("{id:guid}")]
    [ProducesResponseType(typeof(ApiResponse<TicketDetailDto>), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ApiResponse), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ApiResponse), StatusCodes.Status404NotFound)]
    public async Task<IActionResult> GetTicketById(Guid id, CancellationToken cancellationToken = default)
    {
        var ticket = await _ticketService.GetTicketByIdAsync(id, cancellationToken);
        return Ok(ApiResponse<TicketDetailDto>.SuccessResult(
            ticket,
            "Lấy chi tiết phiếu sự cố thành công."));
    }

    /// <summary>
    /// Khách thuê gửi báo cáo sự cố mới kèm tối đa 3 ảnh hiện trường (JPG/PNG/WEBP <= 5MB — FR-30, NOTE-06).
    /// </summary>
    [HttpPost]
    [Authorize(Policy = "TenantOnly")]
    [RequestSizeLimit(18_000_000)]
    [Consumes("multipart/form-data")]
    [ProducesResponseType(typeof(ApiResponse<TicketDetailDto>), StatusCodes.Status201Created)]
    [ProducesResponseType(typeof(ApiResponse), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ApiResponse), StatusCodes.Status403Forbidden)]
    public async Task<IActionResult> CreateTicket(
        [FromForm] string title,
        [FromForm] string description,
        [FromForm] string? severity,
        [FromForm] List<IFormFile>? images,
        CancellationToken cancellationToken = default)
    {
        var openStreams = new List<Stream>();
        try
        {
            var uploadItems = new List<TicketImageUploadItem>();
            if (images is { Count: > 0 })
            {
                foreach (var file in images)
                {
                    var stream = file.OpenReadStream();
                    openStreams.Add(stream);
                    uploadItems.Add(new TicketImageUploadItem
                    {
                        FileName = file.FileName,
                        ContentType = file.ContentType,
                        Length = file.Length,
                        Content = stream
                    });
                }
            }

            var created = await _ticketService.CreateTicketAsync(
                new CreateTicketRequestDto
                {
                    Title = title ?? string.Empty,
                    Description = description ?? string.Empty,
                    Severity = string.IsNullOrWhiteSpace(severity) ? "MEDIUM" : severity
                },
                uploadItems,
                cancellationToken);

            return StatusCode(
                StatusCodes.Status201Created,
                ApiResponse<TicketDetailDto>.SuccessResult(
                    created,
                    $"Đã gửi phiếu báo cáo sự cố {created.TicketCode} thành công."));
        }
        finally
        {
            foreach (var stream in openStreams)
            {
                await stream.DisposeAsync();
            }
        }
    }
}
