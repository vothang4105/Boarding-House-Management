using System.Text.Encodings.Web;
using System.Text.Json;
using System.Text.Json.Serialization;
using MBHMS.Application.Common.Interfaces;
using MBHMS.Domain.Common;
using MBHMS.Domain.Entities;
using MBHMS.Domain.Enums;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.ChangeTracking;
using Microsoft.EntityFrameworkCore.Diagnostics;

namespace MBHMS.Infrastructure.Persistence.Interceptors;

/// <summary>
/// EF Core SaveChangesInterceptor tự động ghi nhật ký kiểm toán bất biến (<see cref="AuditLog"/>)
/// trong cùng giao dịch ACID cho các thực thể tài chính – pháp lý trọng yếu (<see cref="Contract"/>, <see cref="Invoice"/>)
/// theo yêu cầu NFR-11 và Data Dictionary §7.4.
/// </summary>
public class AuditLogSaveChangesInterceptor : SaveChangesInterceptor
{
    private static readonly HashSet<Type> AuditedEntityTypes =
    [
        typeof(Contract),
        typeof(Invoice)
    ];

    private static readonly HashSet<string> IgnoredDiffProperties =
    [
        nameof(AuditableEntity.UpdatedAt),
        nameof(AuditableEntity.UpdatedBy)
    ];

    private static readonly JsonSerializerOptions AuditJsonOptions = new()
    {
        Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping,
        Converters = { new JsonStringEnumConverter() }
    };

    private readonly IDateTimeProvider _dateTimeProvider;
    private readonly ICurrentUserService? _currentUserService;

    public AuditLogSaveChangesInterceptor(
        IDateTimeProvider dateTimeProvider,
        ICurrentUserService? currentUserService = null)
    {
        _dateTimeProvider = dateTimeProvider;
        _currentUserService = currentUserService;
    }

    public override InterceptionResult<int> SavingChanges(
        DbContextEventData eventData,
        InterceptionResult<int> result)
    {
        CaptureAuditLogs(eventData.Context);
        return base.SavingChanges(eventData, result);
    }

    public override ValueTask<InterceptionResult<int>> SavingChangesAsync(
        DbContextEventData eventData,
        InterceptionResult<int> result,
        CancellationToken cancellationToken = default)
    {
        CaptureAuditLogs(eventData.Context);
        return base.SavingChangesAsync(eventData, result, cancellationToken);
    }

    public void CaptureAuditLogs(DbContext? context)
    {
        if (context is null)
        {
            return;
        }

        // 1. Append-Only Guard: tuyệt đối không cho phép sửa hoặc xóa bản ghi AuditLogs đã lưu (NFR-11)
        var tamperedAuditLog = context.ChangeTracker
            .Entries<AuditLog>()
            .FirstOrDefault(e => e.State is EntityState.Modified or EntityState.Deleted);

        if (tamperedAuditLog is not null)
        {
            throw new InvalidOperationException(
                "AuditLogs là bảng nhật ký bất biến (Append-Only theo NFR-11), không được phép sửa hoặc xóa.");
        }

        var timestamp = _dateTimeProvider.NowOffset;
        var performedByUserId = _currentUserService?.UserId;
        var pendingLogs = new List<AuditLog>();

        // 2. Quét các thực thể thuộc phạm vi kiểm toán bắt buộc (Contract, Invoice)
        var trackedEntries = context.ChangeTracker
            .Entries<BaseEntity>()
            .Where(e =>
                AuditedEntityTypes.Contains(e.Entity.GetType()) &&
                e.State is EntityState.Added or EntityState.Modified or EntityState.Deleted)
            .ToList();

        foreach (var entry in trackedEntries)
        {
            var auditLog = BuildAuditLogEntry(entry, performedByUserId, timestamp);
            if (auditLog is not null)
            {
                pendingLogs.Add(auditLog);
            }
        }

        if (pendingLogs.Count > 0)
        {
            context.Set<AuditLog>().AddRange(pendingLogs);
        }
    }

    private static AuditLog? BuildAuditLogEntry(
        EntityEntry<BaseEntity> entry,
        Guid? performedByUserId,
        DateTimeOffset timestamp)
    {
        if (entry.Entity.Id == Guid.Empty)
        {
            entry.Entity.Id = Guid.NewGuid();
        }

        var entityName = entry.Entity.GetType().Name;
        var entityId = entry.Entity.Id;

        if (entry.State == EntityState.Added)
        {
            var newValues = ExtractValues(entry, useOriginalValues: false);
            return new AuditLog
            {
                EntityName = entityName,
                EntityId = entityId,
                Action = AuditAction.Insert,
                OldValues = null,
                NewValues = JsonSerializer.Serialize(newValues, AuditJsonOptions),
                PerformedByUserId = performedByUserId,
                Timestamp = timestamp
            };
        }

        if (entry.State == EntityState.Deleted || IsSoftDeleteTransition(entry))
        {
            var oldValues = ExtractValues(entry, useOriginalValues: true);
            return new AuditLog
            {
                EntityName = entityName,
                EntityId = entityId,
                Action = AuditAction.Delete,
                OldValues = JsonSerializer.Serialize(oldValues, AuditJsonOptions),
                NewValues = null,
                PerformedByUserId = performedByUserId,
                Timestamp = timestamp
            };
        }

        // Nhánh Update: chỉ ghi nhận các thuộc tính nghiệp vụ thực sự thay đổi giá trị
        var changedOld = new Dictionary<string, object?>();
        var changedNew = new Dictionary<string, object?>();

        foreach (var prop in entry.Properties)
        {
            var propertyName = prop.Metadata.Name;
            if (IgnoredDiffProperties.Contains(propertyName))
            {
                continue;
            }

            if (!prop.IsModified)
            {
                continue;
            }

            if (Equals(prop.OriginalValue, prop.CurrentValue))
            {
                continue;
            }

            changedOld[propertyName] = prop.OriginalValue;
            changedNew[propertyName] = prop.CurrentValue;
        }

        // Bỏ qua cập nhật rỗng (no-op) không có thay đổi trường nghiệp vụ nào
        if (changedNew.Count == 0)
        {
            return null;
        }

        return new AuditLog
        {
            EntityName = entityName,
            EntityId = entityId,
            Action = AuditAction.Update,
            OldValues = JsonSerializer.Serialize(changedOld, AuditJsonOptions),
            NewValues = JsonSerializer.Serialize(changedNew, AuditJsonOptions),
            PerformedByUserId = performedByUserId,
            Timestamp = timestamp
        };
    }

    private static bool IsSoftDeleteTransition(EntityEntry<BaseEntity> entry)
    {
        if (entry.State != EntityState.Modified)
        {
            return false;
        }

        var isDeletedProp = entry.Properties
            .FirstOrDefault(p => p.Metadata.Name == nameof(ISoftDeletable.IsDeleted));

        return isDeletedProp is not null &&
               isDeletedProp.OriginalValue is false &&
               isDeletedProp.CurrentValue is true;
    }

    private static Dictionary<string, object?> ExtractValues(
        EntityEntry<BaseEntity> entry,
        bool useOriginalValues)
    {
        var values = new Dictionary<string, object?>();
        foreach (var prop in entry.Properties)
        {
            values[prop.Metadata.Name] = useOriginalValues
                ? prop.OriginalValue
                : prop.CurrentValue;
        }

        return values;
    }
}
