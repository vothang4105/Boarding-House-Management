using MBHMS.Application.Features.Invoices.DTOs;

namespace MBHMS.Application.Features.Invoices.Interfaces;

public interface IInvoiceService
{
    /// <summary>
    /// Tự động sinh hóa đơn hàng loạt cho kỳ tháng (FR-21, FR-22, BR-07, NFR-02).
    /// </summary>
    Task<GenerateMonthlyInvoicesResultDto> GenerateMonthlyInvoicesAsync(
        GenerateMonthlyInvoicesRequestDto request,
        bool isSystemCronjob = false,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// Lấy danh sách hóa đơn phân trang kèm KPI theo phạm vi vai trò (FR-22, FR-27, BR-14).
    /// </summary>
    Task<InvoiceListResponseDto> GetInvoicesAsync(
        InvoiceListFilterDto filter,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// Xem chi tiết hóa đơn đầy đủ 7 khoản mục bất biến (FR-22, FR-27, BR-14).
    /// </summary>
    Task<InvoiceDetailDto> GetInvoiceByIdAsync(
        Guid id,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// Thêm khoản phụ thu hoặc giảm trừ trên hóa đơn nháp DRAFT (FR-23, BR-14, NFR-11).
    /// </summary>
    Task<InvoiceExtraFeesMutationResponseDto> AddExtraFeeAsync(
        Guid invoiceId,
        UpsertInvoiceExtraFeeRequestDto request,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// Cập nhật khoản phụ thu hoặc giảm trừ trên hóa đơn nháp DRAFT (FR-23, BR-14, NFR-11).
    /// </summary>
    Task<InvoiceExtraFeesMutationResponseDto> UpdateExtraFeeAsync(
        Guid invoiceId,
        Guid feeId,
        UpsertInvoiceExtraFeeRequestDto request,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// Xóa khoản phụ thu hoặc giảm trừ trên hóa đơn nháp DRAFT (FR-23, BR-14, NFR-11).
    /// </summary>
    Task<InvoiceExtraFeesMutationResponseDto> DeleteExtraFeeAsync(
        Guid invoiceId,
        Guid feeId,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// Phát hành một hóa đơn nháp (DRAFT -> SENT), tạo thông báo In-app và gửi Email HTML (FR-24, FR-37, BR-14, NFR-11).
    /// </summary>
    Task<SendInvoiceResponseDto> SendInvoiceAsync(
        Guid invoiceId,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// Phát hành hàng loạt toàn bộ hóa đơn nháp trong kỳ tháng theo phạm vi dãy (FR-24, FR-37, BR-14, NFR-11).
    /// </summary>
    Task<SendInvoicesBatchResponseDto> SendInvoicesBatchAsync(
        SendInvoicesBatchRequestDto request,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// Sinh thông tin và URL mã QR động SePay VietQR cho hóa đơn (FR-25, CR-01, BR-14).
    /// </summary>
    Task<InvoiceQrPaymentDto> GetInvoiceQrAsync(
        Guid invoiceId,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// Xác nhận thu tiền mặt trực tiếp cho hóa đơn SENT/OVERDUE và ghi giao dịch thanh toán (FR-25, BR-14, NFR-11).
    /// </summary>
    Task<MarkCashPaidResponseDto> MarkCashPaidAsync(
        Guid invoiceId,
        MarkCashPaidRequestDto request,
        CancellationToken cancellationToken = default);
}
