using MBHMS.Application.Common.Models;

namespace MBHMS.Application.Features.Invoices.DTOs;

public sealed record GenerateMonthlyInvoicesRequestDto
{
    public string BillingMonth { get; init; } = string.Empty;
    public Guid? BuildingId { get; init; }
    public bool AllowPartial { get; init; }
}

public sealed record MissingElectricityRoomDto
{
    public Guid RoomId { get; init; }
    public string RoomNumber { get; init; } = string.Empty;
    public string BuildingName { get; init; } = string.Empty;
}

public sealed record GenerateMonthlyInvoicesResultDto
{
    public string BillingMonth { get; init; } = string.Empty;
    public int GeneratedCount { get; init; }
    public int SkippedExistingCount { get; init; }
    public IReadOnlyList<MissingElectricityRoomDto> MissingElectricityReadingRooms { get; init; } =
        Array.Empty<MissingElectricityRoomDto>();
    public long ExecutionTimeMs { get; init; }
}

public sealed record InvoiceListFilterDto
{
    public string? BillingMonth { get; init; }
    public Guid? BuildingId { get; init; }
    public string? Status { get; init; }
    public string? Search { get; init; }
    public int Page { get; init; } = 1;
    public int PageSize { get; init; } = 20;
}

public sealed record InvoiceKpiSummaryDto
{
    public int TotalInvoices { get; init; }
    public int DraftCount { get; init; }
    public int SentCount { get; init; }
    public int PaidCount { get; init; }
    public int OverdueCount { get; init; }
    public decimal TotalExpectedAmount { get; init; }
    public decimal TotalPaidAmount { get; init; }
    public decimal TotalUnpaidAmount { get; init; }
}

public sealed record InvoiceSummaryDto
{
    public Guid Id { get; init; }
    public string InvoiceCode { get; init; } = string.Empty;
    public Guid ContractId { get; init; }
    public string BillingMonth { get; init; } = string.Empty;
    public string Status { get; init; } = string.Empty;
    public DateOnly DueDate { get; init; }
    public int OverdueDays { get; init; }
    public Guid RoomId { get; init; }
    public string RoomNumber { get; init; } = string.Empty;
    public Guid BuildingId { get; init; }
    public string BuildingName { get; init; } = string.Empty;
    public string RepresentativeTenantName { get; init; } = string.Empty;
    public string RepresentativeTenantPhone { get; init; } = string.Empty;
    public decimal RoomPriceSnapshot { get; init; }
    public decimal TotalUtilitiesAmount { get; init; }
    public decimal ExtraFeesAmount { get; init; }
    public decimal TotalAmount { get; init; }
    public string? PaymentMethod { get; init; }
    public DateTimeOffset? PaidAt { get; init; }
    public DateTimeOffset CreatedAt { get; init; }
}

public sealed record InvoiceListResponseDto
{
    public PagedResponse<InvoiceSummaryDto> Invoices { get; init; } = new();
    public InvoiceKpiSummaryDto Summary { get; init; } = new();
}

public sealed record InvoiceRoomBriefDto
{
    public Guid Id { get; init; }
    public string RoomNumber { get; init; } = string.Empty;
    public Guid BuildingId { get; init; }
    public string BuildingName { get; init; } = string.Empty;
}

public sealed record InvoiceTenantBriefDto
{
    public Guid Id { get; init; }
    public string FullName { get; init; } = string.Empty;
    public string PhoneNumber { get; init; } = string.Empty;
}

public sealed record InvoiceLineItemsDto
{
    public decimal RoomPriceSnapshot { get; init; }
    public int? ElectricityOldIndex { get; init; }
    public int? ElectricityNewIndex { get; init; }
    public int ElectricityUsageKwh { get; init; }
    public decimal ElectricityPriceSnapshot { get; init; }
    public decimal ElectricityAmount { get; init; }
    public int WaterOccupantsCount { get; init; }
    public decimal WaterPriceSnapshot { get; init; }
    public decimal WaterAmount { get; init; }
    public int InternetOccupantsCount { get; init; }
    public decimal InternetPriceSnapshot { get; init; }
    public decimal InternetAmount { get; init; }
    public decimal WastePriceSnapshot { get; init; }
    public decimal WasteAmount { get; init; }
    public int VehicleCountSnapshot { get; init; }
    public decimal ParkingPriceSnapshot { get; init; }
    public decimal ParkingAmount { get; init; }
    public decimal ExtraFeesAmount { get; init; }
}

public sealed record InvoiceExtraFeeItemDto
{
    public Guid Id { get; init; }
    public string FeeName { get; init; } = string.Empty;
    public decimal Amount { get; init; }
    public string? Description { get; init; }
    public DateTimeOffset CreatedAt { get; init; }
}

public sealed record InvoicePaymentTransactionItemDto
{
    public Guid Id { get; init; }
    public string ExternalTransactionId { get; init; } = string.Empty;
    public decimal Amount { get; init; }
    public string PaymentMethod { get; init; } = string.Empty;
    public DateTimeOffset TransactionDate { get; init; }
    public DateTimeOffset CreatedAt { get; init; }
}

