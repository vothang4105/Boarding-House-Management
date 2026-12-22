using System.Globalization;
using MBHMS.Application.Features.Invoices.DTOs;
using MBHMS.Application.Features.Invoices.Interfaces;
using MBHMS.Domain.Common;
using Microsoft.Extensions.Configuration;
using QuestPDF.Fluent;
using QuestPDF.Helpers;
using QuestPDF.Infrastructure;

namespace MBHMS.Infrastructure.Services;

public class InvoicePdfService : IInvoicePdfService
{
    private const string PrimaryTeal = "#0F766E";
    private const string DarkInk = "#0D2422";
    private const string MutedSlate = "#475569";
    private const string BorderGray = "#CBD5E1";
    private const string SoftSurface = "#F8FAFC";
    private const string TealSurface = "#F0FDFA";

    static InvoicePdfService()
    {
        QuestPDF.Settings.License = LicenseType.Community;
        QuestPDF.Settings.ThrowOnMissingTextGlyphs = false;
    }

    private readonly IInvoiceService _invoiceService;
    private readonly IDateTimeProvider _dateTimeProvider;
    private readonly IConfiguration _configuration;

    public InvoicePdfService(
        IInvoiceService invoiceService,
        IDateTimeProvider dateTimeProvider,
        IConfiguration configuration)
    {
        _invoiceService = invoiceService;
        _dateTimeProvider = dateTimeProvider;
        _configuration = configuration;
    }

    public async Task<InvoicePdfFileDto> GenerateInvoicePdfAsync(
        Guid invoiceId,
        CancellationToken cancellationToken = default)
    {
        // Kế thừa 100% phân quyền 3 vai trò (OWNER, MANAGER khóa dãy BR-14, TENANT chính chủ & ẩn DRAFT)
        var detail = await _invoiceService.GetInvoiceByIdAsync(invoiceId, cancellationToken);
        var generatedAt = _dateTimeProvider.NowOffset;

        var bankName = _configuration["SePay:BankName"]
            ?? _configuration["SePay:BankCode"]
            ?? "MBBank";
        var accountNumber = _configuration["SePay:AccountNumber"] ?? "0909123456888";
        var accountHolder = _configuration["SePay:AccountHolder"] ?? "NGUYEN THI LAN";

        var pdfBytes = BuildDocument(detail, generatedAt, bankName, accountNumber, accountHolder).GeneratePdf();

        return new InvoicePdfFileDto
        {
            FileName = $"HoaDon_{SanitizeFileName(detail.InvoiceCode)}.pdf",
            ContentType = "application/pdf",
            Content = pdfBytes
        };
    }

