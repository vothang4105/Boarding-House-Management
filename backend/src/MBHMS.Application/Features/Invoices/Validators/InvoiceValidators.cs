using FluentValidation;
using MBHMS.Application.Features.Invoices.DTOs;

namespace MBHMS.Application.Features.Invoices.Validators;

public class GenerateMonthlyInvoicesRequestValidator : AbstractValidator<GenerateMonthlyInvoicesRequestDto>
{
    public GenerateMonthlyInvoicesRequestValidator()
    {
        RuleFor(x => x.BillingMonth)
            .NotEmpty()
            .WithMessage("Kỳ hóa đơn không được để trống.")
            .Matches(@"^\d{4}-(0[1-9]|1[0-2])$")
            .WithMessage("Kỳ hóa đơn phải đúng định dạng YYYY-MM.");
    }
}
