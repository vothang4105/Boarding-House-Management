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
