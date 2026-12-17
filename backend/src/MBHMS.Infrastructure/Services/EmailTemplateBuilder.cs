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
}
