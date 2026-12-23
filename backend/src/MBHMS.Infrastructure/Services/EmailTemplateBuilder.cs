using System.Globalization;
using System.Net;

namespace MBHMS.Infrastructure.Services;

public static class EmailTemplateBuilder
{
    public static (string Subject, string HtmlBody) BuildAccountActivationEmail(
        string fullName,
        string activationUrl,
        DateTimeOffset expiresAt)
    {
        var safeName = WebUtility.HtmlEncode(fullName);
        var safeUrl = WebUtility.HtmlEncode(activationUrl);
        var expiryText = expiresAt.ToString("HH:mm 'ngày' dd/MM/yyyy");

        const string subject = "[MBHMS] Kích hoạt tài khoản Cổng Cư Dân Nhà Trọ Chị Lan";
        var html = $"""
        <!DOCTYPE html>
        <html lang="vi">
        <head>
          <meta charset="UTF-8" />
          <meta name="viewport" content="width=device-width, initial-scale=1.0" />
          <title>{subject}</title>
        </head>
        <body style="margin:0;padding:0;background-color:#F4F7F6;font-family:-apple-system,BlinkMacSystemFont,'Segoe UI',Roboto,Arial,sans-serif;color:#0D2422;">
          <table role="presentation" width="100%" cellspacing="0" cellpadding="0" style="padding:32px 16px;">
            <tr>
              <td align="center">
                <table role="presentation" width="100%" cellspacing="0" cellpadding="0" style="max-width:560px;background-color:#FFFFFF;border:1px solid #D9E4E2;border-radius:14px;overflow:hidden;">
                  <tr>
                    <td style="background-color:#0B2524;padding:24px 28px;">
                      <div style="font-size:18px;font-weight:700;color:#FFFFFF;letter-spacing:-0.01em;">Nhà Trọ Chị Lan · MBHMS</div>
                      <div style="font-size:12px;color:#99F6E4;margin-top:4px;">Hệ thống Quản lý Nhà trọ Mini</div>
                    </td>
                  </tr>
                  <tr>
                    <td style="padding:28px;">
                      <h1 style="margin:0 0 12px 0;font-size:20px;line-height:1.35;color:#0D2422;">Chào mừng {safeName}!</h1>
                      <p style="margin:0 0 16px 0;font-size:14px;line-height:1.65;color:#334E4C;">
                        Ban quản lý Nhà Trọ Chị Lan vừa tạo tài khoản Cổng Cư Dân cho bạn để xem hợp đồng, theo dõi chỉ số điện nước, thanh toán hóa đơn qua VietQR và gửi yêu cầu sửa chữa trực tuyến.
                      </p>
                      <p style="margin:0 0 24px 0;font-size:14px;line-height:1.65;color:#334E4C;">
                        Vui lòng nhấn nút bên dưới để đặt mật khẩu và kích hoạt tài khoản của bạn:
                      </p>
                      <div style="text-align:center;margin:24px 0;">
                        <a href="{safeUrl}" style="display:inline-block;background-color:#0F766E;color:#FFFFFF;text-decoration:none;font-size:14px;font-weight:600;padding:13px 28px;border-radius:8px;">
                          Kích hoạt tài khoản ngay
                        </a>
                      </div>
                      <div style="background-color:#F4F7F6;border:1px solid #D9E4E2;border-radius:10px;padding:14px 16px;margin-top:20px;">
                        <p style="margin:0 0 6px 0;font-size:12px;color:#4C6563;">
                          <strong>Lưu ý:</strong> Liên kết kích hoạt chỉ sử dụng một lần và có hiệu lực đến <strong>{expiryText} (UTC+7)</strong>.
                        </p>
                        <p style="margin:0;font-size:12px;color:#4C6563;word-break:break-all;">
                          Nếu nút không hoạt động, vui lòng sao chép đường dẫn sau vào trình duyệt:<br />
                          <a href="{safeUrl}" style="color:#0F766E;">{safeUrl}</a>
                        </p>
                      </div>
                    </td>
                  </tr>
                  <tr>
                    <td style="padding:16px 28px;border-top:1px solid #EBF1F0;font-size:11px;color:#647F7D;text-align:center;">
                      Email được gửi tự động từ Hệ thống Quản lý Nhà Trọ Chị Lan (MBHMS). Vui lòng không trả lời email này.
                    </td>
                  </tr>
                </table>
              </td>
            </tr>
          </table>
        </body>
        </html>
        """;

        return (subject, html);
    }

