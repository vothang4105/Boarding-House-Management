using System.Text.RegularExpressions;
using FluentValidation;
using MBHMS.Application.Common.Interfaces;
using MBHMS.Application.Features.ElectricityReadings.DTOs;
using MBHMS.Application.Features.ElectricityReadings.Interfaces;
using MBHMS.Application.Features.ElectricityReadings.Services;
using MBHMS.Domain.Common;
using MBHMS.Domain.Constants;
using MBHMS.Domain.Entities;
using MBHMS.Domain.Enums;
using MBHMS.Domain.Exceptions;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using ValidationException = MBHMS.Domain.Exceptions.ValidationException;

namespace MBHMS.Infrastructure.Services;

public class ElectricityReadingService : IElectricityReadingService
{
    private const string DefaultPrivateDocumentsBucket = "private-documents";

    private static readonly Regex BillingMonthRegex = new(@"^\d{4}-(0[1-9]|1[0-2])$", RegexOptions.Compiled);

    private static readonly HashSet<string> AllowedImageExtensions = new(StringComparer.OrdinalIgnoreCase)
    {
        ".jpg",
        ".jpeg",
        ".png",
        ".webp"
    };

    private static readonly HashSet<string> AllowedImageContentTypes = new(StringComparer.OrdinalIgnoreCase)
    {
        "image/jpeg",
        "image/jpg",
        "image/png",
        "image/webp"
    };

    private static readonly HashSet<InvoiceStatus> LockedInvoiceStatuses = new()
    {
        InvoiceStatus.Sent,
        InvoiceStatus.Paid,
        InvoiceStatus.Overdue
    };

    private readonly IApplicationDbContext _dbContext;
    private readonly ICurrentUserService _currentUserService;
    private readonly IDateTimeProvider _dateTimeProvider;
    private readonly IStorageService _storageService;
    private readonly IConfiguration _configuration;
    private readonly IUtilityPriceService _utilityPriceService;
    private readonly IValidator<UpsertElectricityReadingRequestDto> _upsertValidator;
    private readonly IValidator<SyncElectricityReadingsBatchRequestDto> _syncBatchValidator;

    public ElectricityReadingService(
        IApplicationDbContext dbContext,
        ICurrentUserService currentUserService,
        IDateTimeProvider dateTimeProvider,
        IStorageService storageService,
        IConfiguration configuration,
        IUtilityPriceService utilityPriceService,
        IValidator<UpsertElectricityReadingRequestDto> upsertValidator,
        IValidator<SyncElectricityReadingsBatchRequestDto> syncBatchValidator)
    {
        _dbContext = dbContext;
        _currentUserService = currentUserService;
        _dateTimeProvider = dateTimeProvider;
        _storageService = storageService;
        _configuration = configuration;
        _utilityPriceService = utilityPriceService;
        _upsertValidator = upsertValidator;
        _syncBatchValidator = syncBatchValidator;
    }

