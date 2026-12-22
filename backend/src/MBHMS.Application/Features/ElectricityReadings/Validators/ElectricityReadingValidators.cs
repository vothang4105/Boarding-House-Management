using FluentValidation;
using MBHMS.Application.Features.ElectricityReadings.DTOs;

namespace MBHMS.Application.Features.ElectricityReadings.Validators;

public class UpsertElectricityReadingRequestValidator : AbstractValidator<UpsertElectricityReadingRequestDto>
{
    private const string BillingMonthPattern = @"^\d{4}-(0[1-9]|1[0-2])$";

    public UpsertElectricityReadingRequestValidator()
    {
        RuleFor(x => x.RoomId)
            .NotEmpty().WithMessage("Vui lòng chọn phòng cần ghi chỉ số điện.");

        RuleFor(x => x.BillingMonth)
            .NotEmpty().WithMessage("Vui lòng chọn kỳ tháng chốt điện.")
            .Matches(BillingMonthPattern).WithMessage("Kỳ tháng chốt điện phải có định dạng YYYY-MM hợp lệ.");

        RuleFor(x => x.NewIndex)
            .GreaterThanOrEqualTo(0).WithMessage("Chỉ số điện mới không được âm.");

        RuleFor(x => x.OldIndexOverride)
            .GreaterThanOrEqualTo(0)
            .When(x => x.OldIndexOverride.HasValue)
            .WithMessage("Chỉ số điện đầu kỳ không được âm.");
    }
}

public class SyncElectricityReadingItemValidator : AbstractValidator<SyncElectricityReadingItemDto>
{
    private const string BillingMonthPattern = @"^\d{4}-(0[1-9]|1[0-2])$";

    public SyncElectricityReadingItemValidator()
    {
        RuleFor(x => x.ClientSyncId)
            .NotEmpty().WithMessage("Thiếu mã định danh đồng bộ ClientSyncId.");

        RuleFor(x => x.RoomId)
            .NotEmpty().WithMessage("Vui lòng chọn phòng cần đồng bộ chỉ số điện.");

        RuleFor(x => x.BillingMonth)
            .NotEmpty().WithMessage("Vui lòng chọn kỳ tháng chốt điện.")
            .Matches(BillingMonthPattern).WithMessage("Kỳ tháng chốt điện phải có định dạng YYYY-MM hợp lệ.");

        RuleFor(x => x.NewIndex)
            .GreaterThanOrEqualTo(0).WithMessage("Chỉ số điện mới không được âm.");

        RuleFor(x => x.OldIndexOverride)
            .GreaterThanOrEqualTo(0)
            .When(x => x.OldIndexOverride.HasValue)
            .WithMessage("Chỉ số điện đầu kỳ không được âm.");
    }
}

public class SyncElectricityReadingsBatchRequestValidator : AbstractValidator<SyncElectricityReadingsBatchRequestDto>
{
    public const int MaxBatchSize = 100;

    public SyncElectricityReadingsBatchRequestValidator()
    {
        RuleFor(x => x.Readings)
            .NotNull().WithMessage("Danh sách chỉ số điện đồng bộ không được để trống.")
            .NotEmpty().WithMessage("Danh sách chỉ số điện đồng bộ phải có ít nhất 1 bản ghi.")
            .Must(list => list is null || list.Count <= MaxBatchSize)
            .WithMessage($"Mỗi lần đồng bộ chỉ chấp nhận tối đa {MaxBatchSize} bản ghi.");

        RuleForEach(x => x.Readings).SetValidator(new SyncElectricityReadingItemValidator());
    }
}

public class UpdateUtilityPricesRequestValidator : AbstractValidator<UpdateUtilityPricesRequestDto>
{
    private const decimal MaxReasonableUnitPrice = 10_000_000m;

    public UpdateUtilityPricesRequestValidator()
    {
        RuleFor(x => x.ElectricityUnitPrice)
            .InclusiveBetween(0m, MaxReasonableUnitPrice)
            .WithMessage("Đơn giá điện phải nằm trong khoảng từ 0 đến 10.000.000 VNĐ.")
            .Must(v => decimal.Truncate(v) == v)
            .WithMessage("Đơn giá điện phải là số nguyên VNĐ.");

        RuleFor(x => x.WaterUnitPricePerPerson)
            .InclusiveBetween(0m, MaxReasonableUnitPrice)
            .WithMessage("Đơn giá nước phải nằm trong khoảng từ 0 đến 10.000.000 VNĐ.")
            .Must(v => decimal.Truncate(v) == v)
            .WithMessage("Đơn giá nước phải là số nguyên VNĐ.");

        RuleFor(x => x.InternetUnitPricePerPerson)
            .InclusiveBetween(0m, MaxReasonableUnitPrice)
            .WithMessage("Đơn giá Internet phải nằm trong khoảng từ 0 đến 10.000.000 VNĐ.")
            .Must(v => decimal.Truncate(v) == v)
            .WithMessage("Đơn giá Internet phải là số nguyên VNĐ.");

        RuleFor(x => x.WasteUnitPricePerRoom)
            .InclusiveBetween(0m, MaxReasonableUnitPrice)
            .WithMessage("Đơn giá thu gom rác phải nằm trong khoảng từ 0 đến 10.000.000 VNĐ.")
            .Must(v => decimal.Truncate(v) == v)
            .WithMessage("Đơn giá thu gom rác phải là số nguyên VNĐ.");

        RuleFor(x => x.ParkingUnitPricePerVehicle)
            .InclusiveBetween(0m, MaxReasonableUnitPrice)
            .WithMessage("Đơn giá giữ xe phải nằm trong khoảng từ 0 đến 10.000.000 VNĐ.")
            .Must(v => decimal.Truncate(v) == v)
            .WithMessage("Đơn giá giữ xe phải là số nguyên VNĐ.");
    }
}
