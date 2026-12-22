using MBHMS.Application.Features.Invoices.DTOs;

namespace MBHMS.Application.Features.Invoices.Interfaces;

public interface IInvoicePdfService
{
    /// <summary>
    /// Xuất tệp PDF hóa đơn chuẩn A4 tiếng Việt định dạng VNĐ theo đúng quyền truy cập của người dùng hiện tại (FR-29, NFR-12, BR-14).
    /// </summary>
    Task<InvoicePdfFileDto> GenerateInvoicePdfAsync(
        Guid invoiceId,
        CancellationToken cancellationToken = default);
}