    public async Task<ElectricityBuildingSheetDto> GetBuildingReadingsAsync(
        ElectricityReadingsQueryDto query,
        CancellationToken cancellationToken = default)
    {
        EnsureOwnerOrManager();

        var billingMonth = string.IsNullOrWhiteSpace(query.BillingMonth)
            ? _dateTimeProvider.Today.ToString("yyyy-MM")
            : query.BillingMonth.Trim();

        if (!BillingMonthRegex.IsMatch(billingMonth))
        {
            throw new BusinessRuleException("FR-15", "Kỳ tháng chốt điện phải có định dạng YYYY-MM hợp lệ.");
        }

        Building? building;
        if (query.BuildingId.HasValue)
        {
            building = await _dbContext.Buildings
                .IgnoreQueryFilters()
                .AsNoTracking()
                .FirstOrDefaultAsync(b => !b.IsDeleted && b.Id == query.BuildingId.Value, cancellationToken);

            if (building is null)
            {
                throw new NotFoundException("Dãy trọ", query.BuildingId.Value);
            }

            EnsureBuildingScope(building.Id);
        }
        else
        {
            // Lấy dãy đầu tiên thuộc quyền truy cập (Global Query Filter đã lọc theo BR-14)
            building = await _dbContext.Buildings
                .AsNoTracking()
                .OrderBy(b => b.Name)
                .FirstOrDefaultAsync(cancellationToken);

            if (building is null)
            {
                var defaultRates = await _utilityPriceService.GetCurrentRatesAsync(cancellationToken);
                return new ElectricityBuildingSheetDto
                {
                    BillingMonth = billingMonth,
                    UnitPricePerKwh = defaultRates.ElectricityUnitPrice
                };
            }
        }

        var currentRates = await _utilityPriceService.GetCurrentRatesAsync(cancellationToken);
        var electricityUnitPrice = currentRates.ElectricityUnitPrice;

        var rooms = await _dbContext.Rooms
            .IgnoreQueryFilters()
            .AsNoTracking()
            .Where(r => !r.IsDeleted && r.BuildingId == building.Id)
            .OrderBy(r => r.RoomNumber)
            .ToListAsync(cancellationToken);

        var roomIds = rooms.Select(r => r.Id).ToList();

        var activeContracts = await _dbContext.Contracts
            .IgnoreQueryFilters()
            .AsNoTracking()
            .Where(c => !c.IsDeleted && c.Status == ContractStatus.Active && roomIds.Contains(c.RoomId))
            .Include(c => c.RepresentativeTenant)
            .ToListAsync(cancellationToken);

        var repNameByRoomId = activeContracts
            .GroupBy(c => c.RoomId)
            .ToDictionary(g => g.Key, g => g.First().RepresentativeTenant.FullName);

        var allReadings = await _dbContext.ElectricityReadings
            .IgnoreQueryFilters()
            .AsNoTracking()
            .Where(er => roomIds.Contains(er.RoomId))
            .ToListAsync(cancellationToken);

        var readingsByRoomId = allReadings
            .GroupBy(er => er.RoomId)
            .ToDictionary(g => g.Key, g => g.ToList());

        var lockedInvoices = await _dbContext.Invoices
            .IgnoreQueryFilters()
            .AsNoTracking()
            .Where(i => !i.IsDeleted
                        && i.BillingMonth == billingMonth
                        && roomIds.Contains(i.RoomId)
                        && LockedInvoiceStatuses.Contains(i.Status))
            .Select(i => new { i.RoomId, i.Status })
            .ToListAsync(cancellationToken);

        var lockedStatusByRoomId = lockedInvoices
            .GroupBy(i => i.RoomId)
            .ToDictionary(g => g.Key, g => g.First().Status.ToString().ToUpperInvariant());

        var rows = new List<ElectricityRoomReadingRowDto>(rooms.Count);
        var recordedRoomsCount = 0;
        var abnormalRoomsCount = 0;
        var totalUsageKwh = 0;
        var totalEstimatedAmount = 0m;

        foreach (var room in rooms)
        {
            readingsByRoomId.TryGetValue(room.Id, out var roomReadings);
            roomReadings ??= new List<ElectricityReading>();

            var currentReading = roomReadings.FirstOrDefault(r =>
                string.Equals(r.BillingMonth, billingMonth, StringComparison.Ordinal));

            var priorReadings = roomReadings
                .Where(r => string.CompareOrdinal(r.BillingMonth, billingMonth) < 0)
                .OrderByDescending(r => r.BillingMonth, StringComparer.Ordinal)
                .ToList();

            var latestPrior = priorReadings.FirstOrDefault();
            var hasPreviousReading = latestPrior is not null;
            var oldIndex = currentReading?.OldIndex ?? latestPrior?.NewIndex ?? 0;

            var (avg3, _, _) = ComputeHistoryMetrics(priorReadings, currentReading?.UsageKwh ?? 0);
            var (statusCode, statusLabel) = GetRoomStatusMeta(room.Status);

            ElectricityReadingCurrentDto? currentDto = null;
            if (currentReading is not null)
            {
                var (_, abnormalPct, abnormalWarning) = EvaluateAnomaly(priorReadings, currentReading.UsageKwh);
                var estimated = currentReading.UsageKwh * electricityUnitPrice;

                currentDto = new ElectricityReadingCurrentDto
                {
                    Id = currentReading.Id,
                    NewIndex = currentReading.NewIndex,
                    UsageKwh = currentReading.UsageKwh,
                    EstimatedAmount = estimated,
                    IsAbnormal = currentReading.IsAbnormal,
                    AbnormalPercentage = abnormalPct,
                    AbnormalWarningMessage = currentReading.IsAbnormal ? abnormalWarning : null,
                    HasMeterPhoto = !string.IsNullOrWhiteSpace(currentReading.MeterPhotoKey),
                    ClientSyncId = currentReading.ClientSyncId,
                    RecordedAt = currentReading.RecordedAt
                };

                recordedRoomsCount++;
                totalUsageKwh += currentReading.UsageKwh;
                totalEstimatedAmount += estimated;
                if (currentReading.IsAbnormal)
                {
                    abnormalRoomsCount++;
                }
            }

            lockedStatusByRoomId.TryGetValue(room.Id, out var lockedStatus);

            rows.Add(new ElectricityRoomReadingRowDto
            {
                RoomId = room.Id,
                RoomNumber = room.RoomNumber,
                RoomStatus = statusCode,
                RoomStatusLabel = statusLabel,
                RepresentativeName = repNameByRoomId.GetValueOrDefault(room.Id),
                OldIndex = oldIndex,
                HasPreviousReading = hasPreviousReading,
                AvgUsageLast3MonthsKwh = avg3,
                IsLockedByInvoice = lockedStatus is not null,
                LockedInvoiceStatus = lockedStatus,
                CurrentReading = currentDto
            });
        }

        return new ElectricityBuildingSheetDto
        {
            BuildingId = building.Id,
            BuildingName = building.Name,
            BillingMonth = billingMonth,
            UnitPricePerKwh = electricityUnitPrice,
            TotalRooms = rows.Count,
            RecordedRoomsCount = recordedRoomsCount,
            AbnormalRoomsCount = abnormalRoomsCount,
            TotalUsageKwh = totalUsageKwh,
            TotalEstimatedAmount = totalEstimatedAmount,
            Rooms = rows
        };
    }

