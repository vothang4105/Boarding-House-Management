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
        [FromForm] CreateTicketFormRequest request,
        CancellationToken cancellationToken = default)
    {
        var title = request.Title;
        var description = request.Description;
        var severity = request.Severity;
        var images = request.Images;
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

    /// <summary>
    /// Cập nhật trạng thái xử lý phiếu sự cố theo vòng đời 4 trạng thái (FR-31, UC-09, BR-14).
    /// </summary>
    [HttpPatch("{id:guid}/status")]
    [ProducesResponseType(typeof(ApiResponse<TicketDetailDto>), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ApiResponse), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ApiResponse), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ApiResponse), StatusCodes.Status404NotFound)]
    public async Task<IActionResult> UpdateStatus(
        Guid id,
        [FromBody] UpdateTicketStatusRequestDto request,
        CancellationToken cancellationToken = default)
    {
        var updated = await _ticketService.UpdateTicketStatusAsync(id, request, cancellationToken);
        return Ok(ApiResponse<TicketDetailDto>.SuccessResult(
            updated,
            $"Đã cập nhật phiếu {updated.TicketCode} sang trạng thái {updated.StatusLabel}."));
    }

    /// <summary>
    /// Đăng bình luận trao đổi tiến độ xử lý sự cố (FR-33, BR-14).
    /// </summary>
    [HttpPost("{id:guid}/comments")]
    [ProducesResponseType(typeof(ApiResponse<TicketCommentDto>), StatusCodes.Status201Created)]
    [ProducesResponseType(typeof(ApiResponse), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ApiResponse), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ApiResponse), StatusCodes.Status404NotFound)]
    public async Task<IActionResult> AddComment(
        Guid id,
        [FromBody] CreateTicketCommentRequestDto request,
        CancellationToken cancellationToken = default)
    {
        var comment = await _ticketService.AddCommentAsync(id, request, cancellationToken);
        return StatusCode(
            StatusCodes.Status201Created,
            ApiResponse<TicketCommentDto>.SuccessResult(
                comment,
                "Đã gửi bình luận thành công."));
    }

    /// <summary>
    /// Khách thuê đánh giá chất lượng xử lý từ 1 đến 5 sao sau khi phiếu đã đóng (FR-34).
    /// </summary>
    [HttpPost("{id:guid}/rating")]
    [Authorize(Policy = "TenantOnly")]
    [ProducesResponseType(typeof(ApiResponse<TicketDetailDto>), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ApiResponse), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ApiResponse), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ApiResponse), StatusCodes.Status404NotFound)]
    public async Task<IActionResult> RateTicket(
        Guid id,
        [FromBody] RateTicketRequestDto request,
        CancellationToken cancellationToken = default)
    {
        var rated = await _ticketService.RateTicketAsync(id, request, cancellationToken);
        return Ok(ApiResponse<TicketDetailDto>.SuccessResult(
            rated,
            $"Cảm ơn bạn đã đánh giá {rated.Rating}/5 sao cho phiếu {rated.TicketCode}."));
    }
}

public sealed class CreateTicketFormRequest
{
    public string Title { get; set; } = string.Empty;
    public string Description { get; set; } = string.Empty;
    public string? Severity { get; set; }
    public List<IFormFile>? Images { get; set; }
}
