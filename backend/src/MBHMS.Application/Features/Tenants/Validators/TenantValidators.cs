using FluentValidation;
using MBHMS.Application.Features.Tenants.DTOs;
using MBHMS.Domain.Common;
using MBHMS.Domain.Constants;

namespace MBHMS.Application.Features.Tenants.Validators;

internal static class TenantValidationRules
{
    public const string CitizenIdPattern = @"^\d{12}$";
    public const string VietnamPhonePattern = @"^(0|\+84)\d{9}$";

    public static bool IsValidDateOfBirth(DateOnly? dob, IDateTimeProvider dateTimeProvider)
    {
        if (!dob.HasValue)
        {
            return true;
        }

        var today = dateTimeProvider.Today;
        return dob.Value < today && dob.Value.Year >= 1920;
    }
}

public class CreateTenantRequestValidator : AbstractValidator<CreateTenantRequestDto>
{
    public CreateTenantRequestValidator(IDateTimeProvider dateTimeProvider)
    {
        RuleFor(x => x.FullName)
            .NotEmpty().WithMessage("Họ và tên khách thuê không được để trống.")
            .MinimumLength(2).WithMessage("Họ và tên phải có ít nhất 2 ký tự.")
            .MaximumLength(150).WithMessage("Họ và tên không được vượt quá 150 ký tự.");

        RuleFor(x => x.IdentityNumber)
            .NotEmpty().WithMessage("Số CCCD không được để trống.")
            .Must(v => !string.IsNullOrWhiteSpace(v) && System.Text.RegularExpressions.Regex.IsMatch(v.Trim(), TenantValidationRules.CitizenIdPattern))
            .WithMessage($"Số CCCD phải gồm đúng {BusinessRulesConstants.CitizenIdLength} chữ số.");

        RuleFor(x => x.PhoneNumber)
            .NotEmpty().WithMessage("Số điện thoại không được để trống.")
            .Must(v => !string.IsNullOrWhiteSpace(v) && System.Text.RegularExpressions.Regex.IsMatch(v.Trim(), TenantValidationRules.VietnamPhonePattern))
            .WithMessage("Số điện thoại không đúng chuẩn Việt Nam (10 chữ số bắt đầu bằng 0 hoặc +84).");

        RuleFor(x => x.Email)
            .MaximumLength(255).WithMessage("Địa chỉ email không được vượt quá 255 ký tự.")
            .EmailAddress().WithMessage("Địa chỉ email không đúng định dạng.")
            .When(x => !string.IsNullOrWhiteSpace(x.Email));

        RuleFor(x => x.DateOfBirth)
            .Must(dob => TenantValidationRules.IsValidDateOfBirth(dob, dateTimeProvider))
            .WithMessage("Ngày sinh phải nhỏ hơn ngày hiện tại và từ năm 1920 trở về sau.");

        RuleFor(x => x.PermanentAddress)
            .MaximumLength(255).WithMessage("Địa chỉ thường trú không được vượt quá 255 ký tự.")
            .When(x => !string.IsNullOrWhiteSpace(x.PermanentAddress));
    }
}

public class UpdateTenantRequestValidator : AbstractValidator<UpdateTenantRequestDto>
{
    public UpdateTenantRequestValidator(IDateTimeProvider dateTimeProvider)
    {
        RuleFor(x => x.FullName)
            .NotEmpty().WithMessage("Họ và tên khách thuê không được để trống.")
            .MinimumLength(2).WithMessage("Họ và tên phải có ít nhất 2 ký tự.")
            .MaximumLength(150).WithMessage("Họ và tên không được vượt quá 150 ký tự.");

        RuleFor(x => x.IdentityNumber)
            .NotEmpty().WithMessage("Số CCCD không được để trống.")
            .Must(v => !string.IsNullOrWhiteSpace(v) && System.Text.RegularExpressions.Regex.IsMatch(v.Trim(), TenantValidationRules.CitizenIdPattern))
            .WithMessage($"Số CCCD phải gồm đúng {BusinessRulesConstants.CitizenIdLength} chữ số.");

        RuleFor(x => x.PhoneNumber)
            .NotEmpty().WithMessage("Số điện thoại không được để trống.")
            .Must(v => !string.IsNullOrWhiteSpace(v) && System.Text.RegularExpressions.Regex.IsMatch(v.Trim(), TenantValidationRules.VietnamPhonePattern))
            .WithMessage("Số điện thoại không đúng chuẩn Việt Nam (10 chữ số bắt đầu bằng 0 hoặc +84).");

        RuleFor(x => x.Email)
            .MaximumLength(255).WithMessage("Địa chỉ email không được vượt quá 255 ký tự.")
            .EmailAddress().WithMessage("Địa chỉ email không đúng định dạng.")
            .When(x => !string.IsNullOrWhiteSpace(x.Email));

        RuleFor(x => x.DateOfBirth)
            .Must(dob => TenantValidationRules.IsValidDateOfBirth(dob, dateTimeProvider))
            .WithMessage("Ngày sinh phải nhỏ hơn ngày hiện tại và từ năm 1920 trở về sau.");

        RuleFor(x => x.PermanentAddress)
            .MaximumLength(255).WithMessage("Địa chỉ thường trú không được vượt quá 255 ký tự.")
            .When(x => !string.IsNullOrWhiteSpace(x.PermanentAddress));
    }
}