    public async Task<UpsertElectricityReadingResponseDto> UpsertReadingAsync(
        UpsertElectricityReadingRequestDto request,
        MeterPhotoUploadItem? meterPhoto = null,
        CancellationToken cancellationToken = default)
    {
        EnsureOwnerOrManager();
        await ValidateOrThrowAsync(_upsertValidator, request, cancellationToken);

        var billingMonth = request.BillingMonth.Trim();

        var room = await _dbContext.Rooms
            .IgnoreQueryFilters()
            .FirstOrDefaultAsync(r => !r.IsDeleted && r.Id == request.RoomId, cancellationToken);

        if (room is null)
        {
            throw new NotFoundException("Phòng trọ", request.RoomId);
        }

        EnsureBuildingScope(room.BuildingId);

        // Không cho sửa chỉ số điện nếu phòng đã có hóa đơn kỳ này ở trạng thái Đã gửi / Đã thanh toán / Quá hạn
        var hasLockedInvoice = await _dbContext.Invoices
            .IgnoreQueryFilters()
            .AnyAsync(
                i => !i.IsDeleted
                     && i.RoomId == room.Id
                     && i.BillingMonth == billingMonth
                     && LockedInvoiceStatuses.Contains(i.Status),
                cancellationToken);

        if (hasLockedInvoice)
        {
            throw new BusinessRuleException(
                "FR-15",
                $"Phòng {room.RoomNumber} đã phát hành hóa đơn kỳ {billingMonth}, không thể chỉnh sửa chỉ số điện.");
        }

        var roomReadings = await _dbContext.ElectricityReadings
            .IgnoreQueryFilters()
            .Where(er => er.RoomId == room.Id)
            .ToListAsync(cancellationToken);

        var existingReading = roomReadings.FirstOrDefault(r =>
            string.Equals(r.BillingMonth, billingMonth, StringComparison.Ordinal));

        var priorReadings = roomReadings
            .Where(r => string.CompareOrdinal(r.BillingMonth, billingMonth) < 0)
            .OrderByDescending(r => r.BillingMonth, StringComparer.Ordinal)
            .ToList();

        var latestPrior = priorReadings.FirstOrDefault();
        int oldIndex;
        if (latestPrior is not null)
        {
            oldIndex = latestPrior.NewIndex;
        }
        else if (request.OldIndexOverride.HasValue)
        {
            oldIndex = request.OldIndexOverride.Value;
        }
        else if (existingReading is not null)
        {
            oldIndex = existingReading.OldIndex;
        }
        else
        {
            oldIndex = 0;
        }

        // BR-01: Chỉ số mới phải lớn hơn hoặc bằng chỉ số cũ
        if (request.NewIndex < oldIndex)
        {
            throw new BusinessRuleException(
                "BR-01",
                $"Chỉ số điện mới ({request.NewIndex}) không được nhỏ hơn chỉ số cũ ({oldIndex}).");
        }

        // FR-16: Tính sản lượng tiêu thụ & tiền điện dự kiến theo đơn giá hiện hành của Chủ nhà
        var currentRates = await _utilityPriceService.GetCurrentRatesAsync(cancellationToken);
        var usageKwh = request.NewIndex - oldIndex;
        var estimatedAmount = usageKwh * currentRates.ElectricityUnitPrice;

        // FR-17: Cảnh báo điện tăng bất thường (> 200% trung bình tối đa 3 tháng gần nhất)
        var (isAbnormal, abnormalPercentage, abnormalWarning) = EvaluateAnomaly(priorReadings, usageKwh);

        string? uploadedPhotoKey = null;
        string? previousPhotoKey = existingReading?.MeterPhotoKey;
        var privateBucket = GetPrivateDocumentsBucket();

        if (meterPhoto is not null && meterPhoto.Length > 0)
        {
            ValidateMeterPhotoFile(meterPhoto);
            var ext = Path.GetExtension(meterPhoto.FileName).ToLowerInvariant();
            var safeRoom = Regex.Replace(room.RoomNumber.Trim().ToUpperInvariant(), @"[^A-Z0-9\-_]", string.Empty);
            if (string.IsNullOrWhiteSpace(safeRoom))
            {
                safeRoom = room.Id.ToString("N");
            }

            var objectKey = $"meter-photos/{billingMonth}/{safeRoom}/{Guid.NewGuid():N}{ext}";
            uploadedPhotoKey = await _storageService.UploadPrivateFileAsync(
                privateBucket,
                objectKey,
                meterPhoto.Content,
                meterPhoto.ContentType.Trim(),
                cancellationToken);
        }

        var nowOffset = _dateTimeProvider.NowOffset;
        var recordedAt = request.RecordedAt ?? nowOffset;
        var recordedByUserId = _currentUserService.UserId!.Value;

        ElectricityReading savedReading;
        if (existingReading is null)
        {
            savedReading = new ElectricityReading
            {
                Id = Guid.CreateVersion7(),
                RoomId = room.Id,
                BillingMonth = billingMonth,
                OldIndex = oldIndex,
                NewIndex = request.NewIndex,
                UsageKwh = usageKwh,
                MeterPhotoKey = uploadedPhotoKey,
                IsAbnormal = isAbnormal,
                ClientSyncId = request.ClientSyncId ?? Guid.CreateVersion7(),
                RecordedByUserId = recordedByUserId,
                RecordedAt = recordedAt,
                CreatedAt = nowOffset
            };

            await _dbContext.ElectricityReadings.AddAsync(savedReading, cancellationToken);
        }
        else
        {
            existingReading.OldIndex = oldIndex;
            existingReading.NewIndex = request.NewIndex;
            existingReading.UsageKwh = usageKwh;
            existingReading.IsAbnormal = isAbnormal;
            existingReading.RecordedByUserId = recordedByUserId;
            existingReading.RecordedAt = recordedAt;

            if (!string.IsNullOrWhiteSpace(uploadedPhotoKey))
            {
                existingReading.MeterPhotoKey = uploadedPhotoKey;
            }

            savedReading = existingReading;
        }

        await _dbContext.SaveChangesAsync(cancellationToken);

        if (!string.IsNullOrWhiteSpace(uploadedPhotoKey) && !string.IsNullOrWhiteSpace(previousPhotoKey))
        {
            await _storageService.DeleteFileAsync(privateBucket, previousPhotoKey, cancellationToken);
        }

        return new UpsertElectricityReadingResponseDto
        {
            Id = savedReading.Id,
            RoomId = room.Id,
            RoomNumber = room.RoomNumber,
            BillingMonth = billingMonth,
            OldIndex = savedReading.OldIndex,
            NewIndex = savedReading.NewIndex,
            UsageKwh = savedReading.UsageKwh,
            EstimatedAmount = estimatedAmount,
            IsAbnormal = savedReading.IsAbnormal,
            AbnormalPercentage = abnormalPercentage,
            AbnormalWarningMessage = isAbnormal ? abnormalWarning : null,
            HasMeterPhoto = !string.IsNullOrWhiteSpace(savedReading.MeterPhotoKey),
            ClientSyncId = savedReading.ClientSyncId,
            RecordedAt = savedReading.RecordedAt
        };
    }

