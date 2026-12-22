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

public class UpsertInvoiceExtraFeeRequestValidator : AbstractValidator<UpsertInvoiceExtraFeeRequestDto>
{
    public UpsertInvoiceExtraFeeRequestValidator()
    {
        RuleFor(x => x.FeeName)
            .NotEmpty()
            .WithMessage("Tên khoản phụ thu không được để trống.")
            .MaximumLength(150)
            .WithMessage("Tên khoản phụ thu không được vượt quá 150 ký tự.");

        RuleFor(x => x.Amount)
            .NotEqual(0m)
            .WithMessage("Số tiền phụ thu hoặc giảm trừ phải khác 0.")
            .InclusiveBetween(-100_000_000m, 100_000_000m)
            .WithMessage("Số tiền phụ thu phải nằm trong khoảng từ -100.000.000 đến 100.000.000 VNĐ.")
            .Must(v => decimal.Truncate(v) == v)
            .WithMessage("Số tiền phụ thu phải là số nguyên đồng VNĐ.");

        RuleFor(x => x.Description)
            .MaximumLength(500)
            .When(x => !string.IsNullOrEmpty(x.Description))
            .WithMessage("Ghi chú không được vượt quá 500 ký tự.");
    }
}

public class SendInvoicesBatchRequestValidator : AbstractValidator<SendInvoicesBatchRequestDto>
{
    public SendInvoicesBatchRequestValidator()
    {
        RuleFor(x => x.BillingMonth)
            .NotEmpty()
            .WithMessage("Kỳ hóa đơn không được để trống.")
            .Matches(@"^\d{4}-(0[1-9]|1[0-2])$")
            .WithMessage("Kỳ hóa đơn phải đúng định dạng YYYY-MM.");
    }
}

public class MarkCashPaidRequestValidator : AbstractValidator<MarkCashPaidRequestDto>
{
    public MarkCashPaidRequestValidator()
    {
        RuleFor(x => x.Note)
            .MaximumLength(500)
            .When(x => !string.IsNullOrEmpty(x.Note))
            .WithMessage("Ghi chú thu tiền mặt không được vượt quá 500 ký tự.");
    }
}
