using System.Net;
using System.Text.RegularExpressions;
using MBHMS.Application.Common.Interfaces;
using MBHMS.Application.Features.Auth.DTOs;
using MBHMS.Application.Features.Auth.Validators;
using MBHMS.Application.Features.Buildings.DTOs;
using MBHMS.Application.Features.Buildings.Validators;
using MBHMS.Application.Features.Contracts.DTOs;
using MBHMS.Application.Features.Contracts.Validators;
using MBHMS.Application.Features.Rooms.DTOs;
using MBHMS.Application.Features.Rooms.Validators;
using MBHMS.Application.Features.Tenants.DTOs;
using MBHMS.Application.Features.Tenants.Validators;
using MBHMS.Application.Features.Users.DTOs;
using MBHMS.Application.Features.Users.Validators;
using MBHMS.Domain.Common;
using MBHMS.Domain.Constants;
using MBHMS.Domain.Entities;
using MBHMS.Domain.Enums;
using MBHMS.Domain.Exceptions;
using MBHMS.Infrastructure.Persistence;
using MBHMS.Infrastructure.Persistence.Interceptors;
using MBHMS.Infrastructure.Security;
using MBHMS.Infrastructure.Services;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging.Abstractions;
using Xunit;

namespace MBHMS.UnitTests.Integration;

/// <summary>
/// Kiểm thử tích hợp xuyên luồng toàn bộ Sprint 1 (Ngày 26–34):
/// Auth/JWT/Lockout -> Manager RBAC (BR-14) -> Building & Room (BR-10) -> Tenant (BR-13)
/// -> Contract Create/Activate (FR-08, FR-12) -> PDF Signed URL (FR-09, FR-14, NFR-06)
/// -> Expiry Reminder (FR-13) -> Renewal Chain (FR-10) -> Early Termination (FR-11, BR-11) -> AuditLogs (NFR-11).
/// </summary>
public class Sprint1EndToEndLifecycleTests
{
    private sealed class FakeClock : IDateTimeProvider
    {
        public DateTimeOffset Current { get; set; } = new(2026, 12, 24, 9, 0, 0, TimeSpan.FromHours(7));
        public DateTime Now => Current.DateTime;
        public DateTimeOffset NowOffset => Current;
        public DateTime UtcNow => Current.UtcDateTime;
        public DateOnly Today => DateOnly.FromDateTime(Current.DateTime);
    }

    private sealed class SwitchableUserService : ICurrentUserService
    {
        public Guid? UserId { get; set; }
        public string? Email { get; set; }
        public UserRole? Role { get; set; }
        public IReadOnlyList<Guid> AssignedBuildingIds { get; set; } = Array.Empty<Guid>();
        public bool IsAuthenticated => UserId.HasValue && Role.HasValue;
        public bool IsOwner => IsAuthenticated && Role == UserRole.Owner;
        public bool IsManager => IsAuthenticated && Role == UserRole.Manager;
        public bool IsTenant => IsAuthenticated && Role == UserRole.Tenant;

        public void Impersonate(Guid id, string email, UserRole role, params Guid[] buildingIds)
        {
            UserId = id;
            Email = email;
            Role = role;
            AssignedBuildingIds = buildingIds;
        }
    }

    private sealed class InMemoryEmailService : IEmailService
    {
        public List<(string To, string Subject, string Body)> Sent { get; } = new();

        public Task SendEmailAsync(string to, string subject, string body, bool isHtml = true, CancellationToken cancellationToken = default)
        {
            Sent.Add((to, subject, body));
            return Task.CompletedTask;
        }

        public Task SendEmailWithAttachmentAsync(string to, string subject, string body, byte[] attachmentBytes, string attachmentFileName, CancellationToken cancellationToken = default)
            => SendEmailAsync(to, subject, body, true, cancellationToken);
    }

    private sealed class InMemoryStorageService : IStorageService
    {
        public List<(string Bucket, string Key)> PrivateUploads { get; } = new();
        public List<(string Bucket, string Key)> PublicUploads { get; } = new();

        public Task<string> UploadPublicFileAsync(string bucketName, string fileName, Stream content, string contentType, CancellationToken cancellationToken = default)
        {
            PublicUploads.Add((bucketName, fileName));
            return Task.FromResult($"https://demo.supabase.co/storage/v1/object/public/{bucketName}/{fileName}");
        }