    public async Task<MeterPhotoSignedUrlDto> GetMeterPhotoSignedUrlAsync(
        Guid readingId,
        CancellationToken cancellationToken = default)
    {
        if (!_currentUserService.IsOwner && !_currentUserService.IsManager && !_currentUserService.IsTenant)
        {
            throw new ForbiddenAccessException("Bạn không có quyền xem ảnh công tơ điện.");
        }

        var reading = await _dbContext.ElectricityReadings
            .IgnoreQueryFilters()
            .AsNoTracking()
            .Where(er => er.Id == readingId)
            .Include(er => er.Room)
            .FirstOrDefaultAsync(cancellationToken);

        if (reading is null || reading.Room.IsDeleted)
        {
            throw new NotFoundException("Chỉ số điện", readingId);
        }

        if (_currentUserService.IsManager)
        {
            EnsureBuildingScope(reading.Room.BuildingId);
        }
        else if (_currentUserService.IsTenant)
        {
            var currentUserId = _currentUserService.UserId;
            var ownsRoom = currentUserId.HasValue && await _dbContext.Contracts
                .IgnoreQueryFilters()
                .AsNoTracking()
                .AnyAsync(
                    c => !c.IsDeleted
                         && c.RoomId == reading.RoomId
                         && c.RepresentativeTenant.UserId == currentUserId.Value,
                    cancellationToken);

            if (!ownsRoom)
            {
                throw new ForbiddenAccessException("Bạn chỉ được phép xem ảnh công tơ của phòng mình đang thuê.");
            }
        }

        if (string.IsNullOrWhiteSpace(reading.MeterPhotoKey))
        {
            throw new NotFoundException("Bản ghi chỉ số điện này chưa đính kèm ảnh công tơ.");
        }

        var expirySeconds = BusinessRulesConstants.DefaultSignedUrlExpirySeconds;
        var signedUrl = await _storageService.GetSignedUrlAsync(
            GetPrivateDocumentsBucket(),
            reading.MeterPhotoKey,
            expirySeconds,
            cancellationToken);

        return new MeterPhotoSignedUrlDto
        {
            ReadingId = reading.Id,
            RoomNumber = reading.Room.RoomNumber,
            BillingMonth = reading.BillingMonth,
            SignedPhotoUrl = signedUrl,
            ExpiresInSeconds = expirySeconds
        };
    }

