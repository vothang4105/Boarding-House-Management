using System.Text.RegularExpressions;
using FluentValidation;
using MBHMS.Application.Features.Contracts.DTOs;
using MBHMS.Domain.Constants;

namespace MBHMS.Application.Features.Contracts.Validators;

public class CreateContractMemberInputValidator : AbstractValidator<CreateContractMemberInputDto>
{
    private const string CitizenIdPattern = @"^\d{12}$";
    private const string VietnamPhonePattern = @"^(0|\+84)\d{9}$";

    public CreateContractMemberInputValidator()
    {
        RuleFor(x => x.FullName)
            .NotEmpty().WithMessage("Họ và tên thành viên ở cùng không được để trống.")
            .MinimumLength(2).WithMessage("Họ và tên thành viên phải có ít nhất 2 ký tự.")
            .MaximumLength(150).WithMessage("Họ và tên thành viên không được vượt quá 150 ký tự.")
            .When(x => !x.TenantId.HasValue || !string.IsNullOrWhiteSpace(x.FullName));

        RuleFor(x => x.IdentityNumber)
            .Must(v => !string.IsNullOrWhiteSpace(v) && Regex.IsMatch(v.Trim(), CitizenIdPattern))
            .WithMessage($"Số CCCD của thành viên phải gồm đúng {BusinessRulesConstants.CitizenIdLength} chữ số.")
            .When(x => !string.IsNullOrWhiteSpace(x.IdentityNumber));

        RuleFor(x => x.PhoneNumber)
            .Must(v => !string.IsNullOrWhiteSpace(v) && Regex.IsMatch(v.Trim(), VietnamPhonePattern))
            .WithMessage("Số điện thoại thành viên không đúng chuẩn Việt Nam (10 chữ số bắt đầu bằng 0 hoặc +84).")
            .When(x => !string.IsNullOrWhiteSpace(x.PhoneNumber));

        RuleFor(x => x.Relationship)
            .MaximumLength(50).WithMessage("Quan hệ với đại diện không được vượt quá 50 ký tự.")
            .When(x => !string.IsNullOrWhiteSpace(x.Relationship));
    }
}

public class CreateContractRequestValidator : AbstractValidator<CreateContractRequestDto>
{
    public CreateContractRequestValidator()
    {
        RuleFor(x => x.RoomId)
            .NotEmpty().WithMessage("Vui lòng chọn phòng cho hợp đồng thuê.");

        RuleFor(x => x.RepresentativeTenantId)
            .NotEmpty().WithMessage("Hợp đồng bắt buộc phải có một khách thuê đại diện đứng tên.");

        RuleFor(x => x.StartDate)
            .NotEmpty().WithMessage("Vui lòng chọn ngày bắt đầu hợp đồng.");

        RuleFor(x => x.EndDate)
            .NotEmpty().WithMessage("Vui lòng chọn ngày kết thúc hợp đồng.")
            .GreaterThan(x => x.StartDate).WithMessage("Ngày kết thúc hợp đồng phải sau ngày bắt đầu.");

        RuleFor(x => x.MonthlyRent)
            .GreaterThan(0).WithMessage("Giá thuê hàng tháng phải lớn hơn 0₫.");

        RuleFor(x => x.DepositAmount)
            .GreaterThanOrEqualTo(0).WithMessage("Tiền đặt cọc không được nhỏ hơn 0₫.");

        RuleFor(x => x.VehicleCount)
            .GreaterThanOrEqualTo(0).WithMessage("Số lượng xe máy không được âm.")
            .LessThanOrEqualTo(20).WithMessage("Số lượng xe máy không hợp lệ.");

        RuleForEach(x => x.Members)
            .SetValidator(new CreateContractMemberInputValidator());
    }
}
