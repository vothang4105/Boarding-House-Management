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
}