    public async Task<SyncElectricityReadingsBatchResponseDto> SyncBatchAsync(
        SyncElectricityReadingsBatchRequestDto request,
        CancellationToken cancellationToken = default)
    {
        EnsureOwnerOrManager();
        await ValidateOrThrowAsync(_syncBatchValidator, request, cancellationToken);

        var items = request.Readings;
        var distinctRoomIds = items.Select(i => i.RoomId).Distinct().ToList();
        var distinctSyncIds = items.Select(i => i.ClientSyncId).Distinct().ToList();

        var rooms = await _dbContext.Rooms
            .IgnoreQueryFilters()
            .AsNoTracking()
            .Where(r => !r.IsDeleted && distinctRoomIds.Contains(r.Id))
            .ToListAsync(cancellationToken);

        // BR-14: Kiểm tra quyền dãy cho toàn bộ phòng hợp lệ trong lô trước khi ghi bất kỳ bản ghi nào
        foreach (var room in rooms)
        {
            EnsureBuildingScope(room.BuildingId);
        }

        var roomsById = rooms.ToDictionary(r => r.Id);

        var existingSyncIdsList = await _dbContext.ElectricityReadings
            .IgnoreQueryFilters()
            .AsNoTracking()
            .Where(er => distinctSyncIds.Contains(er.ClientSyncId))
            .Select(er => er.ClientSyncId)
            .ToListAsync(cancellationToken);
        var existingSyncIdSet = existingSyncIdsList.ToHashSet();

        var existingRoomReadings = await _dbContext.ElectricityReadings
            .IgnoreQueryFilters()
            .Where(er => distinctRoomIds.Contains(er.RoomId))
            .ToListAsync(cancellationToken);

        var readingsByRoomId = existingRoomReadings
            .GroupBy(er => er.RoomId)
            .ToDictionary(g => g.Key, g => g.ToList());

        var lockedInvoices = await _dbContext.Invoices
            .IgnoreQueryFilters()
            .AsNoTracking()
            .Where(i => !i.IsDeleted
                        && distinctRoomIds.Contains(i.RoomId)
                        && LockedInvoiceStatuses.Contains(i.Status))
            .Select(i => new { i.RoomId, i.BillingMonth })
            .ToListAsync(cancellationToken);
        var lockedInvoiceSet = lockedInvoices
            .Select(i => (i.RoomId, i.BillingMonth))
            .ToHashSet();

        var syncedIds = new List<Guid>();
        var alreadySyncedIds = new List<Guid>();
        var failedItems = new List<SyncBatchFailedItemDto>();
        var abnormalAlerts = new List<SyncBatchAbnormalAlertDto>();
        var seenInBatch = new HashSet<Guid>();

        var nowOffset = _dateTimeProvider.NowOffset;
        var recordedByUserId = _currentUserService.UserId!.Value;

        // Sắp xếp tăng dần theo BillingMonth để nhiều tháng nối tiếp của cùng phòng tự kế thừa đúng OldIndex
        var orderedItems = items
            .Select((item, idx) => new { Item = item, Index = idx })
            .OrderBy(x => x.Item.BillingMonth.Trim(), StringComparer.Ordinal)
            .ThenBy(x => x.Index)
            .Select(x => x.Item)
            .ToList();

        foreach (var item in orderedItems)
        {
            var billingMonth = item.BillingMonth.Trim();

            // NFR-09 Idempotency: ClientSyncId đã tồn tại trên Server hoặc lặp trong cùng lô -> xếp vào AlreadySyncedIds
            if (existingSyncIdSet.Contains(item.ClientSyncId) || !seenInBatch.Add(item.ClientSyncId))
            {
                alreadySyncedIds.Add(item.ClientSyncId);
                continue;
            }

            if (!roomsById.TryGetValue(item.RoomId, out var room))
            {
                failedItems.Add(new SyncBatchFailedItemDto
                {
                    ClientSyncId = item.ClientSyncId,
                    RoomId = item.RoomId,
                    BillingMonth = billingMonth,
                    ErrorCode = "NOT_FOUND",
                    ErrorMessage = "Không tìm thấy phòng trọ tương ứng."
                });
                continue;
            }

            if (lockedInvoiceSet.Contains((room.Id, billingMonth)))
            {
                failedItems.Add(new SyncBatchFailedItemDto
                {
                    ClientSyncId = item.ClientSyncId,
                    RoomId = room.Id,
                    RoomNumber = room.RoomNumber,
                    BillingMonth = billingMonth,
                    ErrorCode = "FR-15",
                    ErrorMessage = $"Phòng {room.RoomNumber} đã phát hành hóa đơn kỳ {billingMonth}, không thể đồng bộ đè chỉ số điện."
                });
                continue;
            }

            if (!readingsByRoomId.TryGetValue(room.Id, out var roomHistory))
            {
                roomHistory = new List<ElectricityReading>();
                readingsByRoomId[room.Id] = roomHistory;
            }

            var existingReading = roomHistory.FirstOrDefault(r =>
                string.Equals(r.BillingMonth, billingMonth, StringComparison.Ordinal));

            var priorReadings = roomHistory
                .Where(r => string.CompareOrdinal(r.BillingMonth, billingMonth) < 0)
                .OrderByDescending(r => r.BillingMonth, StringComparer.Ordinal)
                .ToList();

            var latestPrior = priorReadings.FirstOrDefault();
            int oldIndex;
            if (latestPrior is not null)
            {
                oldIndex = latestPrior.NewIndex;
            }
            else if (item.OldIndexOverride.HasValue)
            {
                oldIndex = item.OldIndexOverride.Value;
            }
            else if (existingReading is not null)
            {
                oldIndex = existingReading.OldIndex;
            }
            else
            {
                oldIndex = 0;
            }

            // BR-01: Kiểm tra NewIndex >= OldIndex
            if (item.NewIndex < oldIndex)
            {
                failedItems.Add(new SyncBatchFailedItemDto
                {
                    ClientSyncId = item.ClientSyncId,
                    RoomId = room.Id,
                    RoomNumber = room.RoomNumber,
                    BillingMonth = billingMonth,
                    ErrorCode = "BR-01",
                    ErrorMessage = $"Chỉ số điện mới ({item.NewIndex}) không được nhỏ hơn chỉ số cũ ({oldIndex})."
                });
                continue;
            }

            var usageKwh = item.NewIndex - oldIndex;
            var (avg3, _, _) = ComputeHistoryMetrics(priorReadings, usageKwh);
            var (isAbnormal, abnormalPct, _) = EvaluateAnomaly(priorReadings, usageKwh);
            var recordedAt = item.RecordedAt ?? nowOffset;

            if (existingReading is null)
            {
                var created = new ElectricityReading
                {
                    Id = Guid.CreateVersion7(),
                    RoomId = room.Id,
                    BillingMonth = billingMonth,
                    OldIndex = oldIndex,
                    NewIndex = item.NewIndex,
                    UsageKwh = usageKwh,
                    IsAbnormal = isAbnormal,
                    ClientSyncId = item.ClientSyncId,
                    RecordedByUserId = recordedByUserId,
                    RecordedAt = recordedAt,
                    CreatedAt = nowOffset
                };

                await _dbContext.ElectricityReadings.AddAsync(created, cancellationToken);
                roomHistory.Add(created);
            }
            else
            {
                existingReading.OldIndex = oldIndex;
                existingReading.NewIndex = item.NewIndex;
                existingReading.UsageKwh = usageKwh;
                existingReading.IsAbnormal = isAbnormal;
                existingReading.ClientSyncId = item.ClientSyncId;
                existingReading.RecordedByUserId = recordedByUserId;
                existingReading.RecordedAt = recordedAt;
            }

            syncedIds.Add(item.ClientSyncId);

            if (isAbnormal && avg3.HasValue && abnormalPct.HasValue)
            {
                abnormalAlerts.Add(new SyncBatchAbnormalAlertDto
                {
                    RoomId = room.Id,
                    RoomNumber = room.RoomNumber,
                    BillingMonth = billingMonth,
                    UsageKwh = usageKwh,
                    AvgLast3MonthsKwh = avg3.Value,
                    AbnormalPercentage = abnormalPct.Value
                });
            }
        }

        if (syncedIds.Count > 0)
        {
            await _dbContext.SaveChangesAsync(cancellationToken);
        }

        return new SyncElectricityReadingsBatchResponseDto
        {
            TotalReceived = items.Count,
            SyncedCount = syncedIds.Count,
            SyncedIds = syncedIds,
            AlreadySyncedIds = alreadySyncedIds,
            FailedItems = failedItems,
            AbnormalAlerts = abnormalAlerts
        };
    }

