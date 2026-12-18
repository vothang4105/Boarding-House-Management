namespace MBHMS.Application.Features.Tenants.DTOs;

public class TenantListQueryDto
{
    public string? Search { get; set; }
    public Guid? BuildingId { get; set; }
    public bool? HasUserAccount { get; set; }
    public int Page { get; set; } = 1;
    public int PageSize { get; set; } = 20;
}

public class TenantContractSummaryDto
{
    public Guid ContractId { get; set; }
    public string ContractCode { get; set; } = string.Empty;
    public Guid RoomId { get; set; }
    public string RoomNumber { get; set; } = string.Empty;
    public Guid BuildingId { get; set; }
    public string BuildingName { get; set; } = string.Empty;
    public string Status { get; set; } = string.Empty;
    public string StatusLabel { get; set; } = string.Empty;
    public DateOnly StartDate { get; set; }
    public DateOnly EndDate { get; set; }
    public bool IsRepresentative { get; set; }
}

public class TenantListItemDto
{
    public Guid Id { get; set; }
    public string FullName { get; set; } = string.Empty;
    public string IdentityNumber { get; set; } = string.Empty;
    public string PhoneNumber { get; set; } = string.Empty;
    public string? Email { get; set; }
    public DateOnly? DateOfBirth { get; set; }
    public string? PermanentAddress { get; set; }
    public bool HasIdCardFront { get; set; }
    public bool HasIdCardBack { get; set; }
    public bool HasUserAccount { get; set; }
    public bool IsUserActive { get; set; }
    public Guid? UserId { get; set; }
    public string? ActiveRoomNumber { get; set; }
    public string? ActiveBuildingName { get; set; }
    public string? ActiveContractCode { get; set; }
    public DateTimeOffset CreatedAt { get; set; }
}

public class TenantDetailDto : TenantListItemDto
{
    public DateTimeOffset UpdatedAt { get; set; }
    public IReadOnlyList<TenantContractSummaryDto> Contracts { get; set; } = Array.Empty<TenantContractSummaryDto>();
}

public class CreateTenantRequestDto
{
    public string FullName { get; set; } = string.Empty;
    public string IdentityNumber { get; set; } = string.Empty;
    public string PhoneNumber { get; set; } = string.Empty;
    public string? Email { get; set; }
    public DateOnly? DateOfBirth { get; set; }
    public string? PermanentAddress { get; set; }
}

public class UpdateTenantRequestDto
{
    public string FullName { get; set; } = string.Empty;
    public string IdentityNumber { get; set; } = string.Empty;
    public string PhoneNumber { get; set; } = string.Empty;
    public string? Email { get; set; }
    public DateOnly? DateOfBirth { get; set; }
    public string? PermanentAddress { get; set; }
}

public class TenantIdCardUploadItem
{
    public string FileName { get; set; } = string.Empty;
    public string ContentType { get; set; } = string.Empty;
    public long Length { get; set; }
    public Stream Content { get; set; } = Stream.Null;
}

public class TenantIdCardStatusDto
{
    public Guid TenantId { get; set; }
    public bool HasIdCardFront { get; set; }
    public bool HasIdCardBack { get; set; }
}

public class TenantIdCardSignedUrlDto
{
    public Guid TenantId { get; set; }
    public string? FrontSignedUrl { get; set; }
    public string? BackSignedUrl { get; set; }
    public int ExpiresInSeconds { get; set; }
}
