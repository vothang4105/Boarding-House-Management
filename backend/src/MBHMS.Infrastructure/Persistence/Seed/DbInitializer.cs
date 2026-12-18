using MBHMS.Application.Common.Interfaces;
using MBHMS.Domain.Common;
using MBHMS.Domain.Entities;
using MBHMS.Domain.Enums;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging;

namespace MBHMS.Infrastructure.Persistence.Seed;

public static class DbInitializer
{
    public static async Task SeedOwnerAsync(
        AppDbContext dbContext,
        IPasswordHasher passwordHasher,
        IDateTimeProvider dateTimeProvider,
        IConfiguration configuration,
        ILogger logger,
        CancellationToken cancellationToken = default)
    {
        try
        {
            if (!await dbContext.Database.CanConnectAsync(cancellationToken))
            {
                logger.LogWarning("Bỏ qua SeedOwnerAsync vì chưa kết nối được tới cơ sở dữ liệu PostgreSQL.");
                return;
            }

            var hasOwner = await dbContext.Users
                .IgnoreQueryFilters()
                .AnyAsync(u => !u.IsDeleted && u.Role == UserRole.Owner, cancellationToken);

            if (hasOwner)
                return;

            var ownerEmail = (configuration["Seed:OwnerEmail"] ?? "lan.owner@mbhms.vn").Trim().ToLowerInvariant();
            var ownerPassword = configuration["Seed:OwnerPassword"] ?? "Owner@2026!";
            var ownerName = configuration["Seed:OwnerFullName"] ?? "Nguyễn Thị Lan";
            var ownerPhone = configuration["Seed:OwnerPhoneNumber"] ?? "0909123456";

            var now = dateTimeProvider.NowOffset;
            var owner = new User
            {
                Id = Guid.CreateVersion7(),
                Email = ownerEmail,
                PasswordHash = passwordHasher.Hash(ownerPassword),
                FullName = ownerName,
                PhoneNumber = ownerPhone,
                Role = UserRole.Owner,
                IsActive = true,
                FailedLoginAttempts = 0,
                CreatedAt = now,
                UpdatedAt = now
            };

            await dbContext.Users.AddAsync(owner, cancellationToken);
            await dbContext.SaveChangesAsync(cancellationToken);

            logger.LogInformation("Đã khởi tạo tài khoản Chủ trọ mặc định ({Email}) thành công.", ownerEmail);
        }
        catch (Exception ex)
        {
            logger.LogWarning(ex, "Không thể chạy SeedOwnerAsync khi khởi động (có thể bảng chưa chạy migration).");
        }
    }
}