        public Task<string> UploadPrivateFileAsync(string bucketName, string fileName, Stream content, string contentType, CancellationToken cancellationToken = default)
        {
            PrivateUploads.Add((bucketName, fileName));
            return Task.FromResult(fileName);
        }

        public Task<string> GetSignedUrlAsync(string bucketName, string fileName, int expirySeconds = 900, CancellationToken cancellationToken = default)
            => Task.FromResult($"https://demo.supabase.co/storage/v1/object/sign/{bucketName}/{fileName}?exp={expirySeconds}");

        public Task DeleteFileAsync(string bucketName, string fileName, CancellationToken cancellationToken = default)
            => Task.CompletedTask;
    }

    private sealed class Sprint1Harness : IAsyncDisposable
    {
        public FakeClock Clock { get; } = new();
        public SwitchableUserService CurrentUser { get; } = new();
        public InMemoryEmailService Email { get; } = new();
        public InMemoryStorageService Storage { get; } = new();
        public BcryptPasswordHasher Hasher { get; } = new();
        public IConfiguration Configuration { get; }
        public JwtTokenService Jwt { get; }
        public AppDbContext Db { get; }

        public AuthService Auth { get; }
        public UserService Users { get; }
        public BuildingService Buildings { get; }
        public RoomService Rooms { get; }
        public TenantService Tenants { get; }
        public ContractService Contracts { get; }
        public ContractExpiryReminderService ExpiryReminders { get; }

        public User Owner { get; private set; } = null!;

        public Sprint1Harness(string dbName)
        {
            Configuration = new ConfigurationBuilder()
                .AddInMemoryCollection(new Dictionary<string, string?>
                {
                    ["Jwt:Secret"] = "mbhms_integration_test_jwt_secret_key_must_be_at_least_32_chars!",
                    ["Jwt:Issuer"] = "MBHMS.WebApi",
                    ["Jwt:Audience"] = "MBHMS.Client",
                    ["App:FrontendUrl"] = "https://mbhms.vercel.app",
                    ["Supabase:Storage:PublicRoomsBucket"] = "public-rooms",
                    ["Supabase:Storage:PrivateDocumentsBucket"] = "private-documents"
                })
                .Build();

            Jwt = new JwtTokenService(Configuration, Clock);

            var options = new DbContextOptionsBuilder<AppDbContext>()
                .UseInMemoryDatabase(dbName)
                .Options;

            var auditable = new AuditableEntitySaveChangesInterceptor(Clock, CurrentUser);
            var auditLog = new AuditLogSaveChangesInterceptor(Clock, CurrentUser);
            Db = new AppDbContext(options, auditable, CurrentUser, auditLog);

            Auth = new AuthService(
                Db,
                Hasher,
                Jwt,
                Clock,
                Email,
                Configuration,
                new LoginRequestValidator(),
                new ActivateAccountRequestValidator(),
                new ForgotPasswordRequestValidator(),
                new ResetPasswordRequestValidator(),
                NullLogger<AuthService>.Instance);

            Users = new UserService(
                Db,
                CurrentUser,
                Hasher,
                Jwt,
                Clock,
                Email,
                Configuration,
                new CreateManagerRequestValidator(),
                new UpdateManagerRequestValidator(),
                new ProvisionTenantAccountRequestValidator(),
                new UpdateProfileRequestValidator(),
                new ChangePasswordRequestValidator());

            Buildings = new BuildingService(
                Db,
                new CreateBuildingRequestValidator(),
                new UpdateBuildingRequestValidator());

            Rooms = new RoomService(
                Db,
                CurrentUser,
                Storage,
                Clock,
                Configuration,
                new CreateRoomRequestValidator(),
                new UpdateRoomRequestValidator(),
                new UpdateRoomStatusRequestValidator());

            Tenants = new TenantService(
                Db,
                CurrentUser,
                Storage,
                Configuration,
                new CreateTenantRequestValidator(Clock),
                new UpdateTenantRequestValidator(Clock));

            Contracts = new ContractService(
                Db,
                CurrentUser,
                Storage,
                Configuration,
                new CreateContractRequestValidator(),
                new RenewContractRequestValidator(),
                new TerminateContractRequestValidator());

            ExpiryReminders = new ContractExpiryReminderService(
                Db,
                CurrentUser,
                Clock,
                Email,
                Configuration,
                NullLogger<ContractExpiryReminderService>.Instance);
        }

