namespace MBHMS.Domain.Exceptions;

public class AccountLockedException : DomainException
{
    public DateTimeOffset LockoutEndAt { get; }
    public int RemainingMinutes { get; }

    public AccountLockedException(DateTimeOffset lockoutEndAt, int remainingMinutes)
        : base($"Tài khoản tạm khóa {remainingMinutes} phút do đăng nhập sai quá nhiều lần. Vui lòng thử lại sau.")
    {
        LockoutEndAt = lockoutEndAt;
        RemainingMinutes = remainingMinutes;
    }

    public AccountLockedException(string message, DateTimeOffset lockoutEndAt, int remainingMinutes)
        : base(message)
    {
        LockoutEndAt = lockoutEndAt;
        RemainingMinutes = remainingMinutes;
    }
}
