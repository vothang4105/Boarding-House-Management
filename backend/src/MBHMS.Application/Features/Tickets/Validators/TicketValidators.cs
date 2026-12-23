using FluentValidation;
using MBHMS.Application.Features.Tickets.DTOs;

namespace MBHMS.Application.Features.Tickets.Validators;

public class CreateTicketRequestValidator : AbstractValidator<CreateTicketRequestDto>
{
    private static readonly HashSet<string> AllowedSeverities = new(StringComparer.OrdinalIgnoreCase)
    {
        "LOW",
        "MEDIUM",
        "HIGH",
        "URGENT"
    };

    public CreateTicketRequestValidator()
    {
        RuleFor(x => x.Title)
            .NotEmpty().WithMessage("Tiêu đề sự cố không được để trống.")
            .MaximumLength(200).WithMessage("Tiêu đề sự cố tối đa 200 ký tự.");

        RuleFor(x => x.Description)
            .NotEmpty().WithMessage("Mô tả chi tiết sự cố không được để trống.")
            .MaximumLength(2000).WithMessage("Mô tả sự cố tối đa 2000 ký tự.");

        RuleFor(x => x.Severity)
            .NotEmpty().WithMessage("Mức độ khẩn cấp không được để trống.")
            .Must(v => !string.IsNullOrWhiteSpace(v) && AllowedSeverities.Contains(v.Trim()))
            .WithMessage("Mức độ khẩn cấp phải thuộc một trong các giá trị: LOW, MEDIUM, HIGH, URGENT.");
    }
}