        public async Task SeedOwnerAsync()
        {
            Owner = new User
            {
                Id = Guid.CreateVersion7(),
                FullName = "Chị Lan Chủ Trọ",
                Email = "owner@mbhms.vn",
                PasswordHash = Hasher.Hash("Owner@2026!"),
                PhoneNumber = "0909000001",
                Role = UserRole.Owner,
                IsActive = true
            };

            Db.Users.Add(Owner);
            await Db.SaveChangesAsync();
            CurrentUser.Impersonate(Owner.Id, Owner.Email, UserRole.Owner);
        }

        public ValueTask DisposeAsync() => Db.DisposeAsync();
    }

    [Fact]
    public async Task OnboardingToTenantPdfRead_FullLifecycle_SucceedsAndWritesAuditLogs()
    {
        await using var h = new Sprint1Harness(nameof(OnboardingToTenantPdfRead_FullLifecycle_SucceedsAndWritesAuditLogs));
        await h.SeedOwnerAsync();

        // 1. Owner tạo Dãy A & Phòng Đôi A101 (BR-10: tối đa 2 người)
        var buildingA = await h.Buildings.CreateBuildingAsync(h.Owner.Id, new CreateBuildingRequestDto
        {
            Name = "Dãy A - Lan Anh",
            Address = "12 Đường 6, Thủ Đức",
            TotalRooms = 12
        });
        var roomA101 = await h.Rooms.CreateRoomAsync(new CreateRoomRequestDto
        {
            BuildingId = buildingA.Id,
            RoomNumber = "A101",
            RoomType = "DOUBLE",
            AreaSquareMeters = 24,
            BasePrice = 3000000m,
            MaxOccupants = 2,
            Status = "EMPTY"
        });

        // 2. Owner tạo Manager A phân công phụ trách Dãy A (FR-47, BR-14)
        var managerA = await h.Users.CreateManagerAsync(h.Owner.Id, new CreateManagerRequestDto
        {
            FullName = "Trần Quản Lý A",
            Email = "managerA@mbhms.vn",
            PhoneNumber = "0911111111",
            InitialPassword = "Manager@2026!",
            BuildingIds = new[] { buildingA.Id }
        });

        // 3. Manager A đăng nhập và nhận đúng claims BuildingIds (FR-45, BR-14)
        var managerSession = await h.Auth.LoginAsync(new LoginRequestDto
        {
            Email = "managerA@mbhms.vn",
            Password = "Manager@2026!",
            RememberMe = false
        });
        Assert.Contains(buildingA.Id, managerSession.Response.User.BuildingIds);
        h.CurrentUser.Impersonate(managerA.Id, managerA.Email, UserRole.Manager, buildingA.Id);

        // 4. Manager A tạo hồ sơ Khách thuê (FR-07, BR-13)
        var tenant = await h.Tenants.CreateTenantAsync(new CreateTenantRequestDto
        {
            FullName = "Nguyễn Văn Minh",
            IdentityNumber = "079201001234",
            PhoneNumber = "0988776655",
            Email = "minh.tenant@mbhms.vn"
        });

        // 5. Manager A lập & kích hoạt Hợp đồng có 1 người ở cùng -> tổng 2/2 người (FR-08, FR-12, BR-10)
        var contract = await h.Contracts.CreateContractAsync(new CreateContractRequestDto
        {
            RoomId = roomA101.Id,
            RepresentativeTenantId = tenant.Id,
            StartDate = new DateOnly(2026, 12, 24),
            EndDate = new DateOnly(2027, 12, 23),
            MonthlyRent = 3000000m,
            DepositAmount = 3000000m,
            VehicleCount = 2,
            ActivateImmediately = true,
            Members = new List<CreateContractMemberInputDto>
            {
                new() { FullName = "Lê Thành Đạt", IdentityNumber = "079201005678", Relationship = "Bạn cùng phòng" }
            }
        });
        Assert.Equal("ACTIVE", contract.Status);
        Assert.Equal("OCCUPIED", contract.Room.RoomStatus);

        // 6. Manager A cấp tài khoản Khách thuê & gửi email kích hoạt (FR-44)
        var provisioned = await h.Users.ProvisionTenantAccountAsync(new ProvisionTenantAccountRequestDto
        {
            TenantId = tenant.Id,
            Email = "minh.tenant@mbhms.vn"
        });
        Assert.True(provisioned.ActivationEmailSent);

        var tenantUserInDb = await h.Db.Users.IgnoreQueryFilters().FirstAsync(u => u.Id == provisioned.UserId);
        Assert.False(tenantUserInDb.IsActive);
        Assert.False(string.IsNullOrWhiteSpace(tenantUserInDb.ActivationToken));

        // 7. Khách thuê bấm link trong Email kích hoạt để đặt mật khẩu & đăng nhập thành công (FR-44, FR-45)
        var activationEmail = Assert.Single(h.Email.Sent, e => e.To == "minh.tenant@mbhms.vn");
        var tokenMatch = Regex.Match(activationEmail.Body, @"token=([^""&<\s]+)");
        Assert.True(tokenMatch.Success);
        var rawActivationToken = Uri.UnescapeDataString(WebUtility.HtmlDecode(tokenMatch.Groups[1].Value));
        Assert.NotEqual(rawActivationToken, tenantUserInDb.ActivationToken); // Token trong DB phải ở dạng hash

        await h.Auth.ActivateAccountAsync(new ActivateAccountRequestDto
        {
            ActivationToken = rawActivationToken,
            NewPassword = "Tenant@2026!",
            ConfirmPassword = "Tenant@2026!"
        });
        var tenantLogin = await h.Auth.LoginAsync(new LoginRequestDto
        {
            Email = "minh.tenant@mbhms.vn",
            Password = "Tenant@2026!",
            RememberMe = true
        });
        Assert.Equal("TENANT", tenantLogin.Response.User.Role);

        // 8. Manager A tải PDF hợp đồng đã ký vào private-documents (FR-09, NFR-06)
        await h.Contracts.UploadContractPdfAsync(contract.Id, new ContractPdfUploadItem
        {
            FileName = "hop-dong-a101.pdf",
            ContentType = "application/pdf",
            Length = 10240,
            Content = new MemoryStream(new byte[64])
        });

        // 9. Khách thuê xem hợp đồng của chính mình & lấy Signed URL PDF 900s (FR-14, NFR-06)
        h.CurrentUser.Impersonate(provisioned.UserId, "minh.tenant@mbhms.vn", UserRole.Tenant);
        var tenantContracts = await h.Contracts.GetContractsAsync(new ContractListQueryDto());
        var onlyContract = Assert.Single(tenantContracts.Items);
        Assert.Equal(contract.Id, onlyContract.Id);

        var pdfSigned = await h.Contracts.GetContractPdfSignedUrlAsync(contract.Id);
        Assert.Equal(BusinessRulesConstants.DefaultSignedUrlExpirySeconds, pdfSigned.ExpiresInSeconds);
        Assert.Contains("private-documents", pdfSigned.SignedPdfUrl);

        // 10. Kiểm chứng phân quyền AuditLogs (Tenant không được đọc) & Owner thấy đủ INSERT khi tạo HĐ + UPDATE khi tải PDF (NFR-05, NFR-11)
        var tenantVisibleAudits = await h.Db.AuditLogs.ToListAsync();
        Assert.Empty(tenantVisibleAudits);

        h.CurrentUser.Impersonate(h.Owner.Id, h.Owner.Email, UserRole.Owner);
        var audits = await h.Db.AuditLogs
            .Where(a => a.EntityName == nameof(Contract) && a.EntityId == contract.Id)
            .ToListAsync();
        Assert.Contains(audits, a => a.Action == AuditAction.Insert);
        Assert.Contains(audits, a => a.Action == AuditAction.Update);
    }