    public static (string Subject, string HtmlBody) BuildPasswordResetEmail(
        string fullName,
        string resetUrl,
        DateTimeOffset expiresAt)
    {
        var safeName = WebUtility.HtmlEncode(fullName);
        var safeUrl = WebUtility.HtmlEncode(resetUrl);
        var expiryText = expiresAt.ToString("HH:mm 'ngày' dd/MM/yyyy");

        const string subject = "[MBHMS] Yêu cầu đặt lại mật khẩu tài khoản";
        var html = $"""
        <!DOCTYPE html>
        <html lang="vi">
        <head>
          <meta charset="UTF-8" />
          <meta name="viewport" content="width=device-width, initial-scale=1.0" />
          <title>{subject}</title>
        </head>
        <body style="margin:0;padding:0;background-color:#F4F7F6;font-family:-apple-system,BlinkMacSystemFont,'Segoe UI',Roboto,Arial,sans-serif;color:#0D2422;">
          <table role="presentation" width="100%" cellspacing="0" cellpadding="0" style="padding:32px 16px;">
            <tr>
              <td align="center">
                <table role="presentation" width="100%" cellspacing="0" cellpadding="0" style="max-width:560px;background-color:#FFFFFF;border:1px solid #D9E4E2;border-radius:14px;overflow:hidden;">
                  <tr>
                    <td style="background-color:#0B2524;padding:24px 28px;">
                      <div style="font-size:18px;font-weight:700;color:#FFFFFF;letter-spacing:-0.01em;">Nhà Trọ Chị Lan · MBHMS</div>
                      <div style="font-size:12px;color:#99F6E4;margin-top:4px;">Bảo mật tài khoản</div>
                    </td>
                  </tr>
                  <tr>
                    <td style="padding:28px;">
                      <h1 style="margin:0 0 12px 0;font-size:20px;line-height:1.35;color:#0D2422;">Đặt lại mật khẩu</h1>
                      <p style="margin:0 0 16px 0;font-size:14px;line-height:1.65;color:#334E4C;">
                        Xin chào <strong>{safeName}</strong>, hệ thống vừa nhận được yêu cầu đặt lại mật khẩu cho tài khoản MBHMS của bạn.
                      </p>
                      <div style="text-align:center;margin:24px 0;">
                        <a href="{safeUrl}" style="display:inline-block;background-color:#0F766E;color:#FFFFFF;text-decoration:none;font-size:14px;font-weight:600;padding:13px 28px;border-radius:8px;">
                          Đặt lại mật khẩu mới
                        </a>
                      </div>
                      <div style="background-color:#FFFBEB;border:1px solid #FDE68A;border-radius:10px;padding:14px 16px;margin-top:20px;">
                        <p style="margin:0 0 6px 0;font-size:12px;color:#92400E;">
                          <strong>Thời hạn bảo mật:</strong> Liên kết này chỉ sử dụng một lần và hết hạn lúc <strong>{expiryText} (UTC+7)</strong>.
                        </p>
                        <p style="margin:0;font-size:12px;color:#92400E;">
                          Nếu bạn không yêu cầu đặt lại mật khẩu, hãy bỏ qua email này — mật khẩu hiện tại của bạn vẫn an toàn.
                        </p>
                      </div>
                      <p style="margin:16px 0 0 0;font-size:12px;color:#4C6563;word-break:break-all;">
                        Đường dẫn trực tiếp: <a href="{safeUrl}" style="color:#0F766E;">{safeUrl}</a>
                      </p>
                    </td>
                  </tr>
                  <tr>
                    <td style="padding:16px 28px;border-top:1px solid #EBF1F0;font-size:11px;color:#647F7D;text-align:center;">
                      Email được gửi tự động từ Hệ thống Quản lý Nhà Trọ Chị Lan (MBHMS).
                    </td>
                  </tr>
                </table>
              </td>
            </tr>
          </table>
        </body>
        </html>
        """;

        return (subject, html);
    }

    public static (string Subject, string HtmlBody) BuildContractExpiringReminderEmail(
        string recipientName,
        string contractCode,
        string roomNumber,
        string buildingName,
        DateOnly endDate,
        int daysRemaining,
        bool isStaff,
        string actionUrl)
    {
        var safeName = WebUtility.HtmlEncode(recipientName);
        var safeCode = WebUtility.HtmlEncode(contractCode);
        var safeRoom = WebUtility.HtmlEncode(roomNumber);
        var safeBuilding = WebUtility.HtmlEncode(buildingName);
        var safeUrl = WebUtility.HtmlEncode(actionUrl);
        var endDateText = endDate.ToString("dd/MM/yyyy");
        var remainingText = daysRemaining == 0
            ? "hết hạn hôm nay"
            : $"còn {daysRemaining} ngày nữa sẽ hết hạn";

        var subject = $"[MBHMS] Nhắc nhở hợp đồng {contractCode} (Phòng {roomNumber}) sắp hết hạn";
        var introParagraph = isStaff
            ? $"Hợp đồng <strong>{safeCode}</strong> của <strong>Phòng {safeRoom}</strong> ({safeBuilding}) {remainingText} vào ngày <strong>{endDateText}</strong>. Vui lòng liên hệ khách thuê để xác nhận gia hạn nối tiếp hoặc lên kế hoạch trả phòng."
            : $"Hợp đồng thuê phòng <strong>{safeCode}</strong> tại <strong>Phòng {safeRoom}</strong> ({safeBuilding}) của bạn {remainingText} vào ngày <strong>{endDateText}</strong>. Vui lòng liên hệ quản lý nếu bạn có nhu cầu gia hạn hợp đồng cho kỳ tiếp theo.";
        var ctaLabel = isStaff ? "Xem & gia hạn hợp đồng" : "Xem chi tiết hợp đồng";

        var html = $"""
        <!DOCTYPE html>
        <html lang="vi">
        <head>
          <meta charset="UTF-8" />
          <meta name="viewport" content="width=device-width, initial-scale=1.0" />
          <title>{WebUtility.HtmlEncode(subject)}</title>
        </head>
        <body style="margin:0;padding:0;background-color:#F4F7F6;font-family:-apple-system,BlinkMacSystemFont,'Segoe UI',Roboto,Arial,sans-serif;color:#0D2422;">
          <table role="presentation" width="100%" cellspacing="0" cellpadding="0" style="padding:32px 16px;">
            <tr>
              <td align="center">
                <table role="presentation" width="100%" cellspacing="0" cellpadding="0" style="max-width:560px;background-color:#FFFFFF;border:1px solid #D9E4E2;border-radius:14px;overflow:hidden;">
                  <tr>
                    <td style="background-color:#0B2524;padding:24px 28px;">
                      <div style="font-size:18px;font-weight:700;color:#FFFFFF;letter-spacing:-0.01em;">Nhà Trọ Chị Lan · MBHMS</div>
                      <div style="font-size:12px;color:#99F6E4;margin-top:4px;">Nhắc nhở tự động hợp đồng thuê phòng</div>
                    </td>
                  </tr>
                  <tr>
                    <td style="padding:28px;">
                      <h1 style="margin:0 0 12px 0;font-size:20px;line-height:1.35;color:#0D2422;">Hợp đồng {safeCode} sắp hết hạn</h1>
                      <p style="margin:0 0 16px 0;font-size:14px;line-height:1.65;color:#334E4C;">
                        Xin chào <strong>{safeName}</strong>,
                      </p>
                      <p style="margin:0 0 20px 0;font-size:14px;line-height:1.65;color:#334E4C;">
                        {introParagraph}
                      </p>
                      <div style="background-color:#FFFBEB;border:1px solid #FDE68A;border-radius:10px;padding:14px 16px;margin-bottom:22px;">
                        <p style="margin:0 0 6px 0;font-size:13px;color:#92400E;">
                          <strong>Mã hợp đồng:</strong> {safeCode}
                        </p>
                        <p style="margin:0 0 6px 0;font-size:13px;color:#92400E;">
                          <strong>Phòng &amp; Dãy:</strong> Phòng {safeRoom} · {safeBuilding}
                        </p>
                        <p style="margin:0;font-size:13px;color:#92400E;">
                          <strong>Ngày hết hạn:</strong> {endDateText} ({(daysRemaining == 0 ? "Hôm nay" : $"còn {daysRemaining} ngày")})
                        </p>
                      </div>
                      <div style="text-align:center;margin:24px 0;">
                        <a href="{safeUrl}" style="display:inline-block;background-color:#0F766E;color:#FFFFFF;text-decoration:none;font-size:14px;font-weight:600;padding:13px 28px;border-radius:8px;">
                          {ctaLabel}
                        </a>
                      </div>
                    </td>
                  </tr>
                  <tr>
                    <td style="padding:16px 28px;border-top:1px solid #EBF1F0;font-size:11px;color:#647F7D;text-align:center;">
                      Email nhắc nhở tự động từ Hệ thống Quản lý Nhà Trọ Chị Lan (MBHMS).
                    </td>
                  </tr>
                </table>
              </td>
            </tr>
          </table>
        </body>
        </html>
        """;

        return (subject, html);
    }

