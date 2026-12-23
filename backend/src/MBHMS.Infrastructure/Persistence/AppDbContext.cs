using MBHMS.Application.Common.Interfaces;
using MBHMS.Domain.Entities;
using MBHMS.Domain.Enums;
using MBHMS.Infrastructure.Persistence.Interceptors;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage.ValueConversion;

namespace MBHMS.Infrastructure.Persistence;

/// <summary>
/// DbContext chính của hệ thống MBHMS tích hợp EF Core Global Query Filters (BR-14, NFR-05, Soft Delete).
/// <para>
/// <b>QUY ĐỊNH BẮT BUỘC VỀ 4 TRƯỜNG HỢP DUY NHẤT ĐƯỢC PHÉP GỌI <c>.IgnoreQueryFilters()</c>:</b>
/// <list type="number">
/// <item>
/// <b>Kiểm tra trùng CCCD toàn hệ thống (BR-13):</b> Khi Manager Dãy A tạo hồ sơ khách thuê mới,
/// cần dùng <c>Tenants.IgnoreQueryFilters().Where(t =&gt; !t.IsDeleted &amp;&amp; t.IdentityNumber == cccd)</c>
/// để phát hiện nếu số CCCD 12 số đã tồn tại ở Dãy B hoặc Dãy C.
/// </item>
/// <item>
/// <b>Khu vực công khai của Guest (<c>/api/public/*</c> – UC-02):</b> Người dùng chưa đăng nhập
/// (<c>!IsAuthenticated</c>), bắt buộc lọc tường minh <c>!r.IsDeleted &amp;&amp; r.Status == RoomStatus.Empty</c>.
/// </item>
/// <item>
/// <b>Endpoint đối soát SePay Webhook (<c>POST /api/webhooks/sepay</c> – CR-01):</b> Request xác thực bằng
/// Header <c>Authorization: Apikey</c> (không có JWT user), dùng <c>.IgnoreQueryFilters()</c> kèm <c>!IsDeleted</c>
/// để khớp <c>Invoices.InvoiceCode</c> và chống ghi trùng <c>PaymentTransactions.ExternalTransactionId</c>.
/// </item>
/// <item>
/// <b>Background Jobs / Cronjobs:</b> Tác vụ tự động sinh 64 hóa đơn ngày 28 (FR-21), quét quá hạn sau ngày 05 (FR-28)
/// và nhắc hợp đồng sắp hết hạn trước 30 ngày (FR-13) chạy ngoài ngữ cảnh HTTP Request.
/// </item>
/// </list>
/// </para>
/// </summary>
public class AppDbContext : DbContext, IApplicationDbContext
{
    private readonly AuditableEntitySaveChangesInterceptor _auditableEntitySaveChangesInterceptor;
    private readonly AuditLogSaveChangesInterceptor? _auditLogSaveChangesInterceptor;
    private readonly ICurrentUserService? _currentUserService;

    public AppDbContext(
        DbContextOptions<AppDbContext> options,
        AuditableEntitySaveChangesInterceptor auditableEntitySaveChangesInterceptor,
        ICurrentUserService? currentUserService = null,
        AuditLogSaveChangesInterceptor? auditLogSaveChangesInterceptor = null)
        : base(options)
    {
        _auditableEntitySaveChangesInterceptor = auditableEntitySaveChangesInterceptor;
        _currentUserService = currentUserService;
        _auditLogSaveChangesInterceptor = auditLogSaveChangesInterceptor;
    }

    // Các thuộc tính đọc động trên từng instance Scoped của AppDbContext để EF Core tham số hóa SQL
    // theo từng HTTP Request, tuyệt đối không cache cứng giá trị của người dùng đầu tiên.
    private Guid? CurrentUserId => _currentUserService?.UserId;
    private bool IsOwner => _currentUserService?.IsOwner == true;
    private bool IsManager => _currentUserService?.IsManager == true;
    private bool IsTenant => _currentUserService?.IsTenant == true;

    public DbSet<User> Users => Set<User>();
    public DbSet<Building> Buildings => Set<Building>();
    public DbSet<Room> Rooms => Set<Room>();
    public DbSet<RoomImage> RoomImages => Set<RoomImage>();
    public DbSet<ViewingRequest> ViewingRequests => Set<ViewingRequest>();
    public DbSet<Tenant> Tenants => Set<Tenant>();
    public DbSet<Contract> Contracts => Set<Contract>();
    public DbSet<ContractMember> ContractMembers => Set<ContractMember>();
    public DbSet<ElectricityReading> ElectricityReadings => Set<ElectricityReading>();
    public DbSet<UtilityPriceSetting> UtilityPriceSettings => Set<UtilityPriceSetting>();
    public DbSet<Invoice> Invoices => Set<Invoice>();
    public DbSet<InvoiceExtraFee> InvoiceExtraFees => Set<InvoiceExtraFee>();
    public DbSet<PaymentTransaction> PaymentTransactions => Set<PaymentTransaction>();
    public DbSet<Ticket> Tickets => Set<Ticket>();
    public DbSet<TicketComment> TicketComments => Set<TicketComment>();
    public DbSet<Notification> Notifications => Set<Notification>();
    public DbSet<AuditLog> AuditLogs => Set<AuditLog>();

