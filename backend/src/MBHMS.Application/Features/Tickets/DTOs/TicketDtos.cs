namespace MBHMS.Application.Features.Tickets.DTOs;

public class CreateTicketRequestDto
{
    public string Title { get; set; } = string.Empty;
    public string Description { get; set; } = string.Empty;
    public string Severity { get; set; } = "MEDIUM";
}

public class UpdateTicketStatusRequestDto
{
    public string Status { get; set; } = string.Empty;
}

public class CreateTicketCommentRequestDto
{
    public string Content { get; set; } = string.Empty;
}

public class RateTicketRequestDto
{
    public short Rating { get; set; }
    public string? RatingComment { get; set; }
}

public class TicketImageUploadItem
{
    public string FileName { get; set; } = string.Empty;
    public string ContentType { get; set; } = string.Empty;
    public long Length { get; set; }
    public Stream Content { get; set; } = Stream.Null;
}

public class TicketListQueryDto
{
    public Guid? BuildingId { get; set; }
    public string? Status { get; set; }
    public string? Severity { get; set; }
    public string? Search { get; set; }
    public int Page { get; set; } = 1;
    public int PageSize { get; set; } = 20;
}

public class TicketImageDto
{
    public int Index { get; set; }
    public string SignedUrl { get; set; } = string.Empty;
    public int ExpiresInSeconds { get; set; }
}

public class TicketCommentDto
{
    public Guid Id { get; set; }
    public Guid UserId { get; set; }
    public string AuthorName { get; set; } = string.Empty;
    public string AuthorRole { get; set; } = string.Empty;
    public string Content { get; set; } = string.Empty;
    public DateTimeOffset CreatedAt { get; set; }
}

public class TicketSummaryDto
{
    public Guid Id { get; set; }
    public string TicketCode { get; set; } = string.Empty;
    public Guid RoomId { get; set; }
    public string RoomNumber { get; set; } = string.Empty;
    public Guid BuildingId { get; set; }
    public string BuildingName { get; set; } = string.Empty;
    public Guid TenantId { get; set; }
    public string TenantName { get; set; } = string.Empty;
    public string TenantPhone { get; set; } = string.Empty;
    public string Title { get; set; } = string.Empty;
    public string Severity { get; set; } = string.Empty;
    public string SeverityLabel { get; set; } = string.Empty;
    public string Status { get; set; } = string.Empty;
    public string StatusLabel { get; set; } = string.Empty;
    public int ImageCount { get; set; }
    public int CommentCount { get; set; }
    public short? Rating { get; set; }
    public DateTimeOffset CreatedAt { get; set; }
    public DateTimeOffset UpdatedAt { get; set; }
    public DateTimeOffset? ResolvedAt { get; set; }
}

public class TicketDetailDto
{
    public Guid Id { get; set; }
    public string TicketCode { get; set; } = string.Empty;
    public Guid RoomId { get; set; }
    public string RoomNumber { get; set; } = string.Empty;
    public Guid BuildingId { get; set; }
    public string BuildingName { get; set; } = string.Empty;
    public Guid TenantId { get; set; }
    public string TenantName { get; set; } = string.Empty;
    public string TenantPhone { get; set; } = string.Empty;
    public string Title { get; set; } = string.Empty;
    public string Description { get; set; } = string.Empty;
    public string Severity { get; set; } = string.Empty;
    public string SeverityLabel { get; set; } = string.Empty;
    public string Status { get; set; } = string.Empty;
    public string StatusLabel { get; set; } = string.Empty;
    public IReadOnlyList<TicketImageDto> Images { get; set; } = Array.Empty<TicketImageDto>();
    public short? Rating { get; set; }
    public string? RatingComment { get; set; }
    public DateTimeOffset? ResolvedAt { get; set; }
    public DateTimeOffset CreatedAt { get; set; }
    public DateTimeOffset UpdatedAt { get; set; }
    public IReadOnlyList<TicketCommentDto> Comments { get; set; } = Array.Empty<TicketCommentDto>();
}