    private static IDocument BuildDocument(
        InvoiceDetailDto detail,
        DateTimeOffset generatedAt,
        string bankName,
        string accountNumber,
        string accountHolder)
    {
        var (statusLabel, statusBg, statusFg) = GetStatusStyle(detail.Status);
        var items = detail.LineItems;
        var electricityDetail = items.ElectricityOldIndex.HasValue && items.ElectricityNewIndex.HasValue
            ? $"{items.ElectricityOldIndex} -> {items.ElectricityNewIndex} ({items.ElectricityUsageKwh} kWh x {FormatVnd(items.ElectricityPriceSnapshot)})"
            : $"{items.ElectricityUsageKwh} kWh x {FormatVnd(items.ElectricityPriceSnapshot)}";

        return Document.Create(container =>
        {
            container.Page(page =>
            {
                page.Size(PageSizes.A4);
                page.Margin(34);
                page.PageColor(Colors.White);
                page.DefaultTextStyle(style => style.FontSize(10).FontColor(DarkInk).LineHeight(1.35f));

                page.Header().Column(headerCol =>
                {
                    headerCol.Item().Row(row =>
                    {
                        row.RelativeItem().Column(left =>
                        {
                            left.Item().Text("NHÀ TRỌ CHỊ LAN · MBHMS")
                                .FontSize(15).Bold().FontColor(PrimaryTeal);
                            left.Item().PaddingTop(2).Text("HÓA ĐƠN TIỀN PHÒNG & DỊCH VỤ")
                                .FontSize(11).SemiBold().FontColor(DarkInk);
                        });

                        row.ConstantItem(180).AlignRight().Column(right =>
                        {
                            right.Item().AlignRight().Text(detail.InvoiceCode)
                                .FontSize(12).Bold().FontColor(DarkInk);
                            right.Item().AlignRight().Text($"Kỳ thanh toán: {detail.BillingMonth}")
                                .FontSize(9.5f).FontColor(MutedSlate);
                            right.Item().PaddingTop(4).AlignRight()
                                .Background(statusBg)
                                .PaddingHorizontal(8)
                                .PaddingVertical(2)
                                .Text(statusLabel)
                                .FontSize(9).Bold().FontColor(statusFg);
                        });
                    });

                    headerCol.Item().PaddingTop(10).LineHorizontal(1.5f).LineColor(PrimaryTeal);
                });

                page.Content().PaddingVertical(14).Column(col =>
                {
                    col.Spacing(12);

                    // 1. Thông tin phòng & khách thuê
                    col.Item()
                        .Background(SoftSurface)
                        .Border(1)
                        .BorderColor(BorderGray)
                        .Padding(12)
                        .Row(row =>
                        {
                            row.RelativeItem().Column(left =>
                            {
                                left.Spacing(3);
                                left.Item().Text("THÔNG TIN PHÒNG & KHÁCH THUÊ").FontSize(8.5f).Bold().FontColor(MutedSlate);
                                left.Item().Text($"Phòng {detail.Room.RoomNumber} · {detail.Room.BuildingName}").Bold();
                                left.Item().Text($"Khách đại diện: {detail.RepresentativeTenant.FullName}");
                                left.Item().Text($"Số điện thoại: {detail.RepresentativeTenant.PhoneNumber}").FontColor(MutedSlate);
                            });

                            row.ConstantItem(200).Column(right =>
                            {
                                right.Spacing(3);
                                right.Item().Text("THỜI HẠN & THANH TOÁN").FontSize(8.5f).Bold().FontColor(MutedSlate);
                                var dueText = detail.OverdueDays > 0
                                    ? $"{detail.DueDate:dd/MM/yyyy} (Trễ {detail.OverdueDays} ngày)"
                                    : $"{detail.DueDate:dd/MM/yyyy}";
                                right.Item().Text($"Hạn thanh toán: {dueText}")
                                    .FontColor(detail.OverdueDays > 0 ? "#B91C1C" : DarkInk);
                                right.Item().Text($"Ngày lập: {detail.CreatedAt:dd/MM/yyyy}").FontColor(MutedSlate);
                                right.Item().Text($"Phương thức: {GetPaymentMethodLabel(detail.PaymentMethod)}").FontColor(MutedSlate);
                            });
                        });

                    // 2. Bảng 7 khoản mục Snapshot bất biến
                    col.Item().Table(table =>
                    {
                        table.ColumnsDefinition(columns =>
                        {
                            columns.ConstantColumn(30);
                            columns.RelativeColumn(2.1f);
                            columns.RelativeColumn(3.2f);
                            columns.ConstantColumn(115);
                        });

                        table.Header(header =>
                        {
                            header.Cell().Element(HeaderCell).Text("STT");
                            header.Cell().Element(HeaderCell).Text("Khoản mục");
                            header.Cell().Element(HeaderCell).Text("Chi tiết định mức");
                            header.Cell().Element(HeaderCell).AlignRight().Text("Thành tiền");
                        });

                        AddLineRow(table, 1, "Tiền phòng", "1 tháng theo hợp đồng", FormatVnd(items.RoomPriceSnapshot), false);
                        AddLineRow(table, 2, "Tiền điện", electricityDetail, FormatVnd(items.ElectricityAmount), true);
                        AddLineRow(table, 3, "Tiền nước", $"{items.WaterOccupantsCount} người x {FormatVnd(items.WaterPriceSnapshot)}", FormatVnd(items.WaterAmount), false);
                        AddLineRow(table, 4, "Internet / Wi-Fi", $"{items.InternetOccupantsCount} người x {FormatVnd(items.InternetPriceSnapshot)}", FormatVnd(items.InternetAmount), true);
                        AddLineRow(table, 5, "Thu gom rác", "1 phòng / tháng", FormatVnd(items.WasteAmount), false);
                        AddLineRow(table, 6, "Giữ xe máy", $"{items.VehicleCountSnapshot} xe x {FormatVnd(items.ParkingPriceSnapshot)}", FormatVnd(items.ParkingAmount), true);
                        AddLineRow(
                            table,
                            7,
                            "Phụ thu / Giảm trừ",
                            detail.ExtraFees.Count > 0 ? $"{detail.ExtraFees.Count} khoản điều chỉnh" : "Không phát sinh",
                            FormatSignedVnd(items.ExtraFeesAmount),
                            false);
                    });

                    // 3. Chi tiết từng khoản phụ thu / giảm trừ (nếu có)
                    if (detail.ExtraFees.Count > 0)
                    {
                        col.Item()
                            .Border(1)
                            .BorderColor(BorderGray)
                            .Padding(10)
                            .Column(extraCol =>
                            {
                                extraCol.Spacing(4);
                                extraCol.Item().Text("CHI TIẾT PHỤ THU & GIẢM TRỪ").FontSize(8.5f).Bold().FontColor(MutedSlate);
                                foreach (var fee in detail.ExtraFees)
                                {
                                    extraCol.Item().Row(feeRow =>
                                    {
                                        feeRow.RelativeItem().Column(info =>
                                        {
                                            info.Item().Text(fee.FeeName).SemiBold().FontSize(9.5f);
                                            if (!string.IsNullOrWhiteSpace(fee.Description))
                                            {
                                                info.Item().Text(fee.Description).FontSize(8.5f).FontColor(MutedSlate);
                                            }
                                        });
                                        feeRow.ConstantItem(110).AlignRight()
                                            .Text(FormatSignedVnd(fee.Amount))
                                            .SemiBold()
                                            .FontSize(9.5f)
                                            .FontColor(fee.Amount < 0 ? "#059669" : DarkInk);
                                    });
                                }
                            });
                    }

                    // 4. Tổng cộng thanh toán nổi bật
                    col.Item()
                        .Background(TealSurface)
                        .Border(1.2f)
                        .BorderColor(PrimaryTeal)
                        .Padding(12)
                        .Row(totalRow =>
                        {
                            totalRow.RelativeItem().AlignMiddle()
                                .Text("TỔNG THANH TOÁN")
                                .FontSize(12).Bold().FontColor(DarkInk);
                            totalRow.ConstantItem(180).AlignRight().AlignMiddle()
                                .Text(FormatVnd(detail.TotalAmount))
                                .FontSize(16).Bold().FontColor(PrimaryTeal);
                        });

                    // 5. Biên lai đã thanh toán HOẶC Thông tin chuyển khoản VietQR
                    if (string.Equals(detail.Status, "PAID", StringComparison.OrdinalIgnoreCase))
                    {
                        col.Item()
                            .Background("#ECFDF5")
                            .Border(1)
                            .BorderColor("#A7F3D0")
                            .Padding(12)
                            .Column(paidCol =>
                            {
                                paidCol.Spacing(3);
                                paidCol.Item().Text("XÁC NHẬN ĐÃ THANH TOÁN").FontSize(9).Bold().FontColor("#047857");
                                paidCol.Item().Text($"Phương thức: {GetPaymentMethodLabel(detail.PaymentMethod)}");
                                if (detail.PaidAt.HasValue)
                                {
                                    paidCol.Item().Text($"Thời gian ghi nhận: {detail.PaidAt.Value:HH:mm dd/MM/yyyy} (UTC+7)");
                                }

                                if (detail.PaymentTransactions.Count > 0)
                                {
                                    foreach (var tx in detail.PaymentTransactions)
                                    {
                                        paidCol.Item().Text(
                                            $"Mã giao dịch: {tx.ExternalTransactionId} · {FormatVnd(tx.Amount)} · {tx.TransactionDate:HH:mm dd/MM/yyyy}")
                                            .FontSize(9).FontColor(MutedSlate);
                                    }
                                }
                            });
                    }
                    else
                    {
                        col.Item()
                            .Background(SoftSurface)
                            .Border(1)
                            .BorderColor(BorderGray)
                            .Padding(12)
                            .Column(bankCol =>
                            {
                                bankCol.Spacing(3);
                                bankCol.Item().Text("THÔNG TIN CHUYỂN KHOẢN VIETQR").FontSize(9).Bold().FontColor(PrimaryTeal);
                                bankCol.Item().Text($"Ngân hàng: {bankName}");
                                bankCol.Item().Text($"Số tài khoản: {accountNumber} · Chủ tài khoản: {accountHolder}");
                                bankCol.Item().Text($"Nội dung chuyển khoản: {detail.InvoiceCode}").Bold().FontColor(DarkInk);
                            });
                    }

                    // 6. Ký nhận
                    col.Item().PaddingTop(14).Row(signRow =>
                    {
                        signRow.RelativeItem().AlignCenter().Column(c =>
                        {
                            c.Item().AlignCenter().Text("KHÁCH THUÊ").FontSize(9.5f).Bold();
                            c.Item().PaddingTop(36).AlignCenter().Text(detail.RepresentativeTenant.FullName).FontSize(9.5f).FontColor(MutedSlate);
                        });
                        signRow.RelativeItem().AlignCenter().Column(c =>
                        {
                            c.Item().AlignCenter().Text("ĐẠI DIỆN BAN QUẢN LÝ").FontSize(9.5f).Bold();
                            c.Item().PaddingTop(36).AlignCenter().Text("Nhà Trọ Chị Lan").FontSize(9.5f).FontColor(MutedSlate);
                        });
                    });
                });

                page.Footer().Column(footerCol =>
                {
                    footerCol.Item().LineHorizontal(0.8f).LineColor(BorderGray);
                    footerCol.Item().PaddingTop(6).Row(row =>
                    {
                        row.RelativeItem()
                            .Text($"Xuất từ Hệ thống MBHMS lúc {generatedAt:HH:mm dd/MM/yyyy} (UTC+7)")
                            .FontSize(8.5f).FontColor(MutedSlate);

                        row.ConstantItem(80).AlignRight().Text(text =>
                        {
                            text.DefaultTextStyle(x => x.FontSize(8.5f).FontColor(MutedSlate));
                            text.Span("Trang ");
                            text.CurrentPageNumber();
                            text.Span(" / ");
                            text.TotalPages();
                        });
                    });
                });
            });
        });
    }

