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

public class UpdateTicketStatusRequestValidator : AbstractValidator<UpdateTicketStatusRequestDto>
{
    private static readonly HashSet<string> AllowedStatuses = new(StringComparer.OrdinalIgnoreCase)
    {
        "NEW",
        "IN_PROGRESS",
        "INPROGRESS",
        "RESOLVED",
        "CLOSED"
    };

    public UpdateTicketStatusRequestValidator()
    {
        RuleFor(x => x.Status)
            .NotEmpty().WithMessage("Trạng thái sự cố không được để trống.")
            .Must(v => !string.IsNullOrWhiteSpace(v) && AllowedStatuses.Contains(v.Trim()))
            .WithMessage("Trạng thái sự cố phải thuộc: NEW, IN_PROGRESS, RESOLVED hoặc CLOSED.");
    }
}

public class CreateTicketCommentRequestValidator : AbstractValidator<CreateTicketCommentRequestDto>
{
    public CreateTicketCommentRequestValidator()
    {
        RuleFor(x => x.Content)
            .NotEmpty().WithMessage("Nội dung bình luận không được để trống.")
            .MaximumLength(1000).WithMessage("Nội dung bình luận tối đa 1000 ký tự.");
    }
}

public class RateTicketRequestValidator : AbstractValidator<RateTicketRequestDto>
{
    public RateTicketRequestValidator()
    {
        RuleFor(x => x.Rating)
            .InclusiveBetween((short)1, (short)5)
            .WithMessage("Điểm đánh giá phải nằm trong khoảng từ 1 đến 5 sao.");

        RuleFor(x => x.RatingComment)
            .MaximumLength(1000)
            .WithMessage("Nhận xét đánh giá tối đa 1000 ký tự.")
            .When(x => !string.IsNullOrWhiteSpace(x.RatingComment));
    }
}