    public async Task<RoomElectricityHistoryDto> GetRoomElectricityHistoryAsync(
        Guid roomId,
        int months = 12,
        CancellationToken cancellationToken = default)
    {
        var room = await LoadAndAuthorizeRoomReadAsync(roomId, cancellationToken);
        var normalizedMonths = Math.Clamp(months, 1, 24);
        var rates = await _utilityPriceService.GetCurrentRatesAsync(cancellationToken);

        var allRoomReadings = await _dbContext.ElectricityReadings
            .IgnoreQueryFilters()
            .AsNoTracking()
            .Where(er => er.RoomId == room.Id)
            .ToListAsync(cancellationToken);

        var recentReadings = allRoomReadings
            .OrderByDescending(er => er.BillingMonth, StringComparer.Ordinal)
            .Take(normalizedMonths)
            .OrderBy(er => er.BillingMonth, StringComparer.Ordinal)
            .ToList();

        var items = recentReadings
            .Select(er => new RoomElectricityHistoryItemDto
            {
                ReadingId = er.Id,
                BillingMonth = er.BillingMonth,
                OldIndex = er.OldIndex,
                NewIndex = er.NewIndex,
                UsageKwh = er.UsageKwh,
                UnitPricePerKwh = rates.ElectricityUnitPrice,
                Amount = er.UsageKwh * rates.ElectricityUnitPrice,
                IsAbnormal = er.IsAbnormal,
                HasMeterPhoto = !string.IsNullOrWhiteSpace(er.MeterPhotoKey),
                RecordedAt = er.RecordedAt
            })
            .ToList();

        var totalKwh = items.Sum(i => i.UsageKwh);
        var totalAmount = items.Sum(i => i.Amount);
        var averageMonthlyKwh = items.Count > 0
            ? Math.Round((decimal)totalKwh / items.Count, 1, MidpointRounding.AwayFromZero)
            : 0m;
        var maxMonthlyKwh = items.Count > 0 ? items.Max(i => i.UsageKwh) : 0;
        var abnormalMonthsCount = items.Count(i => i.IsAbnormal);

        return new RoomElectricityHistoryDto
        {
            RoomId = room.Id,
            RoomNumber = room.RoomNumber,
            BuildingName = room.Building?.Name ?? string.Empty,
            RequestedMonths = normalizedMonths,
            CurrentElectricityUnitPrice = rates.ElectricityUnitPrice,
            AverageMonthlyKwh = averageMonthlyKwh,
            MaxMonthlyKwh = maxMonthlyKwh,
            TotalKwh = totalKwh,
            TotalAmount = totalAmount,
            AbnormalMonthsCount = abnormalMonthsCount,
            Items = items
        };
    }