    public static (string Subject, string HtmlBody) BuildInvoicePublishedEmail(
        string recipientName,
        string invoiceCode,
        string billingMonth,
        string roomNumber,
        string buildingName,
        DateOnly dueDate,
        decimal roomPrice,
        int electricityUsageKwh,
        decimal electricityUnitPrice,
        decimal electricityAmount,
        int waterOccupants,
        decimal waterUnitPrice,
        decimal waterAmount,
        int internetOccupants,
        decimal internetUnitPrice,
        decimal internetAmount,
        decimal wasteAmount,
        int vehicleCount,
        decimal parkingUnitPrice,
        decimal parkingAmount,
        decimal extraFeesAmount,
        decimal totalAmount,
        string actionUrl)
    {
        var safeName = WebUtility.HtmlEncode(recipientName);
        var safeCode = WebUtility.HtmlEncode(invoiceCode);
        var safeMonth = WebUtility.HtmlEncode(billingMonth);
        var safeRoom = WebUtility.HtmlEncode(roomNumber);
        var safeBuilding = WebUtility.HtmlEncode(buildingName);
        var safeUrl = WebUtility.HtmlEncode(actionUrl);
        var dueDateText = dueDate.ToString("dd/MM/yyyy", CultureInfo.InvariantCulture);

        var subject = $"[MBHMS] Hóa đơn tiền phòng kỳ {billingMonth} · Phòng {roomNumber} ({invoiceCode})";
        var extraFeeText = extraFeesAmount < 0
            ? $"-{FormatVnd(Math.Abs(extraFeesAmount))}"
            : FormatVnd(extraFeesAmount);

        var html = $"""
        <!DOCTYPE html>
        <html lang="vi">
        <head>
          <meta charset="UTF-8" />
          <meta name="viewport" content="width=device-width, initial-scale=1.0" />
          <title>{WebUtility.HtmlEncode(subject)}</title>
        </head>
        <body style="margin:0;padding:0;background-color:#F4F7F6;font-family:-apple-system,BlinkMacSystemFont,'Segoe UI',Roboto,Arial,sans-serif;color:#0D2422;">
          <table role="presentation" width="100%" cellspacing="0" cellpadding="0" style="padding:32px 16px;">
            <tr>
              <td align="center">
                <table role="presentation" width="100%" cellspacing="0" cellpadding="0" style="max-width:600px;background-color:#FFFFFF;border:1px solid #D9E4E2;border-radius:14px;overflow:hidden;">
                  <tr>
                    <td style="background-color:#0B2524;padding:24px 28px;">
                      <div style="font-size:18px;font-weight:700;color:#FFFFFF;letter-spacing:-0.01em;">Nhà Trọ Chị Lan · MBHMS</div>
                      <div style="font-size:12px;color:#99F6E4;margin-top:4px;">Thông báo hóa đơn tiền phòng &amp; dịch vụ</div>
                    </td>
                  </tr>
                  <tr>
                    <td style="padding:28px;">
                      <h1 style="margin:0 0 8px 0;font-size:20px;line-height:1.35;color:#0D2422;">Hóa đơn kỳ {safeMonth} · Phòng {safeRoom}</h1>
                      <p style="margin:0 0 18px 0;font-size:14px;line-height:1.6;color:#334E4C;">
                        Xin chào <strong>{safeName}</strong>, hóa đơn tiền phòng và dịch vụ kỳ <strong>{safeMonth}</strong> của <strong>Phòng {safeRoom} · {safeBuilding}</strong> đã được phát hành.
                      </p>

                      <div style="background-color:#F0FDFA;border:1px solid #99F6E4;border-radius:10px;padding:14px 16px;margin-bottom:20px;">
                        <table role="presentation" width="100%" cellspacing="0" cellpadding="0" style="font-size:13px;color:#115E59;">
                          <tr>
                            <td style="padding:3px 0;"><strong>Mã hóa đơn:</strong> {safeCode}</td>
                            <td align="right" style="padding:3px 0;"><strong>Hạn thanh toán:</strong> {dueDateText}</td>
                          </tr>
                          <tr>
                            <td style="padding:6px 0 0 0;font-size:14px;color:#0D2422;"><strong>Tổng thanh toán:</strong></td>
                            <td align="right" style="padding:6px 0 0 0;font-size:18px;font-weight:800;color:#0F766E;">{FormatVnd(totalAmount)}</td>
                          </tr>
                        </table>
                      </div>

                      <table role="presentation" width="100%" cellspacing="0" cellpadding="0" style="border-collapse:collapse;border:1px solid #E2E8F0;border-radius:10px;overflow:hidden;font-size:13px;margin-bottom:22px;">
                        <thead>
                          <tr style="background-color:#F8FAFC;color:#475569;text-align:left;">
                            <th style="padding:10px 12px;border-bottom:1px solid #E2E8F0;">Khoản mục</th>
                            <th style="padding:10px 12px;border-bottom:1px solid #E2E8F0;">Chi tiết</th>
                            <th align="right" style="padding:10px 12px;border-bottom:1px solid #E2E8F0;">Thành tiền</th>
                          </tr>
                        </thead>
                        <tbody>
                          <tr>
                            <td style="padding:9px 12px;border-bottom:1px solid #E2E8F0;font-weight:600;">Tiền phòng</td>
                            <td style="padding:9px 12px;border-bottom:1px solid #E2E8F0;color:#64748B;">1 tháng</td>
                            <td align="right" style="padding:9px 12px;border-bottom:1px solid #E2E8F0;font-weight:600;">{FormatVnd(roomPrice)}</td>
                          </tr>
                          <tr>
                            <td style="padding:9px 12px;border-bottom:1px solid #E2E8F0;font-weight:600;">Tiền điện</td>
                            <td style="padding:9px 12px;border-bottom:1px solid #E2E8F0;color:#64748B;">{electricityUsageKwh} kWh × {FormatVnd(electricityUnitPrice)}</td>
                            <td align="right" style="padding:9px 12px;border-bottom:1px solid #E2E8F0;font-weight:600;">{FormatVnd(electricityAmount)}</td>
                          </tr>
                          <tr>
                            <td style="padding:9px 12px;border-bottom:1px solid #E2E8F0;font-weight:600;">Tiền nước</td>
                            <td style="padding:9px 12px;border-bottom:1px solid #E2E8F0;color:#64748B;">{waterOccupants} người × {FormatVnd(waterUnitPrice)}</td>
                            <td align="right" style="padding:9px 12px;border-bottom:1px solid #E2E8F0;font-weight:600;">{FormatVnd(waterAmount)}</td>
                          </tr>
                          <tr>
                            <td style="padding:9px 12px;border-bottom:1px solid #E2E8F0;font-weight:600;">Internet</td>
                            <td style="padding:9px 12px;border-bottom:1px solid #E2E8F0;color:#64748B;">{internetOccupants} người × {FormatVnd(internetUnitPrice)}</td>
                            <td align="right" style="padding:9px 12px;border-bottom:1px solid #E2E8F0;font-weight:600;">{FormatVnd(internetAmount)}</td>
                          </tr>
                          <tr>
                            <td style="padding:9px 12px;border-bottom:1px solid #E2E8F0;font-weight:600;">Thu gom rác</td>
                            <td style="padding:9px 12px;border-bottom:1px solid #E2E8F0;color:#64748B;">1 phòng</td>
                            <td align="right" style="padding:9px 12px;border-bottom:1px solid #E2E8F0;font-weight:600;">{FormatVnd(wasteAmount)}</td>
                          </tr>
                          <tr>
                            <td style="padding:9px 12px;border-bottom:1px solid #E2E8F0;font-weight:600;">Giữ xe máy</td>
                            <td style="padding:9px 12px;border-bottom:1px solid #E2E8F0;color:#64748B;">{vehicleCount} xe × {FormatVnd(parkingUnitPrice)}</td>
                            <td align="right" style="padding:9px 12px;border-bottom:1px solid #E2E8F0;font-weight:600;">{FormatVnd(parkingAmount)}</td>
                          </tr>
                          <tr>
                            <td style="padding:9px 12px;border-bottom:1px solid #E2E8F0;font-weight:600;">Phụ thu / Giảm trừ</td>
                            <td style="padding:9px 12px;border-bottom:1px solid #E2E8F0;color:#64748B;">Điều chỉnh kỳ {safeMonth}</td>
                            <td align="right" style="padding:9px 12px;border-bottom:1px solid #E2E8F0;font-weight:600;">{extraFeeText}</td>
                          </tr>
                          <tr style="background-color:#F0FDFA;">
                            <td colspan="2" style="padding:11px 12px;font-weight:700;font-size:14px;color:#0D2422;">Tổng thanh toán</td>
                            <td align="right" style="padding:11px 12px;font-weight:800;font-size:15px;color:#0F766E;">{FormatVnd(totalAmount)}</td>
                          </tr>
                        </tbody>
                      </table>

                      <div style="text-align:center;margin:24px 0;">
                        <a href="{safeUrl}" style="display:inline-block;background-color:#0F766E;color:#FFFFFF;text-decoration:none;font-size:14px;font-weight:600;padding:13px 28px;border-radius:8px;">
                          Xem hóa đơn &amp; thanh toán
                        </a>
                      </div>
                    </td>
                  </tr>
                  <tr>
                    <td style="padding:16px 28px;border-top:1px solid #EBF1F0;font-size:11px;color:#647F7D;text-align:center;">
                      Vui lòng thanh toán trước hạn <strong>{dueDateText}</strong>. Email gửi tự động từ Nhà Trọ Chị Lan (MBHMS).
                    </td>
                  </tr>
                </table>
              </td>
            </tr>
          </table>
        </body>
        </html>
        """;

        return (subject, html);
    }

