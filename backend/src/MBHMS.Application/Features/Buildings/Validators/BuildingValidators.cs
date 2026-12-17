using FluentValidation;
using MBHMS.Application.Features.Buildings.DTOs;

namespace MBHMS.Application.Features.Buildings.Validators;

public class CreateBuildingRequestValidator : AbstractValidator<CreateBuildingRequestDto>
{
    public CreateBuildingRequestValidator()
    {
        RuleFor(x => x.Name)
            .NotEmpty().WithMessage("Vui lòng nhập tên dãy trọ.")
            .MaximumLength(100).WithMessage("Tên dãy trọ không được vượt quá 100 ký tự.");

        RuleFor(x => x.Address)
            .NotEmpty().WithMessage("Vui lòng nhập địa chỉ dãy trọ.")
            .MaximumLength(255).WithMessage("Địa chỉ không được vượt quá 255 ký tự.");

        RuleFor(x => x.TotalRooms)
            .GreaterThanOrEqualTo(0).WithMessage("Số lượng phòng quy hoạch phải lớn hơn hoặc bằng 0.")
            .LessThanOrEqualTo(500).WithMessage("Số lượng phòng quy hoạch không được vượt quá 500.");
    }
}

public class UpdateBuildingRequestValidator : AbstractValidator<UpdateBuildingRequestDto>
{
    public UpdateBuildingRequestValidator()
    {
        RuleFor(x => x.Name)
            .NotEmpty().WithMessage("Vui lòng nhập tên dãy trọ.")
            .MaximumLength(100).WithMessage("Tên dãy trọ không được vượt quá 100 ký tự.");

        RuleFor(x => x.Address)
            .NotEmpty().WithMessage("Vui lòng nhập địa chỉ dãy trọ.")
            .MaximumLength(255).WithMessage("Địa chỉ không được vượt quá 255 ký tự.");

        RuleFor(x => x.TotalRooms)
            .GreaterThanOrEqualTo(0).WithMessage("Số lượng phòng quy hoạch phải lớn hơn hoặc bằng 0.")
            .LessThanOrEqualTo(500).WithMessage("Số lượng phòng quy hoạch không được vượt quá 500.");
    }
}