    protected override void OnConfiguring(DbContextOptionsBuilder optionsBuilder)
    {
        // Thứ tự chuỗi Interceptor bắt buộc:
        // 1. AuditableEntitySaveChangesInterceptor: cập nhật CreatedAt/UpdatedAt (UTC+7) và chuyển Deleted -> Soft Delete
        // 2. AuditLogSaveChangesInterceptor: chụp AuditLogs (INSERT/UPDATE/DELETE) & cưỡng chế Append-Only (NFR-11)
        optionsBuilder.AddInterceptors(_auditableEntitySaveChangesInterceptor);
        if (_auditLogSaveChangesInterceptor is not null)
        {
            optionsBuilder.AddInterceptors(_auditLogSaveChangesInterceptor);
        }

        base.OnConfiguring(optionsBuilder);
    }

    protected override void ConfigureConventions(ModelConfigurationBuilder configurationBuilder)
    {
        // Npgsql yêu cầu DateTimeOffset ghi xuống cột timestamptz phải ở UTC (Offset = 0);
        // tự động chuyển sang UTC khi ghi và khôi phục múi giờ Việt Nam UTC+7 khi đọc (NFR-13).
        configurationBuilder
            .Properties<DateTimeOffset>()
            .HaveConversion<VietnamDateTimeOffsetConverter>();
    }

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        base.OnModelCreating(modelBuilder);
        modelBuilder.ApplyConfigurationsFromAssembly(typeof(AppDbContext).Assembly);
        ApplyGlobalQueryFilters(modelBuilder);
    }

    /// <summary>
    /// Thiết lập đồ thị bộ lọc toàn cục không chu trình (DAG L0 -> L4) cho toàn bộ 16 bảng:
    /// kết hợp xóa mềm (!IsDeleted) + cô lập dãy Manager (BR-14) + phạm vi cá nhân Tenant (NFR-05).
    /// </summary>
    private void ApplyGlobalQueryFilters(ModelBuilder modelBuilder)
    {
        // [L0] Users: Ẩn bản ghi xóa mềm (hỗ trợ luồng Auth tra cứu tài khoản hợp lệ)
        modelBuilder.Entity<User>().HasQueryFilter(u => !u.IsDeleted);

        // [L0] Buildings: Owner thấy cả 3 dãy; Manager khóa chặt theo dãy phụ trách (BR-14);
        // cho phép nhánh IsTenant để không chặn INNER JOIN khi Tenant truy vấn Hợp đồng/Hóa đơn kèm .Include(Room.Building)
        modelBuilder.Entity<Building>().HasQueryFilter(b =>
            !b.IsDeleted &&
            (IsOwner || (IsManager && b.ManagerId == CurrentUserId) || IsTenant));

        // [L0] Tenants: Owner & Manager phục vụ tạo/tra cứu hồ sơ; Tenant chỉ thấy hồ sơ chính mình
        modelBuilder.Entity<Tenant>().HasQueryFilter(t =>
            !t.IsDeleted &&
            (IsOwner || IsManager || (IsTenant && t.UserId == CurrentUserId)));

        // [L0] AuditLogs: Chỉ Owner được phép truy vấn đọc nhật ký kiểm toán (NFR-11)
        modelBuilder.Entity<AuditLog>().HasQueryFilter(al => IsOwner);

        // [L1] Notifications: Mọi vai trò chỉ đọc hộp thông báo gửi cho chính UserId của mình (FR-36)
        modelBuilder.Entity<Notification>().HasQueryFilter(n =>
            !n.User.IsDeleted &&
            CurrentUserId != null &&
            n.UserId == CurrentUserId);

        // [L1] Rooms: Owner toàn bộ 64 phòng; Manager khóa chặt theo dãy phụ trách (BR-14);
        // cho phép nhánh IsTenant để giữ toàn vẹn INNER JOIN từ Contracts / Invoices / Tickets / ElectricityReadings
        modelBuilder.Entity<Room>().HasQueryFilter(r =>
            !r.IsDeleted &&
            (IsOwner || (IsManager && r.Building.ManagerId == CurrentUserId) || IsTenant));

        // [L2] RoomImages: Khớp bộ lọc với Room để không phát sinh cảnh báo EF Core 10622 khi .Include()
        modelBuilder.Entity<RoomImage>().HasQueryFilter(ri =>
            !ri.Room.IsDeleted &&
            (IsOwner || (IsManager && ri.Room.Building.ManagerId == CurrentUserId) || IsTenant));

        // [L2] ViewingRequests: Chỉ Owner và Manager phụ trách dãy đó được xem & xử lý (UC-02, BR-14)
        modelBuilder.Entity<ViewingRequest>().HasQueryFilter(vr =>
            !vr.Room.IsDeleted &&
            (IsOwner || (IsManager && vr.Room.Building.ManagerId == CurrentUserId)));

        // [L2] Contracts: Owner toàn bộ; Manager theo dãy (BR-14); Tenant chỉ đọc HĐ của mình (FR-14)
        modelBuilder.Entity<Contract>().HasQueryFilter(c =>
            !c.IsDeleted &&
            (IsOwner ||
             (IsManager && c.Room.Building.ManagerId == CurrentUserId) ||
             (IsTenant && c.RepresentativeTenant.UserId == CurrentUserId)));

        // [L2] Tickets: Owner toàn bộ; Manager theo dãy (BR-14); Tenant chỉ thấy ticket do mình tạo (FR-30, FR-32)
        modelBuilder.Entity<Ticket>().HasQueryFilter(t =>
            !t.Room.IsDeleted &&
            !t.Tenant.IsDeleted &&
            (IsOwner ||
             (IsManager && t.Room.Building.ManagerId == CurrentUserId) ||
             (IsTenant && t.Tenant.UserId == CurrentUserId)));

        // [L3] ContractMembers: Khớp bộ lọc với Contract & Tenant
        modelBuilder.Entity<ContractMember>().HasQueryFilter(cm =>
            !cm.Contract.IsDeleted &&
            (IsOwner ||
             (IsManager && cm.Contract.Room.Building.ManagerId == CurrentUserId) ||
             (IsTenant &&
              (cm.Contract.RepresentativeTenant.UserId == CurrentUserId ||
               (cm.Tenant != null && cm.Tenant.UserId == CurrentUserId)))));

        // [L3] ElectricityReadings: Owner toàn bộ; Manager theo dãy; Tenant xem lịch sử điện phòng đang thuê (FR-20)
        modelBuilder.Entity<ElectricityReading>().HasQueryFilter(er =>
            !er.Room.IsDeleted &&
            !er.RecordedByUser.IsDeleted &&
            (IsOwner ||
             (IsManager && er.Room.Building.ManagerId == CurrentUserId) ||
             (IsTenant && er.Room.Contracts.Any(c =>
                 !c.IsDeleted &&
                 c.Status == ContractStatus.Active &&
                 c.RepresentativeTenant.UserId == CurrentUserId))));

        // [L3] Invoices: Owner toàn bộ; Manager theo dãy; Tenant chỉ thấy HĐ của mình và ẨN trạng thái DRAFT (FR-27)
        modelBuilder.Entity<Invoice>().HasQueryFilter(i =>
            !i.IsDeleted &&
            (IsOwner ||
             (IsManager && i.Room.Building.ManagerId == CurrentUserId) ||
             (IsTenant &&
              i.Status != InvoiceStatus.Draft &&
              i.Contract.RepresentativeTenant.UserId == CurrentUserId)));

        // [L3] TicketComments: Khớp bộ lọc với Ticket & User
        modelBuilder.Entity<TicketComment>().HasQueryFilter(tc =>
            !tc.User.IsDeleted &&
            !tc.Ticket.Room.IsDeleted &&
            !tc.Ticket.Tenant.IsDeleted &&
            (IsOwner ||
             (IsManager && tc.Ticket.Room.Building.ManagerId == CurrentUserId) ||
             (IsTenant && tc.Ticket.Tenant.UserId == CurrentUserId)));

        // [L4] InvoiceExtraFees: Khớp bộ lọc với Invoice
        modelBuilder.Entity<InvoiceExtraFee>().HasQueryFilter(ef =>
            !ef.Invoice.IsDeleted &&
            (IsOwner ||
             (IsManager && ef.Invoice.Room.Building.ManagerId == CurrentUserId) ||
             (IsTenant &&
              ef.Invoice.Status != InvoiceStatus.Draft &&
              ef.Invoice.Contract.RepresentativeTenant.UserId == CurrentUserId)));

        // [L4] PaymentTransactions: Khớp bộ lọc với Invoice
        modelBuilder.Entity<PaymentTransaction>().HasQueryFilter(pt =>
            !pt.Invoice.IsDeleted &&
            (IsOwner ||
             (IsManager && pt.Invoice.Room.Building.ManagerId == CurrentUserId) ||
             (IsTenant &&
              pt.Invoice.Status != InvoiceStatus.Draft &&
              pt.Invoice.Contract.RepresentativeTenant.UserId == CurrentUserId)));
    }

    private sealed class VietnamDateTimeOffsetConverter : ValueConverter<DateTimeOffset, DateTimeOffset>
    {
        private static readonly TimeSpan VietnamOffset = TimeSpan.FromHours(7);

        public VietnamDateTimeOffsetConverter()
            : base(
                v => v.ToUniversalTime(),
                v => v.ToOffset(VietnamOffset))
        {
        }
    }
}