    public static (string Subject, string HtmlBody) BuildPaymentReceiptEmail(
        string recipientName,
        string invoiceCode,
        string billingMonth,
        string roomNumber,
        string buildingName,
        decimal totalAmount,
        string paymentMethodLabel,
        DateTimeOffset paidAt,
        string? note,
        string actionUrl)
    {
        var safeName = WebUtility.HtmlEncode(recipientName);
        var safeCode = WebUtility.HtmlEncode(invoiceCode);
        var safeMonth = WebUtility.HtmlEncode(billingMonth);
        var safeRoom = WebUtility.HtmlEncode(roomNumber);
        var safeBuilding = WebUtility.HtmlEncode(buildingName);
        var safeMethod = WebUtility.HtmlEncode(paymentMethodLabel);
        var safeUrl = WebUtility.HtmlEncode(actionUrl);
        var paidAtText = paidAt.ToString("HH:mm 'ngày' dd/MM/yyyy", CultureInfo.InvariantCulture);
        var noteRow = !string.IsNullOrWhiteSpace(note)
            ? $"""
              <tr>
                <td style="padding:8px 0;color:#64748B;">Ghi chú</td>
                <td align="right" style="padding:8px 0;font-weight:600;color:#0D2422;">{WebUtility.HtmlEncode(note.Trim())}</td>
              </tr>
              """
            : string.Empty;

        var subject = $"[MBHMS] Biên lai thanh toán hóa đơn {invoiceCode} · Phòng {roomNumber}";
        var html = $"""
        <!DOCTYPE html>
        <html lang="vi">
        <head>
          <meta charset="UTF-8" />
          <meta name="viewport" content="width=device-width, initial-scale=1.0" />
          <title>{WebUtility.HtmlEncode(subject)}</title>
        </head>
        <body style="margin:0;padding:0;background-color:#F4F7F6;font-family:-apple-system,BlinkMacSystemFont,'Segoe UI',Roboto,Arial,sans-serif;color:#0D2422;">
          <table role="presentation" width="100%" cellspacing="0" cellpadding="0" style="padding:32px 16px;">
            <tr>
              <td align="center">
                <table role="presentation" width="100%" cellspacing="0" cellpadding="0" style="max-width:580px;background-color:#FFFFFF;border:1px solid #D9E4E2;border-radius:14px;overflow:hidden;">
                  <tr>
                    <td style="background-color:#0B2524;padding:24px 28px;">
                      <div style="font-size:18px;font-weight:700;color:#FFFFFF;letter-spacing:-0.01em;">Nhà Trọ Chị Lan · MBHMS</div>
                      <div style="font-size:12px;color:#99F6E4;margin-top:4px;">Xác nhận biên lai thanh toán</div>
                    </td>
                  </tr>
                  <tr>
                    <td style="padding:28px;">
                      <div style="display:inline-block;background-color:#DCFCE7;color:#15803D;font-size:12px;font-weight:700;padding:4px 12px;border-radius:999px;margin-bottom:12px;">
                        Đã thanh toán thành công
                      </div>
                      <h1 style="margin:0 0 10px 0;font-size:20px;line-height:1.35;color:#0D2422;">Biên lai hóa đơn {safeCode}</h1>
                      <p style="margin:0 0 20px 0;font-size:14px;line-height:1.6;color:#334E4C;">
                        Xin chào <strong>{safeName}</strong>, hệ thống đã ghi nhận khoản thanh toán hóa đơn kỳ <strong>{safeMonth}</strong> của <strong>Phòng {safeRoom} · {safeBuilding}</strong>.
                      </p>

                      <div style="background-color:#F8FAFC;border:1px solid #E2E8F0;border-radius:10px;padding:16px 18px;margin-bottom:22px;">
                        <table role="presentation" width="100%" cellspacing="0" cellpadding="0" style="font-size:13px;">
                          <tr>
                            <td style="padding:8px 0;border-bottom:1px solid #E2E8F0;color:#64748B;">Mã hóa đơn</td>
                            <td align="right" style="padding:8px 0;border-bottom:1px solid #E2E8F0;font-weight:700;color:#0D2422;">{safeCode}</td>
                          </tr>
                          <tr>
                            <td style="padding:8px 0;border-bottom:1px solid #E2E8F0;color:#64748B;">Số tiền đã thanh toán</td>
                            <td align="right" style="padding:8px 0;border-bottom:1px solid #E2E8F0;font-size:16px;font-weight:800;color:#059669;">{FormatVnd(totalAmount)}</td>
                          </tr>
                          <tr>
                            <td style="padding:8px 0;border-bottom:1px solid #E2E8F0;color:#64748B;">Phương thức</td>
                            <td align="right" style="padding:8px 0;border-bottom:1px solid #E2E8F0;font-weight:600;color:#0D2422;">{safeMethod}</td>
                          </tr>
                          <tr>
                            <td style="padding:8px 0;{(string.IsNullOrEmpty(noteRow) ? "" : "border-bottom:1px solid #E2E8F0;")}color:#64748B;">Thời gian ghi nhận</td>
                            <td align="right" style="padding:8px 0;{(string.IsNullOrEmpty(noteRow) ? "" : "border-bottom:1px solid #E2E8F0;")}font-weight:600;color:#0D2422;">{paidAtText} (UTC+7)</td>
                          </tr>
                          {noteRow}
                        </table>
                      </div>

                      <div style="text-align:center;margin:22px 0;">
                        <a href="{safeUrl}" style="display:inline-block;background-color:#0F766E;color:#FFFFFF;text-decoration:none;font-size:14px;font-weight:600;padding:13px 28px;border-radius:8px;">
                          Xem lịch sử hóa đơn
                        </a>
                      </div>
                    </td>
                  </tr>
                  <tr>
                    <td style="padding:16px 28px;border-top:1px solid #EBF1F0;font-size:11px;color:#647F7D;text-align:center;">
                      Cảm ơn bạn đã thanh toán đúng hạn. Email gửi tự động từ Nhà Trọ Chị Lan (MBHMS).
                    </td>
                  </tr>
                </table>
              </td>
            </tr>
          </table>
        </body>
        </html>
        """;

        return (subject, html);
    }

