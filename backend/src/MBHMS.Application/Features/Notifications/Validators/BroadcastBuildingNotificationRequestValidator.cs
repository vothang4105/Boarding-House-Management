using FluentValidation;
using MBHMS.Application.Features.Notifications.DTOs;

namespace MBHMS.Application.Features.Notifications.Validators;

public class BroadcastBuildingNotificationRequestValidator : AbstractValidator<BroadcastBuildingNotificationRequestDto>
{
    public BroadcastBuildingNotificationRequestValidator()
    {
        RuleFor(x => x.BuildingId)
            .NotEmpty()
            .WithMessage("Vui lòng chọn dãy trọ cần gửi thông báo.");

        RuleFor(x => x.Title)
            .NotEmpty()
            .WithMessage("Vui lòng nhập tiêu đề thông báo.")
            .MaximumLength(200)
            .WithMessage("Tiêu đề thông báo không vượt quá 200 ký tự.");

        RuleFor(x => x.Content)
            .NotEmpty()
            .WithMessage("Vui lòng nhập nội dung thông báo.")
            .MaximumLength(2000)
            .WithMessage("Nội dung thông báo không vượt quá 2000 ký tự.");
    }
}