    private static IContainer HeaderCell(IContainer container)
    {
        return container
            .Background(PrimaryTeal)
            .PaddingVertical(7)
            .PaddingHorizontal(8)
            .DefaultTextStyle(x => x.FontColor(Colors.White).SemiBold().FontSize(9.5f));
    }

    private static void AddLineRow(
        TableDescriptor table,
        int index,
        string label,
        string description,
        string formattedAmount,
        bool shaded)
    {
        var bg = shaded ? SoftSurface : "#FFFFFF";
        table.Cell().Background(bg).BorderBottom(0.6f).BorderColor("#E2E8F0").PaddingVertical(6).PaddingHorizontal(8).Text(index.ToString(CultureInfo.InvariantCulture));
        table.Cell().Background(bg).BorderBottom(0.6f).BorderColor("#E2E8F0").PaddingVertical(6).PaddingHorizontal(8).Text(label).SemiBold();
        table.Cell().Background(bg).BorderBottom(0.6f).BorderColor("#E2E8F0").PaddingVertical(6).PaddingHorizontal(8).Text(description).FontColor(MutedSlate);
        table.Cell().Background(bg).BorderBottom(0.6f).BorderColor("#E2E8F0").PaddingVertical(6).PaddingHorizontal(8).AlignRight().Text(formattedAmount).SemiBold();
    }

