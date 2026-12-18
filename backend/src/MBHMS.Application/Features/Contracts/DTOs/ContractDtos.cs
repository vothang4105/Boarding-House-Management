namespace MBHMS.Application.Features.Contracts.DTOs;

public class ContractListQueryDto
{
    public Guid? BuildingId { get; set; }
    public Guid? RoomId { get; set; }
    public string? Status { get; set; }
    public string? Search { get; set; }
    public int Page { get; set; } = 1;
    public int PageSize { get; set; } = 20;
}

public class ContractRoomSummaryDto
{
    public Guid Id { get; set; }
    public string RoomNumber { get; set; } = string.Empty;
    public Guid BuildingId { get; set; }
    public string BuildingName { get; set; } = string.Empty;
    public string RoomType { get; set; } = string.Empty;
    public string RoomTypeLabel { get; set; } = string.Empty;
    public int MaxOccupants { get; set; }
    public string RoomStatus { get; set; } = string.Empty;
}

public class ContractTenantSummaryDto
{
    public Guid Id { get; set; }
    public string FullName { get; set; } = string.Empty;
    public string PhoneNumber { get; set; } = string.Empty;
    public string IdentityNumber { get; set; } = string.Empty;
    public string? Email { get; set; }
}

public class ContractMemberDto
{
    public Guid Id { get; set; }
    public Guid? TenantId { get; set; }
    public string FullName { get; set; } = string.Empty;
    public string? IdentityNumber { get; set; }
    public string? PhoneNumber { get; set; }
    public string? Relationship { get; set; }
    public DateOnly JoinedAt { get; set; }
}

public class ContractListItemDto
{
    public Guid Id { get; set; }
    public string ContractCode { get; set; } = string.Empty;
    public string Status { get; set; } = string.Empty;
    public string StatusLabel { get; set; } = string.Empty;
    public Guid RoomId { get; set; }
    public string RoomNumber { get; set; } = string.Empty;
    public Guid BuildingId { get; set; }
    public string BuildingName { get; set; } = string.Empty;
    public Guid RepresentativeTenantId { get; set; }
    public string RepresentativeName { get; set; } = string.Empty;
    public string RepresentativePhone { get; set; } = string.Empty;
    public int CurrentOccupants { get; set; }
    public int MaxOccupants { get; set; }
    public DateOnly StartDate { get; set; }
    public DateOnly EndDate { get; set; }
    public decimal MonthlyRent { get; set; }
    public decimal DepositAmount { get; set; }
    public int VehicleCount { get; set; }
    public bool HasSignedPdf { get; set; }
    public DateTimeOffset CreatedAt { get; set; }
}

public class ContractDetailDto
{
    public Guid Id { get; set; }
    public string ContractCode { get; set; } = string.Empty;
    public string Status { get; set; } = string.Empty;
    public string StatusLabel { get; set; } = string.Empty;
    public ContractRoomSummaryDto Room { get; set; } = new();
    public ContractTenantSummaryDto RepresentativeTenant { get; set; } = new();
    public int CurrentOccupants { get; set; }
    public int MaxOccupants { get; set; }
    public DateOnly StartDate { get; set; }
    public DateOnly EndDate { get; set; }
    public DateOnly? ActualEndDate { get; set; }
    public decimal MonthlyRent { get; set; }
    public decimal DepositAmount { get; set; }
    public int VehicleCount { get; set; }
    public bool HasSignedPdf { get; set; }
    public Guid? PreviousContractId { get; set; }
    public string? PreviousContractCode { get; set; }
    public Guid? RenewedContractId { get; set; }
    public string? RenewedContractCode { get; set; }
    public string? TerminationReason { get; set; }
    public decimal? RefundedDepositAmount { get; set; }
    public IReadOnlyList<ContractMemberDto> Members { get; set; } = Array.Empty<ContractMemberDto>();
    public DateTimeOffset CreatedAt { get; set; }
    public DateTimeOffset UpdatedAt { get; set; }
}

public class CreateContractMemberInputDto
{
    public Guid? TenantId { get; set; }
    public string FullName { get; set; } = string.Empty;
    public string? IdentityNumber { get; set; }
    public string? PhoneNumber { get; set; }
    public string? Relationship { get; set; }
    public DateOnly? JoinedAt { get; set; }
}

public class CreateContractRequestDto
{
    public Guid RoomId { get; set; }
    public Guid RepresentativeTenantId { get; set; }
    public DateOnly StartDate { get; set; }
    public DateOnly EndDate { get; set; }
    public decimal MonthlyRent { get; set; }
    public decimal DepositAmount { get; set; }
    public int VehicleCount { get; set; }
    public bool ActivateImmediately { get; set; } = true;
    public List<CreateContractMemberInputDto> Members { get; set; } = new();
}

public class ContractPdfUploadItem
{
    public string FileName { get; set; } = string.Empty;
    public string ContentType { get; set; } = string.Empty;
    public long Length { get; set; }
    public Stream Content { get; set; } = Stream.Null;
}

public class ContractPdfStatusDto
{
    public Guid ContractId { get; set; }
    public string ContractCode { get; set; } = string.Empty;
    public bool HasSignedPdf { get; set; }
}

public class ContractPdfSignedUrlDto
{
    public Guid ContractId { get; set; }
    public string ContractCode { get; set; } = string.Empty;
    public string SignedPdfUrl { get; set; } = string.Empty;
    public int ExpiresInSeconds { get; set; }
}

public class RenewContractRequestDto
{
    public DateOnly NewStartDate { get; set; }
    public DateOnly NewEndDate { get; set; }
    public decimal NewMonthlyRent { get; set; }
    public decimal NewDepositAmount { get; set; }
    public int VehicleCount { get; set; }
    public bool CopyMembers { get; set; } = true;
}

public class TerminateContractRequestDto
{
    public DateOnly NoticeDate { get; set; }
    public DateOnly ActualEndDate { get; set; }
    public string TerminationReason { get; set; } = string.Empty;
    public string NextRoomStatus { get; set; } = "EMPTY";
}

public class TerminateContractResponseDto
{
    public Guid ContractId { get; set; }
    public string ContractCode { get; set; } = string.Empty;
    public string Status { get; set; } = "TERMINATED";
    public int NoticeDays { get; set; }
    public decimal DepositAmount { get; set; }
    public bool PenaltyApplied { get; set; }
    public decimal PenaltyRate { get; set; }
    public decimal ForfeitedAmount { get; set; }
    public decimal RefundedDepositAmount { get; set; }
    public DateOnly ActualEndDate { get; set; }
    public string RoomNewStatus { get; set; } = string.Empty;
}

public class ExpiringContractSummaryDto
{
    public Guid ContractId { get; set; }
    public string ContractCode { get; set; } = string.Empty;
    public Guid RoomId { get; set; }
    public string RoomNumber { get; set; } = string.Empty;
    public Guid BuildingId { get; set; }
    public string BuildingName { get; set; } = string.Empty;
    public string RepresentativeName { get; set; } = string.Empty;
    public string RepresentativePhone { get; set; } = string.Empty;
    public DateOnly EndDate { get; set; }
    public int DaysRemaining { get; set; }
    public decimal MonthlyRent { get; set; }
}

public class ContractExpiryReminderRunResultDto
{
    public int ScannedContracts { get; set; }
    public int NotificationsCreated { get; set; }
    public int EmailsSent { get; set; }
    public int SkippedDuplicates { get; set; }
    public DateTimeOffset ProcessedAt { get; set; }
    public IReadOnlyList<ExpiringContractSummaryDto> ExpiringContracts { get; set; } = Array.Empty<ExpiringContractSummaryDto>();
}