    public async Task<RoomUtilityPreviewDto> GetRoomUtilityPreviewAsync(
        Guid roomId,
        string? billingMonth = null,
        CancellationToken cancellationToken = default)
    {
        var room = await LoadAndAuthorizeRoomReadAsync(roomId, cancellationToken);

        var normalizedMonth = string.IsNullOrWhiteSpace(billingMonth)
            ? _dateTimeProvider.Today.ToString("yyyy-MM")
            : billingMonth.Trim();

        if (!BillingMonthRegex.IsMatch(normalizedMonth))
        {
            throw new BusinessRuleException("FR-19", "Kỳ tháng dự toán dịch vụ phải có định dạng YYYY-MM hợp lệ.");
        }

        var rates = await _utilityPriceService.GetCurrentRatesAsync(cancellationToken);

        var activeContract = await _dbContext.Contracts
            .IgnoreQueryFilters()
            .AsNoTracking()
            .Where(c => !c.IsDeleted && c.RoomId == room.Id && c.Status == ContractStatus.Active)
            .Include(c => c.RepresentativeTenant)
            .Include(c => c.Members)
            .FirstOrDefaultAsync(cancellationToken);

        var reading = await _dbContext.ElectricityReadings
            .IgnoreQueryFilters()
            .AsNoTracking()
            .FirstOrDefaultAsync(
                er => er.RoomId == room.Id && er.BillingMonth == normalizedMonth,
                cancellationToken);

        var occupantsCount = activeContract is not null ? 1 + activeContract.Members.Count : 0;
        var vehicleCount = activeContract?.VehicleCount ?? 0;
        var roomPrice = activeContract?.MonthlyRent ?? room.BasePrice;
        var usageKwh = reading?.UsageKwh ?? 0;

        var breakdown = UtilityFeeCalculator.Calculate(
            new UtilityFeeCalculationInput
            {
                RoomPrice = roomPrice,
                ElectricityUsageKwh = usageKwh,
                OccupantsCount = occupantsCount,
                VehicleCount = vehicleCount
            },
            rates);

        return new RoomUtilityPreviewDto
        {
            RoomId = room.Id,
            RoomNumber = room.RoomNumber,
            BuildingName = room.Building?.Name ?? string.Empty,
            BillingMonth = normalizedMonth,
            HasActiveContract = activeContract is not null,
            ContractCode = activeContract?.ContractCode,
            RepresentativeName = activeContract?.RepresentativeTenant.FullName,
            HasElectricityReading = reading is not null,
            ElectricityOldIndex = reading?.OldIndex ?? 0,
            ElectricityNewIndex = reading?.NewIndex ?? 0,
            RoomPrice = breakdown.RoomPriceSnapshot,
            ElectricityUsageKwh = breakdown.ElectricityUsageKwh,
            ElectricityUnitPrice = breakdown.ElectricityPriceSnapshot,
            ElectricityAmount = breakdown.ElectricityAmount,
            OccupantsCount = breakdown.WaterOccupantsCount,
            WaterUnitPricePerPerson = breakdown.WaterPriceSnapshot,
            WaterAmount = breakdown.WaterAmount,
            InternetUnitPricePerPerson = breakdown.InternetPriceSnapshot,
            InternetAmount = breakdown.InternetAmount,
            WasteUnitPricePerRoom = breakdown.WastePriceSnapshot,
            WasteAmount = breakdown.WasteAmount,
            VehicleCount = breakdown.VehicleCountSnapshot,
            ParkingUnitPricePerVehicle = breakdown.ParkingPriceSnapshot,
            ParkingAmount = breakdown.ParkingAmount,
            TotalUtilitiesAmount = breakdown.TotalUtilitiesAmount,
            TotalMonthlyEstimate = breakdown.TotalAmount
        };
    }

    private async Task<Room> LoadAndAuthorizeRoomReadAsync(
        Guid roomId,
        CancellationToken cancellationToken)
    {
        if (!_currentUserService.IsOwner && !_currentUserService.IsManager && !_currentUserService.IsTenant)
        {
            throw new ForbiddenAccessException("Bạn không có quyền xem lịch sử điện hoặc chi phí dịch vụ của phòng này.");
        }

        var room = await _dbContext.Rooms
            .IgnoreQueryFilters()
            .AsNoTracking()
            .Include(r => r.Building)
            .FirstOrDefaultAsync(r => !r.IsDeleted && r.Id == roomId, cancellationToken);

        if (room is null)
        {
            throw new NotFoundException("Phòng trọ", roomId);
        }

        if (_currentUserService.IsManager)
        {
            EnsureBuildingScope(room.BuildingId);
        }
        else if (_currentUserService.IsTenant)
        {
            var currentUserId = _currentUserService.UserId;
            var ownsRoom = currentUserId.HasValue && await _dbContext.Contracts
                .IgnoreQueryFilters()
                .AsNoTracking()
                .AnyAsync(
                    c => !c.IsDeleted
                         && c.RoomId == room.Id
                         && c.RepresentativeTenant.UserId == currentUserId.Value,
                    cancellationToken);

            if (!ownsRoom)
            {
                throw new ForbiddenAccessException("Bạn chỉ được phép xem lịch sử điện và dịch vụ của phòng mình đang thuê.");
            }
        }

        return room;
    }

