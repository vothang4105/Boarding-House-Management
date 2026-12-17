namespace MBHMS.Domain.Exceptions;

public class ConflictException : DomainException
{
    public string? RuleCode { get; }

    public ConflictException(string message, string? ruleCode = null)
        : base(message)
    {
        RuleCode = ruleCode;
    }
}
