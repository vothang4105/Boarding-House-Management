using MBHMS.Application.Common.Models;
using MBHMS.Application.Features.Tickets.DTOs;

namespace MBHMS.Application.Features.Tickets.Interfaces;

public interface ITicketService
{
    Task<TicketDetailDto> CreateTicketAsync(
        CreateTicketRequestDto request,
        IReadOnlyList<TicketImageUploadItem>? images = null,
        CancellationToken cancellationToken = default);

    Task<PagedResponse<TicketSummaryDto>> GetTicketsAsync(
        TicketListQueryDto query,
        CancellationToken cancellationToken = default);

    Task<TicketDetailDto> GetTicketByIdAsync(
        Guid ticketId,
        CancellationToken cancellationToken = default);

    Task<TicketDetailDto> UpdateTicketStatusAsync(
        Guid ticketId,
        UpdateTicketStatusRequestDto request,
        CancellationToken cancellationToken = default);

    Task<TicketCommentDto> AddCommentAsync(
        Guid ticketId,
        CreateTicketCommentRequestDto request,
        CancellationToken cancellationToken = default);

    Task<TicketDetailDto> RateTicketAsync(
        Guid ticketId,
        RateTicketRequestDto request,
        CancellationToken cancellationToken = default);
}