    private static (string Label, string BgColor, string FgColor) GetStatusStyle(string status)
    {
        return status.ToUpperInvariant() switch
        {
            "DRAFT" => ("NHÁP", "#F1F5F9", "#475569"),
            "SENT" => ("CHỜ THANH TOÁN", "#E0F2FE", "#0369A1"),
            "PAID" => ("ĐÃ THANH TOÁN", "#DCFCE7", "#15803D"),
            "OVERDUE" => ("QUÁ HẠN", "#FEE2E2", "#B91C1C"),
            "CANCELLED" => ("ĐÃ HỦY", "#F1F5F9", "#64748B"),
            _ => (status, "#F1F5F9", "#475569")
        };
    }

    private static string GetPaymentMethodLabel(string? method)
    {
        return method?.ToUpperInvariant() switch
        {
            "SEPAY_VIETQR" => "Chuyển khoản VietQR",
            "CASH" => "Tiền mặt",
            _ => "Chưa thanh toán"
        };
    }

    private static string FormatVnd(decimal amount)
    {
        return string.Format(CultureInfo.InvariantCulture, "{0:N0}", Math.Round(amount, 0, MidpointRounding.AwayFromZero))
            .Replace(",", ".") + "₫";
    }

    private static string FormatSignedVnd(decimal amount)
    {
        if (amount < 0)
        {
            return $"-{FormatVnd(Math.Abs(amount))}";
        }

        if (amount > 0)
        {
            return $"+{FormatVnd(amount)}";
        }

        return FormatVnd(0m);
    }

    private static string SanitizeFileName(string raw)
    {
        var chars = raw
            .Where(c => char.IsLetterOrDigit(c) || c == '-' || c == '_')
            .ToArray();
        return chars.Length > 0 ? new string(chars) : "Invoice";
    }
}