    [Fact]
    public async Task ExpiryReminderToRenewalChain_FullLifecycle_StopsRemindingAfterRenewal()
    {
        await using var h = new Sprint1Harness(nameof(ExpiryReminderToRenewalChain_FullLifecycle_StopsRemindingAfterRenewal));
        await h.SeedOwnerAsync();

        var building = await h.Buildings.CreateBuildingAsync(h.Owner.Id, new CreateBuildingRequestDto
        {
            Name = "Dãy A",
            Address = "12 Đường 6",
            TotalRooms = 8
        });
        var room = await h.Rooms.CreateRoomAsync(new CreateRoomRequestDto
        {
            BuildingId = building.Id,
            RoomNumber = "A202",
            RoomType = "DOUBLE",
            AreaSquareMeters = 22,
            BasePrice = 2800000m,
            MaxOccupants = 2,
            Status = "EMPTY"
        });
        var tenant = await h.Tenants.CreateTenantAsync(new CreateTenantRequestDto
        {
            FullName = "Phạm Quốc Huy",
            IdentityNumber = "079201009911",
            PhoneNumber = "0905556666",
            Email = "huy.tenant@mbhms.vn"
        });

        // Hợp đồng sắp hết hạn sau đúng 20 ngày
        var oldContract = await h.Contracts.CreateContractAsync(new CreateContractRequestDto
        {
            RoomId = room.Id,
            RepresentativeTenantId = tenant.Id,
            StartDate = h.Clock.Today.AddMonths(-11),
            EndDate = h.Clock.Today.AddDays(20),
            MonthlyRent = 2800000m,
            DepositAmount = 2800000m,
            VehicleCount = 1,
            ActivateImmediately = true,
            Members = new List<CreateContractMemberInputDto>
            {
                new() { FullName = "Trần Hoàng Long", Relationship = "Em trai" }
            }
        });

        // 1. Job nhắc hết hạn phát hiện hợp đồng & tạo thông báo + email (FR-13)
        var firstScan = await h.ExpiryReminders.ProcessExpiringContractsAsync();
        Assert.Equal(1, firstScan.ScannedContracts);
        Assert.Equal(1, firstScan.NotificationsCreated);
        Assert.Equal(1, firstScan.EmailsSent);

        // 2. Chạy lại ngay lập tức -> Idempotent (không spam)
        var secondScan = await h.ExpiryReminders.ProcessExpiringContractsAsync();
        Assert.Equal(0, secondScan.NotificationsCreated);
        Assert.Equal(1, secondScan.SkippedDuplicates);

        // 3. Owner gia hạn hợp đồng nối tiếp (FR-10)
        var renewed = await h.Contracts.RenewContractAsync(oldContract.Id, new RenewContractRequestDto
        {
            NewStartDate = oldContract.EndDate.AddDays(1),
            NewEndDate = oldContract.EndDate.AddYears(1),
            NewMonthlyRent = 3000000m,
            NewDepositAmount = 2800000m,
            VehicleCount = 1,
            CopyMembers = true
        });
        Assert.Equal(oldContract.Id, renewed.PreviousContractId);
        Assert.Single(renewed.Members);

        // 4. Sau khi gia hạn, danh sách sắp hết hạn và job nhắc không còn cảnh báo hợp đồng cũ nữa
        var expiringList = await h.ExpiryReminders.GetExpiringContractsAsync(30);
        Assert.Empty(expiringList);
        var thirdScan = await h.ExpiryReminders.ProcessExpiringContractsAsync();
        Assert.Equal(0, thirdScan.ScannedContracts);
    }