public sealed record InvoiceDetailDto
{
    public Guid Id { get; init; }
    public string InvoiceCode { get; init; } = string.Empty;
    public Guid ContractId { get; init; }
    public string BillingMonth { get; init; } = string.Empty;
    public string Status { get; init; } = string.Empty;
    public DateOnly DueDate { get; init; }
    public int OverdueDays { get; init; }
    public InvoiceRoomBriefDto Room { get; init; } = new();
    public InvoiceTenantBriefDto RepresentativeTenant { get; init; } = new();
    public InvoiceLineItemsDto LineItems { get; init; } = new();
    public IReadOnlyList<InvoiceExtraFeeItemDto> ExtraFees { get; init; } = Array.Empty<InvoiceExtraFeeItemDto>();
    public IReadOnlyList<InvoicePaymentTransactionItemDto> PaymentTransactions { get; init; } =
        Array.Empty<InvoicePaymentTransactionItemDto>();
    public decimal TotalAmount { get; init; }
    public string? PaymentMethod { get; init; }
    public DateTimeOffset? PaidAt { get; init; }
    public DateTimeOffset CreatedAt { get; init; }
}

public sealed record UpsertInvoiceExtraFeeRequestDto
{
    public string FeeName { get; init; } = string.Empty;
    public decimal Amount { get; init; }
    public string? Description { get; init; }
}

public sealed record InvoiceExtraFeesMutationResponseDto
{
    public Guid InvoiceId { get; init; }
    public string InvoiceCode { get; init; } = string.Empty;
    public decimal ExtraFeesAmount { get; init; }
    public decimal TotalAmount { get; init; }
    public IReadOnlyList<InvoiceExtraFeeItemDto> ExtraFees { get; init; } = Array.Empty<InvoiceExtraFeeItemDto>();
}

public sealed record SendInvoiceResponseDto
{
    public Guid InvoiceId { get; init; }
    public string InvoiceCode { get; init; } = string.Empty;
    public string Status { get; init; } = string.Empty;
    public bool NotificationCreated { get; init; }
    public bool EmailSent { get; init; }
    public string? RecipientEmail { get; init; }
    public string? EmailWarning { get; init; }
}

public sealed record SendInvoicesBatchRequestDto
{
    public string BillingMonth { get; init; } = string.Empty;
    public Guid? BuildingId { get; init; }
}

public sealed record SendInvoicesBatchResponseDto
{
    public string BillingMonth { get; init; } = string.Empty;
    public int SentCount { get; init; }
    public int NotificationsCreated { get; init; }
    public int EmailsSent { get; init; }
    public int EmailsFailedOrSkipped { get; init; }
    public IReadOnlyList<string> SentInvoiceCodes { get; init; } = Array.Empty<string>();
}

public sealed record InvoiceQrPaymentDto
{
    public Guid InvoiceId { get; init; }
    public string InvoiceCode { get; init; } = string.Empty;
    public string Status { get; init; } = string.Empty;
    public decimal TotalAmount { get; init; }
    public string BankCode { get; init; } = string.Empty;
    public string BankName { get; init; } = string.Empty;
    public string AccountNumber { get; init; } = string.Empty;
    public string AccountHolder { get; init; } = string.Empty;
    public string TransferContent { get; init; } = string.Empty;
    public string QrImageUrl { get; init; } = string.Empty;
    public DateTimeOffset? PaidAt { get; init; }
}

public sealed record MarkCashPaidRequestDto
{
    public string? Note { get; init; }
}

public sealed record MarkCashPaidResponseDto
{
    public Guid InvoiceId { get; init; }
    public string InvoiceCode { get; init; } = string.Empty;
    public string Status { get; init; } = string.Empty;
    public string PaymentMethod { get; init; } = string.Empty;
    public decimal TotalAmount { get; init; }
    public DateTimeOffset PaidAt { get; init; }
    public Guid TransactionId { get; init; }
    public string ExternalTransactionId { get; init; } = string.Empty;
    public bool NotificationCreated { get; init; }
    public bool EmailSent { get; init; }
    public string? EmailWarning { get; init; }
}

public sealed record OverdueInvoiceSummaryDto
{
    public Guid Id { get; init; }
    public string InvoiceCode { get; init; } = string.Empty;
    public string BillingMonth { get; init; } = string.Empty;
    public Guid RoomId { get; init; }
    public string RoomNumber { get; init; } = string.Empty;
    public Guid BuildingId { get; init; }
    public string BuildingName { get; init; } = string.Empty;
    public string RepresentativeTenantName { get; init; } = string.Empty;
    public string RepresentativeTenantPhone { get; init; } = string.Empty;
    public DateOnly DueDate { get; init; }
    public int OverdueDays { get; init; }
    public decimal TotalAmount { get; init; }
}

public sealed record ProcessOverdueInvoicesResultDto
{
    public int ScannedCount { get; init; }
    public int TransitionedToOverdueCount { get; init; }
    public int Overdue3DayRemindersSentCount { get; init; }
    public int NotificationsCreated { get; init; }
    public int EmailsSent { get; init; }
    public int EmailsFailedOrSkipped { get; init; }
    public DateTimeOffset ProcessedAt { get; init; }
    public IReadOnlyList<string> TransitionedInvoiceCodes { get; init; } = Array.Empty<string>();
    public IReadOnlyList<string> RemindedInvoiceCodes { get; init; } = Array.Empty<string>();
}

public sealed record InvoicePdfFileDto
{
    public string FileName { get; init; } = string.Empty;
    public string ContentType { get; init; } = "application/pdf";
    public byte[] Content { get; init; } = Array.Empty<byte>();
}