    public static (string Subject, string HtmlBody) BuildInvoiceOverdueReminderEmail(
        string recipientName,
        string invoiceCode,
        string billingMonth,
        string roomNumber,
        string buildingName,
        DateOnly dueDate,
        int overdueDays,
        decimal totalAmount,
        bool isThreeDayFollowUp,
        string actionUrl)
    {
        var safeName = WebUtility.HtmlEncode(recipientName);
        var safeCode = WebUtility.HtmlEncode(invoiceCode);
        var safeMonth = WebUtility.HtmlEncode(billingMonth);
        var safeRoom = WebUtility.HtmlEncode(roomNumber);
        var safeBuilding = WebUtility.HtmlEncode(buildingName);
        var safeUrl = WebUtility.HtmlEncode(actionUrl);
        var dueDateText = dueDate.ToString("dd/MM/yyyy", CultureInfo.InvariantCulture);
        var safeDays = Math.Max(1, overdueDays);

        var badgeText = isThreeDayFollowUp
            ? $"Nhắc thanh toán · Trễ hạn {safeDays} ngày"
            : $"Quá hạn thanh toán · Trễ {safeDays} ngày";
        var subject = isThreeDayFollowUp
            ? $"[MBHMS] Nhắc thanh toán hóa đơn quá hạn {safeDays} ngày ({invoiceCode} · Phòng {roomNumber})"
            : $"[MBHMS] Hóa đơn {invoiceCode} (Phòng {roomNumber}) đã quá hạn thanh toán";

        var html = $"""
        <!DOCTYPE html>
        <html lang="vi">
        <head>
          <meta charset="UTF-8" />
          <meta name="viewport" content="width=device-width, initial-scale=1.0" />
          <title>{WebUtility.HtmlEncode(subject)}</title>
        </head>
        <body style="margin:0;padding:0;background-color:#F4F7F6;font-family:-apple-system,BlinkMacSystemFont,'Segoe UI',Roboto,Arial,sans-serif;color:#0D2422;">
          <table role="presentation" width="100%" cellspacing="0" cellpadding="0" style="padding:32px 16px;">
            <tr>
              <td align="center">
                <table role="presentation" width="100%" cellspacing="0" cellpadding="0" style="max-width:580px;background-color:#FFFFFF;border:1px solid #D9E4E2;border-radius:14px;overflow:hidden;">
                  <tr>
                    <td style="background-color:#0B2524;padding:24px 28px;">
                      <div style="font-size:18px;font-weight:700;color:#FFFFFF;letter-spacing:-0.01em;">Nhà Trọ Chị Lan · MBHMS</div>
                      <div style="font-size:12px;color:#FCA5A5;margin-top:4px;">Thông báo hóa đơn quá hạn thanh toán</div>
                    </td>
                  </tr>
                  <tr>
                    <td style="padding:28px;">
                      <div style="display:inline-block;background-color:#FEE2E2;color:#B91C1C;font-size:12px;font-weight:700;padding:4px 12px;border-radius:999px;margin-bottom:12px;">
                        {badgeText}
                      </div>
                      <h1 style="margin:0 0 10px 0;font-size:20px;line-height:1.35;color:#0D2422;">Hóa đơn {safeCode} đã quá hạn</h1>
                      <p style="margin:0 0 18px 0;font-size:14px;line-height:1.6;color:#334E4C;">
                        Xin chào <strong>{safeName}</strong>, hóa đơn tiền phòng kỳ <strong>{safeMonth}</strong> của <strong>Phòng {safeRoom} · {safeBuilding}</strong> đã quá hạn thanh toán kể từ ngày <strong>{dueDateText}</strong> (trễ <strong>{safeDays} ngày</strong>).
                      </p>

                      <div style="background-color:#FEF2F2;border:1px solid #FECACA;border-radius:10px;padding:16px 18px;margin-bottom:22px;">
                        <table role="presentation" width="100%" cellspacing="0" cellpadding="0" style="font-size:13px;">
                          <tr>
                            <td style="padding:6px 0;border-bottom:1px solid #FECACA;color:#7F1D1D;">Mã hóa đơn</td>
                            <td align="right" style="padding:6px 0;border-bottom:1px solid #FECACA;font-weight:700;color:#0D2422;">{safeCode}</td>
                          </tr>
                          <tr>
                            <td style="padding:6px 0;border-bottom:1px solid #FECACA;color:#7F1D1D;">Hạn thanh toán</td>
                            <td align="right" style="padding:6px 0;border-bottom:1px solid #FECACA;font-weight:600;color:#991B1B;">{dueDateText} (Trễ {safeDays} ngày)</td>
                          </tr>
                          <tr>
                            <td style="padding:8px 0 0 0;color:#7F1D1D;font-weight:600;">Số tiền cần thanh toán</td>
                            <td align="right" style="padding:8px 0 0 0;font-size:18px;font-weight:800;color:#B91C1C;">{FormatVnd(totalAmount)}</td>
                          </tr>
                        </table>
                      </div>

                      <p style="margin:0 0 22px 0;font-size:13px;line-height:1.6;color:#475569;">
                        Vui lòng quét mã VietQR trên Cổng Cư Dân hoặc thanh toán trực tiếp cho Quản lý để hoàn tất hóa đơn sớm nhất.
                      </p>

                      <div style="text-align:center;margin:22px 0;">
                        <a href="{safeUrl}" style="display:inline-block;background-color:#0F766E;color:#FFFFFF;text-decoration:none;font-size:14px;font-weight:600;padding:13px 28px;border-radius:8px;">
                          Mở hóa đơn &amp; thanh toán ngay
                        </a>
                      </div>
                    </td>
                  </tr>
                  <tr>
                    <td style="padding:16px 28px;border-top:1px solid #EBF1F0;font-size:11px;color:#647F7D;text-align:center;">
                      Nếu bạn đã hoàn tất chuyển khoản, vui lòng bỏ qua thông báo này. Email gửi tự động từ Nhà Trọ Chị Lan (MBHMS).
                    </td>
                  </tr>
                </table>
              </td>
            </tr>
          </table>
        </body>
        </html>
        """;

        return (subject, html);
    }