    private static (decimal? Avg3, decimal? ExactAvg, int HistoryCount) ComputeHistoryMetrics(
        List<ElectricityReading> priorReadingsDescending,
        int _)
    {
        var recentUsages = priorReadingsDescending
            .Where(r => r.UsageKwh > 0)
            .Take(BusinessRulesConstants.ElectricityAbnormalHistoryMonths)
            .Select(r => r.UsageKwh)
            .ToList();

        if (recentUsages.Count == 0)
        {
            return (null, null, 0);
        }

        var exactAvg = (decimal)recentUsages.Average();
        var roundedAvg = Math.Round(exactAvg, 1, MidpointRounding.AwayFromZero);
        return (roundedAvg, exactAvg, recentUsages.Count);
    }

    private static (bool IsAbnormal, decimal? Percentage, string? WarningMessage) EvaluateAnomaly(
        List<ElectricityReading> priorReadingsDescending,
        int usageKwh)
    {
        var (roundedAvg, exactAvg, historyCount) = ComputeHistoryMetrics(priorReadingsDescending, usageKwh);
        if (!exactAvg.HasValue || exactAvg.Value <= 0m)
        {
            return (false, null, null);
        }

        var percentage = Math.Round(usageKwh / exactAvg.Value * 100m, 1, MidpointRounding.AwayFromZero);
        var isAbnormal = usageKwh > exactAvg.Value * BusinessRulesConstants.ElectricityAbnormalThresholdMultiplier;
        var warning = isAbnormal
            ? $"Cảnh báo: Sản lượng {usageKwh} kWh vượt {percentage:0.#}% trung bình {historyCount} tháng gần nhất ({roundedAvg!.Value:0.#} kWh)."
            : null;

        return (isAbnormal, percentage, warning);
    }

    private static void ValidateMeterPhotoFile(MeterPhotoUploadItem file)
    {
        if (file.Length > BusinessRulesConstants.MaxMeterPhotoSizeBytes)
        {
            throw new BusinessRuleException(
                "FR-15",
                $"Ảnh công tơ \"{file.FileName}\" vượt quá giới hạn tối đa 5MB.");
        }

        var ext = Path.GetExtension(file.FileName);
        var isValidExt = !string.IsNullOrWhiteSpace(ext) && AllowedImageExtensions.Contains(ext);
        var isValidMime = !string.IsNullOrWhiteSpace(file.ContentType)
            && AllowedImageContentTypes.Contains(file.ContentType.Trim());

        if (!isValidExt || !isValidMime)
        {
            throw new BusinessRuleException(
                "FR-15",
                $"Tệp \"{file.FileName}\" không hợp lệ. Chỉ chấp nhận ảnh JPG, PNG hoặc WebP.");
        }
    }

    private string GetPrivateDocumentsBucket()
    {
        var configured = _configuration["Supabase:Storage:PrivateDocumentsBucket"];
        return string.IsNullOrWhiteSpace(configured) ? DefaultPrivateDocumentsBucket : configured.Trim();
    }

    private void EnsureOwnerOrManager()
    {
        if (!_currentUserService.IsOwner && !_currentUserService.IsManager)
        {
            throw new ForbiddenAccessException("Bạn không có quyền ghi hoặc quản lý chỉ số điện.");
        }
    }

    private void EnsureBuildingScope(Guid buildingId)
    {
        if (_currentUserService.IsOwner)
        {
            return;
        }

        if (_currentUserService.IsManager && _currentUserService.AssignedBuildingIds.Contains(buildingId))
        {
            return;
        }

        throw new ForbiddenAccessException("Bạn không có quyền truy cập chỉ số điện của dãy trọ khác.");
    }

    private static (string Code, string Label) GetRoomStatusMeta(RoomStatus status)
    {
        return status switch
        {
            RoomStatus.Empty => ("EMPTY", "Trống"),
            RoomStatus.Occupied => ("OCCUPIED", "Đang thuê"),
            RoomStatus.Deposited => ("DEPOSITED", "Đã đặt cọc"),
            RoomStatus.Maintenance => ("MAINTENANCE", "Bảo trì"),
            _ => ("UNKNOWN", "Không xác định")
        };
    }

    private static async Task ValidateOrThrowAsync<T>(
        IValidator<T> validator,
        T model,
        CancellationToken cancellationToken)
    {
        var result = await validator.ValidateAsync(model, cancellationToken);
        if (result.IsValid)
        {
            return;
        }

        var errors = result.Errors
            .GroupBy(e => e.PropertyName)
            .ToDictionary(
                g => g.Key,
                g => g.Select(e => e.ErrorMessage).Distinct().ToArray());

        throw new ValidationException(errors);
    }
}
