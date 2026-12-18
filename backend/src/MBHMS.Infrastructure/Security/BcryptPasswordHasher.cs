using MBHMS.Application.Common.Interfaces;
using MBHMS.Domain.Constants;

namespace MBHMS.Infrastructure.Security;

public class BcryptPasswordHasher : IPasswordHasher
{
    public string Hash(string password) => HashPassword(password);

    public bool Verify(string password, string passwordHash) => VerifyPassword(password, passwordHash);

    public static string HashPassword(string password)
    {
        if (string.IsNullOrEmpty(password))
            throw new ArgumentException("Mật khẩu không được để trống.", nameof(password));

        return BCrypt.Net.BCrypt.HashPassword(password, workFactor: BusinessRulesConstants.BcryptWorkFactor);
    }

    public static bool VerifyPassword(string password, string hashedPassword)
    {
        if (string.IsNullOrEmpty(password) || string.IsNullOrEmpty(hashedPassword))
            return false;

        try
        {
            return BCrypt.Net.BCrypt.Verify(password, hashedPassword);
        }
        catch
        {
            return false;
        }
    }
}
