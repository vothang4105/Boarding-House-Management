using MBHMS.Application.Features.Invoices.DTOs;

namespace MBHMS.Application.Features.Invoices.Interfaces;

public interface IInvoiceOverdueService
{
    /// <summary>
    /// Quét tự động các hóa đơn SENT đã quá hạn sau 23:59 ngày 05 (UTC+7) để chuyển sang OVERDUE (BR-08, BR-09, FR-27, FR-28),
    /// đồng thời gửi nhắc nợ tự động mốc quá hạn >= 3 ngày chống trùng Idempotent (FR-37).
    /// </summary>
    Task<ProcessOverdueInvoicesResultDto> ProcessOverdueInvoicesAsync(
        CancellationToken cancellationToken = default);

    /// <summary>
    /// Lấy danh sách hóa đơn quá hạn sắp xếp theo số ngày trễ giảm dần theo phạm vi vai trò (BR-14, FR-14, NOTE-05).
    /// </summary>
    Task<IReadOnlyList<OverdueInvoiceSummaryDto>> GetOverdueInvoicesAsync(
        Guid? buildingId = null,
        CancellationToken cancellationToken = default);
}