    public static (string Subject, string HtmlBody) BuildTicketUpdatedEmail(
        string recipientName,
        string ticketCode,
        string title,
        string roomNumber,
        string buildingName,
        string statusLabel,
        string actionUrl)
    {
        var safeName = WebUtility.HtmlEncode(recipientName);
        var safeCode = WebUtility.HtmlEncode(ticketCode);
        var safeTitle = WebUtility.HtmlEncode(title);
        var safeRoom = WebUtility.HtmlEncode(roomNumber);
        var safeBuilding = WebUtility.HtmlEncode(buildingName);
        var safeStatus = WebUtility.HtmlEncode(statusLabel);
        var safeUrl = WebUtility.HtmlEncode(actionUrl);

        var subject = $"[MBHMS] Cập nhật sự cố {ticketCode}: {statusLabel}";
        var html = $"""
        <!DOCTYPE html>
        <html lang="vi">
        <head>
          <meta charset="UTF-8" />
          <meta name="viewport" content="width=device-width, initial-scale=1.0" />
          <title>{WebUtility.HtmlEncode(subject)}</title>
        </head>
        <body style="margin:0;padding:0;background-color:#F4F7F6;font-family:-apple-system,BlinkMacSystemFont,'Segoe UI',Roboto,Arial,sans-serif;color:#0D2422;">
          <table role="presentation" width="100%" cellspacing="0" cellpadding="0" style="padding:32px 16px;">
            <tr>
              <td align="center">
                <table role="presentation" width="100%" cellspacing="0" cellpadding="0" style="max-width:580px;background-color:#FFFFFF;border:1px solid #D9E4E2;border-radius:14px;overflow:hidden;">
                  <tr>
                    <td style="background-color:#0B2524;padding:24px 28px;">
                      <div style="font-size:18px;font-weight:700;color:#FFFFFF;letter-spacing:-0.01em;">Nhà Trọ Chị Lan · MBHMS</div>
                      <div style="font-size:12px;color:#99F6E4;margin-top:4px;">Cập nhật tiến độ xử lý sự cố</div>
                    </td>
                  </tr>
                  <tr>
                    <td style="padding:28px;">
                      <div style="display:inline-block;background-color:#F0FDFA;border:1px solid #99F6E4;color:#0F766E;font-size:12px;font-weight:700;padding:4px 12px;border-radius:999px;margin-bottom:12px;">
                        {safeStatus}
                      </div>
                      <h1 style="margin:0 0 10px 0;font-size:20px;line-height:1.35;color:#0D2422;">Phiếu sự cố {safeCode} đã cập nhật</h1>
                      <p style="margin:0 0 18px 0;font-size:14px;line-height:1.6;color:#334E4C;">
                        Xin chào <strong>{safeName}</strong>, Ban quản lý vừa cập nhật trạng thái phiếu báo cáo sự cố tại <strong>Phòng {safeRoom} · {safeBuilding}</strong>.
                      </p>

                      <div style="background-color:#F8FAFC;border:1px solid #E2E8F0;border-radius:10px;padding:16px 18px;margin-bottom:22px;">
                        <table role="presentation" width="100%" cellspacing="0" cellpadding="0" style="font-size:13px;">
                          <tr>
                            <td style="padding:6px 0;border-bottom:1px solid #E2E8F0;color:#64748B;">Mã phiếu</td>
                            <td align="right" style="padding:6px 0;border-bottom:1px solid #E2E8F0;font-weight:700;color:#0D2422;">{safeCode}</td>
                          </tr>
                          <tr>
                            <td style="padding:6px 0;border-bottom:1px solid #E2E8F0;color:#64748B;">Nội dung sự cố</td>
                            <td align="right" style="padding:6px 0;border-bottom:1px solid #E2E8F0;font-weight:600;color:#0D2422;">{safeTitle}</td>
                          </tr>
                          <tr>
                            <td style="padding:8px 0 0 0;color:#64748B;">Trạng thái mới</td>
                            <td align="right" style="padding:8px 0 0 0;font-weight:700;color:#0F766E;">{safeStatus}</td>
                          </tr>
                        </table>
                      </div>

                      <div style="text-align:center;margin:22px 0;">
                        <a href="{safeUrl}" style="display:inline-block;background-color:#0F766E;color:#FFFFFF;text-decoration:none;font-size:14px;font-weight:600;padding:13px 28px;border-radius:8px;">
                          Xem chi tiết sự cố
                        </a>
                      </div>
                    </td>
                  </tr>
                  <tr>
                    <td style="padding:16px 28px;border-top:1px solid #EBF1F0;font-size:11px;color:#647F7D;text-align:center;">
                      Email gửi tự động từ Nhà Trọ Chị Lan (MBHMS). Bạn có thể phản hồi trực tiếp trên Cổng Cư Dân.
                    </td>
                  </tr>
                </table>
              </td>
            </tr>
          </table>
        </body>
        </html>
        """;

        return (subject, html);
    }

