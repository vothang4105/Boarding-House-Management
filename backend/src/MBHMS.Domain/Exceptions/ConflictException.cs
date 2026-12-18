namespace MBHMS.Domain.Exceptions;

public class ConflictException : DomainException
{
    public string? RuleCode { get; }
    public IReadOnlyDictionary<string, object?>? Details { get; }

    public ConflictException(
        string message,
        string? ruleCode = null,
        IReadOnlyDictionary<string, object?>? details = null)
        : base(message)
    {
        RuleCode = ruleCode;
        Details = details;
    }
}