    [Fact]
    public async Task EarlyTerminationPenaltyToRoomReRent_FullLifecycle_Deducts50PercentAndFreesRoom()
    {
        await using var h = new Sprint1Harness(nameof(EarlyTerminationPenaltyToRoomReRent_FullLifecycle_Deducts50PercentAndFreesRoom));
        await h.SeedOwnerAsync();

        var building = await h.Buildings.CreateBuildingAsync(h.Owner.Id, new CreateBuildingRequestDto
        {
            Name = "Dãy B",
            Address = "34 Đường 8",
            TotalRooms = 6
        });
        var room = await h.Rooms.CreateRoomAsync(new CreateRoomRequestDto
        {
            BuildingId = building.Id,
            RoomNumber = "B101",
            RoomType = "SINGLE",
            AreaSquareMeters = 18,
            BasePrice = 2400000m,
            MaxOccupants = 1,
            Status = "EMPTY"
        });
        var tenant1 = await h.Tenants.CreateTenantAsync(new CreateTenantRequestDto
        {
            FullName = "Khách Cũ",
            IdentityNumber = "079201007701",
            PhoneNumber = "0907777701"
        });
        var tenant2 = await h.Tenants.CreateTenantAsync(new CreateTenantRequestDto
        {
            FullName = "Khách Mới",
            IdentityNumber = "079201007702",
            PhoneNumber = "0907777702"
        });

        var firstContract = await h.Contracts.CreateContractAsync(new CreateContractRequestDto
        {
            RoomId = room.Id,
            RepresentativeTenantId = tenant1.Id,
            StartDate = new DateOnly(2026, 6, 1),
            EndDate = new DateOnly(2027, 5, 31),
            MonthlyRent = 2400000m,
            DepositAmount = 2400000m,
            VehicleCount = 1,
            ActivateImmediately = true
        });

        // Chấm dứt sớm báo trước 15 ngày (< 30 ngày) -> BR-11 phạt 50% cọc (1.200.000đ) và trả phòng sang EMPTY
        var terminated = await h.Contracts.TerminateContractAsync(firstContract.Id, new TerminateContractRequestDto
        {
            NoticeDate = new DateOnly(2026, 12, 10),
            ActualEndDate = new DateOnly(2026, 12, 25),
            TerminationReason = "Chuyển nơi làm việc gấp",
            NextRoomStatus = "EMPTY"
        });
        Assert.True(terminated.PenaltyApplied);
        Assert.Equal(1200000m, terminated.ForfeitedAmount);
        Assert.Equal(1200000m, terminated.RefundedDepositAmount);
        Assert.Equal("EMPTY", terminated.RoomNewStatus);

        // Phòng đã trống -> cho phép lập ngay hợp đồng mới cho khách thứ 2
        var secondContract = await h.Contracts.CreateContractAsync(new CreateContractRequestDto
        {
            RoomId = room.Id,
            RepresentativeTenantId = tenant2.Id,
            StartDate = new DateOnly(2026, 12, 26),
            EndDate = new DateOnly(2027, 12, 25),
            MonthlyRent = 2500000m,
            DepositAmount = 2500000m,
            VehicleCount = 0,
            ActivateImmediately = true
        });
        Assert.Equal("ACTIVE", secondContract.Status);
        Assert.Equal("OCCUPIED", secondContract.Room.RoomStatus);
    }

