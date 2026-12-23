namespace MBHMS.Domain.Constants;

public static class BusinessRulesConstants
{
    // BR-01: Đơn giá điện sinh hoạt cố định (VNĐ / kWh)
    public const decimal ElectricityUnitPrice = 3500m;

    // FR-17: Ngưỡng cảnh báo điện tiêu thụ bất thường (> 200% trung bình 3 tháng gần nhất)
    public const decimal ElectricityAbnormalThresholdMultiplier = 2.0m;
    public const int ElectricityAbnormalHistoryMonths = 3;

    // BR-02: Đơn giá nước sinh hoạt khoán (VNĐ / người / tháng)
    public const decimal WaterUnitPricePerPerson = 100000m;

    // BR-03: Đơn giá dịch vụ Internet/Wifi cố định (VNĐ / người / tháng)
    public const decimal InternetUnitPricePerPerson = 50000m;

    // BR-04: Đơn giá thu gom rác cố định (VNĐ / phòng / tháng)
    public const decimal WasteUnitPricePerRoom = 20000m;

    // BR-05: Đơn giá giữ xe máy cố định (VNĐ / xe / tháng)
    public const decimal ParkingUnitPricePerVehicle = 100000m;

    // BR-06: Hệ số tiền đặt cọc mặc định (Bằng 1 tháng tiền phòng cơ bản)
    public const decimal DepositMonthsMultiplier = 1.0m;

    // BR-07: Ngày chốt và tự động sinh hóa đơn hàng tháng (00:00 Ngày 28)
    public const int InvoiceGenerationDay = 28;

    // BR-08: Hạn chót thanh toán hóa đơn (23:59 Ngày 05 của tháng kế tiếp)
    public const int InvoicePaymentDueDay = 5;

    // BR-10: Sức chứa tối đa theo từng loại phòng (1 / 2 / 4 người)
    public const int SingleRoomCapacity = 1;
    public const int DoubleRoomCapacity = 2;
    public const int FamilyRoomCapacity = 4;

    // FR-13: Nhắc hợp đồng sắp hết hạn trước 30 ngày lúc 08:00 hàng ngày (UTC+7)
    public const int ContractExpiryReminderDays = 30;
    public const int ContractExpiryReminderRunHour = 8;

    // BR-11: Số ngày báo trước tối thiểu khi chấm dứt hợp đồng để hoàn đủ 100% cọc
    public const int MinimumTerminationNoticeDays = 30;

    // BR-11: Tỷ lệ phạt trừ tiền cọc khi báo trước dưới 30 ngày (50%)
    public const decimal TerminationPenaltyRate = 0.50m;

    // BR-13: Độ dài chuẩn của Căn cước công dân duy nhất (12 chữ số)
    public const int CitizenIdLength = 12;

    // NFR-04 / NOTE-04: Bcrypt Work Factor (cost >= 11)
    public const int BcryptWorkFactor = 11;

    // NOTE-02: Ngưỡng khóa tài khoản tạm thời khi đăng nhập sai nhiều lần
    public const int MaxFailedLoginAttempts = 5;
    public const int AccountLockoutMinutes = 15;

    // NOTE-01: Thời lượng Access Token & Refresh Token (Remember Me)
    public const int DefaultAccessTokenMinutes = 60;
    public const int SessionRefreshTokenHours = 12;
    public const int RememberMeRefreshTokenDays = 14;

    // FR-44 / FR-46: Hạn sử dụng Token kích hoạt tài khoản & đặt lại mật khẩu
    public const int ActivationTokenExpiryHours = 24;
    public const int ResetPasswordTokenExpiryMinutes = 15;

    // FR-06 / FR-07 / FR-09 / FR-30 / NFR-06 / NOTE-06: Giới hạn ảnh phòng, ảnh CCCD, ảnh sự cố, PDF hợp đồng & Signed URL thời hạn ngắn (15 phút)
    public const int MaxRoomImagesCount = 5;
    public const long MaxRoomImageSizeBytes = 5L * 1024 * 1024;
    public const long MaxIdCardImageSizeBytes = 5L * 1024 * 1024;
    public const long MaxMeterPhotoSizeBytes = 5L * 1024 * 1024;
    public const int MaxTicketImagesCount = 3;
    public const long MaxTicketImageSizeBytes = 5L * 1024 * 1024;
    public const int TicketCloseWaitDays = 3;
    public const long MaxContractPdfSizeBytes = 10L * 1024 * 1024;
    public const int DefaultSignedUrlExpirySeconds = 900;
}
