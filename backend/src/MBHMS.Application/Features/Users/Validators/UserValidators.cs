using FluentValidation;
using MBHMS.Application.Features.Users.DTOs;

namespace MBHMS.Application.Features.Users.Validators;

public class CreateManagerRequestValidator : AbstractValidator<CreateManagerRequestDto>
{
    public CreateManagerRequestValidator()
    {
        RuleFor(x => x.FullName)
            .NotEmpty().WithMessage("Vui lòng nhập họ và tên quản lý.")
            .MaximumLength(150).WithMessage("Họ và tên không được vượt quá 150 ký tự.");

        RuleFor(x => x.Email)
            .NotEmpty().WithMessage("Vui lòng nhập địa chỉ email.")
            .EmailAddress().WithMessage("Địa chỉ email không đúng định dạng.")
            .MaximumLength(255).WithMessage("Địa chỉ email không được vượt quá 255 ký tự.");

        RuleFor(x => x.PhoneNumber)
            .NotEmpty().WithMessage("Vui lòng nhập số điện thoại.")
            .Matches(@"^0\d{9,10}$").WithMessage("Số điện thoại Việt Nam phải bắt đầu bằng số 0 và có 10–11 chữ số.");

        RuleFor(x => x.InitialPassword)
            .NotEmpty().WithMessage("Vui lòng nhập mật khẩu khởi tạo.")
            .MinimumLength(8).WithMessage("Mật khẩu khởi tạo phải có ít nhất 8 ký tự.")
            .MaximumLength(128).WithMessage("Mật khẩu không được vượt quá 128 ký tự.");
    }
}

public class UpdateManagerRequestValidator : AbstractValidator<UpdateManagerRequestDto>
{
    public UpdateManagerRequestValidator()
    {
        RuleFor(x => x.FullName)
            .NotEmpty().WithMessage("Vui lòng nhập họ và tên quản lý.")
            .MaximumLength(150).WithMessage("Họ và tên không được vượt quá 150 ký tự.");

        RuleFor(x => x.PhoneNumber)
            .NotEmpty().WithMessage("Vui lòng nhập số điện thoại.")
            .Matches(@"^0\d{9,10}$").WithMessage("Số điện thoại Việt Nam phải bắt đầu bằng số 0 và có 10–11 chữ số.");
    }
}

public class ProvisionTenantAccountRequestValidator : AbstractValidator<ProvisionTenantAccountRequestDto>
{
    public ProvisionTenantAccountRequestValidator()
    {
        RuleFor(x => x.TenantId)
            .NotEmpty().WithMessage("Mã hồ sơ khách thuê không hợp lệ.");

        RuleFor(x => x.Email)
            .NotEmpty().WithMessage("Vui lòng nhập địa chỉ email nhận liên kết kích hoạt.")
            .EmailAddress().WithMessage("Địa chỉ email không đúng định dạng.")
            .MaximumLength(255).WithMessage("Địa chỉ email không được vượt quá 255 ký tự.");
    }
}

public class UpdateProfileRequestValidator : AbstractValidator<UpdateProfileRequestDto>
{
    public UpdateProfileRequestValidator()
    {
        RuleFor(x => x.FullName)
            .NotEmpty().WithMessage("Vui lòng nhập họ và tên.")
            .MaximumLength(150).WithMessage("Họ và tên không được vượt quá 150 ký tự.");

        RuleFor(x => x.PhoneNumber)
            .NotEmpty().WithMessage("Vui lòng nhập số điện thoại.")
            .Matches(@"^0\d{9,10}$").WithMessage("Số điện thoại Việt Nam phải bắt đầu bằng số 0 và có 10–11 chữ số.");
    }
}

public class ChangePasswordRequestValidator : AbstractValidator<ChangePasswordRequestDto>
{
    public ChangePasswordRequestValidator()
    {
        RuleFor(x => x.CurrentPassword)
            .NotEmpty().WithMessage("Vui lòng nhập mật khẩu hiện tại.");

        RuleFor(x => x.NewPassword)
            .NotEmpty().WithMessage("Vui lòng nhập mật khẩu mới.")
            .MinimumLength(8).WithMessage("Mật khẩu mới phải có ít nhất 8 ký tự.")
            .MaximumLength(128).WithMessage("Mật khẩu mới không được vượt quá 128 ký tự.");

        RuleFor(x => x.ConfirmPassword)
            .NotEmpty().WithMessage("Vui lòng xác nhận mật khẩu mới.")
            .Equal(x => x.NewPassword).WithMessage("Mật khẩu xác nhận không khớp.");
    }
}