    [Fact]
    public async Task CrossBuildingAndRoleSecurityMatrix_EnforcesBR14AndNFR05AcrossAllSprint1Services()
    {
        await using var h = new Sprint1Harness(nameof(CrossBuildingAndRoleSecurityMatrix_EnforcesBR14AndNFR05AcrossAllSprint1Services));
        await h.SeedOwnerAsync();

        var buildingA = await h.Buildings.CreateBuildingAsync(h.Owner.Id, new CreateBuildingRequestDto { Name = "Dãy A", Address = "Đường A", TotalRooms = 5 });
        var buildingB = await h.Buildings.CreateBuildingAsync(h.Owner.Id, new CreateBuildingRequestDto { Name = "Dãy B", Address = "Đường B", TotalRooms = 5 });

        var roomB = await h.Rooms.CreateRoomAsync(new CreateRoomRequestDto
        {
            BuildingId = buildingB.Id,
            RoomNumber = "B301",
            RoomType = "SINGLE",
            AreaSquareMeters = 20,
            BasePrice = 2600000m,
            MaxOccupants = 1,
            Status = "EMPTY"
        });
        var tenantB = await h.Tenants.CreateTenantAsync(new CreateTenantRequestDto
        {
            FullName = "Khách Dãy B",
            IdentityNumber = "079201008899",
            PhoneNumber = "0908888899"
        });
        var contractB = await h.Contracts.CreateContractAsync(new CreateContractRequestDto
        {
            RoomId = roomB.Id,
            RepresentativeTenantId = tenantB.Id,
            StartDate = new DateOnly(2026, 12, 1),
            EndDate = new DateOnly(2027, 11, 30),
            MonthlyRent = 2600000m,
            DepositAmount = 2600000m,
            VehicleCount = 0,
            ActivateImmediately = true
        });

        var managerA = await h.Users.CreateManagerAsync(h.Owner.Id, new CreateManagerRequestDto
        {
            FullName = "Quản Lý Dãy A",
            Email = "mgrA@mbhms.vn",
            PhoneNumber = "0901010101",
            InitialPassword = "Manager@2026!",
            BuildingIds = new[] { buildingA.Id }
        });

        // Chuyển sang Manager A (chỉ có quyền Dãy A) -> Mọi thao tác sang Dãy B đều phải bị chặn 403 / ẩn dữ liệu
        h.CurrentUser.Impersonate(managerA.Id, managerA.Email, UserRole.Manager, buildingA.Id);

        var visibleBuildings = await h.Buildings.GetBuildingsAsync();
        Assert.Single(visibleBuildings);
        Assert.Equal(buildingA.Id, visibleBuildings[0].Id);

        await Assert.ThrowsAsync<ForbiddenAccessException>(() => h.Rooms.GetRoomByIdAsync(roomB.Id));
        await Assert.ThrowsAsync<ForbiddenAccessException>(() => h.Contracts.GetContractByIdAsync(contractB.Id));
        await Assert.ThrowsAsync<ForbiddenAccessException>(() => h.Contracts.RenewContractAsync(contractB.Id, new RenewContractRequestDto
        {
            NewStartDate = new DateOnly(2027, 12, 1),
            NewEndDate = new DateOnly(2028, 11, 30),
            NewMonthlyRent = 2600000m,
            NewDepositAmount = 2600000m,
            VehicleCount = 0
        }));
        await Assert.ThrowsAsync<ForbiddenAccessException>(() => h.Contracts.TerminateContractAsync(contractB.Id, new TerminateContractRequestDto
        {
            NoticeDate = new DateOnly(2027, 1, 1),
            ActualEndDate = new DateOnly(2027, 2, 1),
            TerminationReason = "Chấm dứt trái phép dãy khác",
            NextRoomStatus = "EMPTY"
        }));

        // Chuyển sang Tenant bất kỳ -> bị chặn 403 trên đọc hợp đồng người khác và mọi thao tác ghi
        h.CurrentUser.Impersonate(Guid.NewGuid(), "other.tenant@mbhms.vn", UserRole.Tenant);
        await Assert.ThrowsAsync<ForbiddenAccessException>(() => h.Contracts.GetContractByIdAsync(contractB.Id));
        await Assert.ThrowsAsync<ForbiddenAccessException>(() => h.Tenants.CreateTenantAsync(new CreateTenantRequestDto
        {
            FullName = "Tenant Tự Tạo",
            IdentityNumber = "079201001199",
            PhoneNumber = "0901119999"
        }));
    }