    public static (string Subject, string HtmlBody) BuildBuildingBroadcastEmail(
        string recipientName,
        string buildingName,
        string title,
        string content,
        string senderName,
        DateTimeOffset sentAt,
        string actionUrl)
    {
        var safeName = WebUtility.HtmlEncode(recipientName);
        var safeBuilding = WebUtility.HtmlEncode(buildingName);
        var safeTitle = WebUtility.HtmlEncode(title);
        var safeSender = WebUtility.HtmlEncode(senderName);
        var safeUrl = WebUtility.HtmlEncode(actionUrl);
        var safeContentHtml = WebUtility.HtmlEncode(content)
            .Replace("\r\n", "\n")
            .Replace("\r", "\n")
            .Replace("\n", "<br />");
        var sentAtText = sentAt.ToOffset(TimeSpan.FromHours(7))
            .ToString("HH:mm 'ngày' dd/MM/yyyy", CultureInfo.InvariantCulture);

        var subject = $"[MBHMS] Thông báo {buildingName}: {title}";
        var html = $"""
        <!DOCTYPE html>
        <html lang="vi">
        <head>
          <meta charset="UTF-8" />
          <meta name="viewport" content="width=device-width, initial-scale=1.0" />
          <title>{WebUtility.HtmlEncode(subject)}</title>
        </head>
        <body style="margin:0;padding:0;background-color:#F4F7F6;font-family:-apple-system,BlinkMacSystemFont,'Segoe UI',Roboto,Arial,sans-serif;color:#0D2422;">
          <table role="presentation" width="100%" cellspacing="0" cellpadding="0" style="padding:32px 16px;">
            <tr>
              <td align="center">
                <table role="presentation" width="100%" cellspacing="0" cellpadding="0" style="max-width:580px;background-color:#FFFFFF;border:1px solid #D9E4E2;border-radius:14px;overflow:hidden;">
                  <tr>
                    <td style="background-color:#0B2524;padding:24px 28px;">
                      <div style="font-size:18px;font-weight:700;color:#FFFFFF;letter-spacing:-0.01em;">Nhà Trọ Chị Lan · MBHMS</div>
                      <div style="font-size:12px;color:#99F6E4;margin-top:4px;">Thông báo chung · {safeBuilding}</div>
                    </td>
                  </tr>
                  <tr>
                    <td style="padding:28px;">
                      <div style="display:inline-block;background-color:#F0FDFA;border:1px solid #99F6E4;color:#0F766E;font-size:12px;font-weight:700;padding:4px 12px;border-radius:999px;margin-bottom:12px;">
                        {safeBuilding}
                      </div>
                      <h1 style="margin:0 0 12px 0;font-size:20px;line-height:1.35;color:#0D2422;">{safeTitle}</h1>
                      <p style="margin:0 0 16px 0;font-size:14px;line-height:1.6;color:#334E4C;">
                        Xin chào <strong>{safeName}</strong>,
                      </p>
                      <div style="background-color:#F8FAFC;border:1px solid #E2E8F0;border-radius:10px;padding:16px 18px;margin-bottom:22px;font-size:14px;line-height:1.65;color:#0D2422;">
                        {safeContentHtml}
                      </div>
                      <p style="margin:0 0 20px 0;font-size:12px;color:#64748B;">
                        Người gửi: <strong>{safeSender}</strong> · Lúc {sentAtText} (UTC+7)
                      </p>
                      <div style="text-align:center;margin:22px 0;">
                        <a href="{safeUrl}" style="display:inline-block;background-color:#0F766E;color:#FFFFFF;text-decoration:none;font-size:14px;font-weight:600;padding:13px 28px;border-radius:8px;">
                          Mở Cổng Cư Dân
                        </a>
                      </div>
                    </td>
                  </tr>
                  <tr>
                    <td style="padding:16px 28px;border-top:1px solid #EBF1F0;font-size:11px;color:#647F7D;text-align:center;">
                      Thông báo chung gửi tự động từ Nhà Trọ Chị Lan (MBHMS).
                    </td>
                  </tr>
                </table>
              </td>
            </tr>
          </table>
        </body>
        </html>
        """;

        return (subject, html);
    }

    private static string FormatVnd(decimal amount)
    {
        return string.Format(CultureInfo.InvariantCulture, "{0:N0}", Math.Round(amount, 0, MidpointRounding.AwayFromZero))
            .Replace(",", ".") + "₫";
    }
}