    [Fact]
    public async Task AuthSecurityLifecycle_RememberMeLockoutAndBcrypt_EnforcesNotes01To04()
    {
        await using var h = new Sprint1Harness(nameof(AuthSecurityLifecycle_RememberMeLockoutAndBcrypt_EnforcesNotes01To04));
        await h.SeedOwnerAsync();

        // NOTE-04: Mật khẩu lưu dạng BCrypt hash khác plain-text & xác thực chuẩn
        Assert.StartsWith("$2", h.Owner.PasswordHash);
        Assert.True(h.Hasher.Verify("Owner@2026!", h.Owner.PasswordHash));

        // NOTE-01: RememberMe = true cấp Refresh Token 14 ngày & xoay vòng thành công
        var remembered = await h.Auth.LoginAsync(new LoginRequestDto
        {
            Email = h.Owner.Email,
            Password = "Owner@2026!",
            RememberMe = true
        });
        Assert.True(remembered.IsPersistent);
        Assert.True((remembered.RefreshTokenExpiresAt - h.Clock.NowOffset).TotalDays >= 13.9);

        var rotated = await h.Auth.RefreshAsync(remembered.RawRefreshToken);
        Assert.NotEqual(remembered.RawRefreshToken, rotated.RawRefreshToken);

        // NOTE-02: Nhập sai 5 lần liên tiếp -> khóa tạm thời 15 phút (AccountLockedException -> 423 Locked)
        for (var i = 0; i < BusinessRulesConstants.MaxFailedLoginAttempts - 1; i++)
        {
            await Assert.ThrowsAsync<UnauthorizedAccessException>(() => h.Auth.LoginAsync(new LoginRequestDto
            {
                Email = h.Owner.Email,
                Password = "WrongPassword@999"
            }));
        }

        await Assert.ThrowsAsync<AccountLockedException>(() => h.Auth.LoginAsync(new LoginRequestDto
        {
            Email = h.Owner.Email,
            Password = "WrongPassword@999"
        }));
    }
}
