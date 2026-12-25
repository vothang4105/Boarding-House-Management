using System.Diagnostics;
using System.Globalization;
using System.Text;
using System.Text.Json;
using FluentValidation;
using MBHMS.Application.Common.Interfaces;
using MBHMS.Application.Common.Models;
using MBHMS.Application.Features.ElectricityReadings.Interfaces;
using MBHMS.Application.Features.ElectricityReadings.Services;
using MBHMS.Application.Features.Invoices.DTOs;
using MBHMS.Application.Features.Invoices.Interfaces;
using MBHMS.Domain.Common;
using MBHMS.Domain.Constants;
using MBHMS.Domain.Entities;
using MBHMS.Domain.Enums;
using MBHMS.Domain.Exceptions;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging;
using ValidationException = MBHMS.Domain.Exceptions.ValidationException;

namespace MBHMS.Infrastructure.Services;

public class InvoiceService : IInvoiceService
{
    private readonly IApplicationDbContext _dbContext;
    private readonly ICurrentUserService _currentUserService;
    private readonly IDateTimeProvider _dateTimeProvider;
    private readonly IUtilityPriceService _utilityPriceService;
    private readonly IEmailService _emailService;
    private readonly IConfiguration _configuration;
    private readonly ILogger<InvoiceService> _logger;
    private readonly IValidator<GenerateMonthlyInvoicesRequestDto> _generateValidator;
    private readonly IValidator<UpsertInvoiceExtraFeeRequestDto> _extraFeeValidator;
    private readonly IValidator<SendInvoicesBatchRequestDto> _sendBatchValidator;
    private readonly IValidator<MarkCashPaidRequestDto> _markCashPaidValidator;

    public InvoiceService(
        IApplicationDbContext dbContext,
        ICurrentUserService currentUserService,
        IDateTimeProvider dateTimeProvider,
        IUtilityPriceService utilityPriceService,
        IEmailService emailService,
        IConfiguration configuration,
        ILogger<InvoiceService> logger,
        IValidator<GenerateMonthlyInvoicesRequestDto> generateValidator,
        IValidator<UpsertInvoiceExtraFeeRequestDto> extraFeeValidator,
        IValidator<SendInvoicesBatchRequestDto> sendBatchValidator,
        IValidator<MarkCashPaidRequestDto> markCashPaidValidator)
    {
        _dbContext = dbContext;
        _currentUserService = currentUserService;
        _dateTimeProvider = dateTimeProvider;
        _utilityPriceService = utilityPriceService;
        _emailService = emailService;
        _configuration = configuration;
        _logger = logger;
        _generateValidator = generateValidator;
        _extraFeeValidator = extraFeeValidator;
        _sendBatchValidator = sendBatchValidator;
        _markCashPaidValidator = markCashPaidValidator;
    }

    public async Task<GenerateMonthlyInvoicesResultDto> GenerateMonthlyInvoicesAsync(
        GenerateMonthlyInvoicesRequestDto request,
        bool isSystemCronjob = false,
        CancellationToken cancellationToken = default)
    {
        if (!isSystemCronjob && !_currentUserService.IsOwner)
        {
            throw new ForbiddenAccessException("Chỉ Chủ nhà mới có quyền kích hoạt sinh hóa đơn hàng loạt.");
        }

        var normalizedRequest = request with
        {
            BillingMonth = (request.BillingMonth ?? string.Empty).Trim()
        };

        var validationResult = await _generateValidator.ValidateAsync(normalizedRequest, cancellationToken);
        if (!validationResult.IsValid)
        {
            var errors = validationResult.Errors
                .GroupBy(e => e.PropertyName)
                .ToDictionary(
                    g => g.Key,
                    g => g.Select(e => e.ErrorMessage).Distinct().ToArray());
            throw new ValidationException(errors);
        }

        var stopwatch = Stopwatch.StartNew();
        var billingMonth = normalizedRequest.BillingMonth;

        if (normalizedRequest.BuildingId.HasValue)
        {
            var buildingExists = await _dbContext.Buildings
                .IgnoreQueryFilters()
                .AsNoTracking()
                .AnyAsync(b => b.Id == normalizedRequest.BuildingId.Value && !b.IsDeleted, cancellationToken);

            if (!buildingExists)
            {
                throw new NotFoundException("Dãy trọ", normalizedRequest.BuildingId.Value);
            }
        }

        // 1. Nạp đơn giá dịch vụ hiện hành do Chủ nhà cấu hình (NOTE-07)
        var currentRates = await _utilityPriceService.GetCurrentRatesAsync(cancellationToken);

        // 2. Nạp toàn bộ hợp đồng ACTIVE theo lô (không N+1 queries - NFR-02)
        var contractsQuery = _dbContext.Contracts
            .IgnoreQueryFilters()
            .AsNoTracking()
            .Include(c => c.Room)
                .ThenInclude(r => r.Building)
            .Include(c => c.Members)
            .Where(c => !c.IsDeleted
                && c.Status == ContractStatus.Active
                && !c.Room.IsDeleted
                && !c.Room.Building.IsDeleted);

        if (normalizedRequest.BuildingId.HasValue)
        {
            contractsQuery = contractsQuery.Where(c => c.Room.BuildingId == normalizedRequest.BuildingId.Value);
        }

        var activeContracts = await contractsQuery
            .OrderBy(c => c.Room.Building.Name)
            .ThenBy(c => c.Room.RoomNumber)
            .ToListAsync(cancellationToken);

        if (activeContracts.Count == 0)
        {
            stopwatch.Stop();
            return new GenerateMonthlyInvoicesResultDto
            {
                BillingMonth = billingMonth,
                GeneratedCount = 0,
                SkippedExistingCount = 0,
                MissingElectricityReadingRooms = Array.Empty<MissingElectricityRoomDto>(),
                ExecutionTimeMs = stopwatch.ElapsedMilliseconds
            };
        }

        var contractIds = activeContracts.Select(c => c.Id).ToList();
        var roomIds = activeContracts.Select(c => c.RoomId).Distinct().ToList();

        // 3. Nạp các hóa đơn đã tồn tại trong kỳ để đảm bảo Idempotency & duy nhất InvoiceCode
        var existingInvoicesInMonth = await _dbContext.Invoices
            .IgnoreQueryFilters()
            .AsNoTracking()
            .Where(i => i.BillingMonth == billingMonth)
            .Select(i => new { i.ContractId, i.Status, i.IsDeleted, i.InvoiceCode })
            .ToListAsync(cancellationToken);

        var existingActiveContractIds = existingInvoicesInMonth
            .Where(i => !i.IsDeleted && i.Status != InvoiceStatus.Cancelled && contractIds.Contains(i.ContractId))
            .Select(i => i.ContractId)
            .ToHashSet();

        var usedInvoiceCodes = existingInvoicesInMonth
            .Select(i => i.InvoiceCode)
            .ToHashSet(StringComparer.OrdinalIgnoreCase);

        // 4. Nạp toàn bộ chỉ số điện kỳ tương ứng trong 1 truy vấn
        var readingsByRoomId = await _dbContext.ElectricityReadings
            .IgnoreQueryFilters()
            .AsNoTracking()
            .Where(er => er.BillingMonth == billingMonth && roomIds.Contains(er.RoomId))
            .ToDictionaryAsync(er => er.RoomId, cancellationToken);

        var dueDate = CalculateDueDate(billingMonth);
        var compactMonth = billingMonth.Replace("-", string.Empty);

        var missingRooms = new List<MissingElectricityRoomDto>();
        var skippedExistingCount = 0;
        var invoicesToInsert = new List<Invoice>();

        foreach (var contract in activeContracts)
        {
            if (existingActiveContractIds.Contains(contract.Id))
            {
                skippedExistingCount++;
                continue;
            }

            if (!readingsByRoomId.TryGetValue(contract.RoomId, out var reading))
            {
                missingRooms.Add(new MissingElectricityRoomDto
                {
                    RoomId = contract.RoomId,
                    RoomNumber = contract.Room.RoomNumber,
                    BuildingName = contract.Room.Building.Name
                });
                continue;
            }

            var occupantsCount = 1 + contract.Members.Count;
            var breakdown = UtilityFeeCalculator.Calculate(
                new UtilityFeeCalculationInput
                {
                    RoomPrice = contract.MonthlyRent,
                    ElectricityUsageKwh = reading.UsageKwh,
                    OccupantsCount = occupantsCount,
                    VehicleCount = contract.VehicleCount,
                    ExtraFeesAmount = 0m
                },
                currentRates);

            var invoiceCode = BuildUniqueInvoiceCode(compactMonth, contract.Room.RoomNumber, usedInvoiceCodes);

            invoicesToInsert.Add(new Invoice
            {
                Id = Guid.CreateVersion7(),
                InvoiceCode = invoiceCode,
                ContractId = contract.Id,
                RoomId = contract.RoomId,
                BillingMonth = billingMonth,
                RoomPriceSnapshot = breakdown.RoomPriceSnapshot,
                ElectricityUsageKwh = breakdown.ElectricityUsageKwh,
                ElectricityPriceSnapshot = breakdown.ElectricityPriceSnapshot,
                ElectricityAmount = breakdown.ElectricityAmount,
                WaterOccupantsCount = breakdown.WaterOccupantsCount,
                WaterPriceSnapshot = breakdown.WaterPriceSnapshot,
                WaterAmount = breakdown.WaterAmount,
                InternetOccupantsCount = breakdown.InternetOccupantsCount,
                InternetPriceSnapshot = breakdown.InternetPriceSnapshot,
                InternetAmount = breakdown.InternetAmount,
                WastePriceSnapshot = breakdown.WastePriceSnapshot,
                WasteAmount = breakdown.WasteAmount,
                VehicleCountSnapshot = breakdown.VehicleCountSnapshot,
                ParkingPriceSnapshot = breakdown.ParkingPriceSnapshot,
                ParkingAmount = breakdown.ParkingAmount,
                ExtraFeesAmount = 0m,
                TotalAmount = breakdown.TotalAmount,
                Status = InvoiceStatus.Draft,
                DueDate = dueDate,
                PaymentMethod = null,
                PaidAt = null
            });
        }

        // Chế độ thủ công nghiêm ngặt (docs/04_api_contract.md §7.2): chặn 400 nếu thiếu chỉ số điện
        if (!isSystemCronjob && !normalizedRequest.AllowPartial && missingRooms.Count > 0)
        {
            var missingRoomLabels = string.Join(", ", missingRooms.Select(m => m.RoomNumber));
            throw new BusinessRuleException(
                "FR-21",
                $"Còn {missingRooms.Count} phòng đang thuê chưa chốt chỉ số điện kỳ {billingMonth}: {missingRoomLabels}.");
        }

        if (invoicesToInsert.Count > 0)
        {
            await _dbContext.Invoices.AddRangeAsync(invoicesToInsert, cancellationToken);
            await _dbContext.SaveChangesAsync(cancellationToken);
        }

        stopwatch.Stop();

        return new GenerateMonthlyInvoicesResultDto
        {
            BillingMonth = billingMonth,
            GeneratedCount = invoicesToInsert.Count,
            SkippedExistingCount = skippedExistingCount,
            MissingElectricityReadingRooms = missingRooms,
            ExecutionTimeMs = stopwatch.ElapsedMilliseconds
        };
    }

    public async Task<InvoiceListResponseDto> GetInvoicesAsync(
        InvoiceListFilterDto filter,
        CancellationToken cancellationToken = default)
    {
        var page = Math.Max(1, filter.Page);
        var pageSize = Math.Clamp(filter.PageSize, 1, 100);

        if (!string.IsNullOrWhiteSpace(filter.BillingMonth))
        {
            var monthTrimmed = filter.BillingMonth.Trim();
            if (!DateTime.TryParseExact(monthTrimmed, "yyyy-MM", CultureInfo.InvariantCulture, DateTimeStyles.None, out _))
            {
                throw new BusinessRuleException("FR-22", "Kỳ hóa đơn phải đúng định dạng YYYY-MM.");
            }
        }

        if (_currentUserService.IsManager
            && filter.BuildingId.HasValue
            && !_currentUserService.AssignedBuildingIds.Contains(filter.BuildingId.Value))
        {
            throw new ForbiddenAccessException("Bạn không có quyền xem danh sách hóa đơn của dãy trọ này.");
        }

        // Base query đã được bảo vệ bởi EF Core Global Query Filter (BR-14 cho Manager, ẩn DRAFT & cô lập Tenant)
        var baseQuery = _dbContext.Invoices
            .AsNoTracking()
            .Include(i => i.Room)
                .ThenInclude(r => r.Building)
            .Include(i => i.Contract)
                .ThenInclude(c => c.RepresentativeTenant)
            .AsQueryable();

        if (!string.IsNullOrWhiteSpace(filter.BillingMonth))
        {
            var month = filter.BillingMonth.Trim();
            baseQuery = baseQuery.Where(i => i.BillingMonth == month);
        }

        if (filter.BuildingId.HasValue)
        {
            baseQuery = baseQuery.Where(i => i.Room.BuildingId == filter.BuildingId.Value);
        }

        if (!string.IsNullOrWhiteSpace(filter.Search))
        {
            var kw = filter.Search.Trim().ToLower();
            baseQuery = baseQuery.Where(i =>
                i.InvoiceCode.ToLower().Contains(kw) ||
                i.Room.RoomNumber.ToLower().Contains(kw) ||
                i.Contract.RepresentativeTenant.FullName.ToLower().Contains(kw) ||
                i.Contract.RepresentativeTenant.PhoneNumber.Contains(kw));
        }

        // Tính KPI tổng hợp trên phạm vi (kỳ tháng / dãy / từ khóa) trước khi lọc theo 1 trạng thái cụ thể
        var kpiRows = await baseQuery
            .Select(i => new { i.Status, i.TotalAmount })
            .ToListAsync(cancellationToken);

        var summary = new InvoiceKpiSummaryDto
        {
            TotalInvoices = kpiRows.Count,
            DraftCount = kpiRows.Count(x => x.Status == InvoiceStatus.Draft),
            SentCount = kpiRows.Count(x => x.Status == InvoiceStatus.Sent),
            PaidCount = kpiRows.Count(x => x.Status == InvoiceStatus.Paid),
            OverdueCount = kpiRows.Count(x => x.Status == InvoiceStatus.Overdue),
            TotalExpectedAmount = kpiRows
                .Where(x => x.Status != InvoiceStatus.Cancelled)
                .Sum(x => x.TotalAmount),
            TotalPaidAmount = kpiRows
                .Where(x => x.Status == InvoiceStatus.Paid)
                .Sum(x => x.TotalAmount),
            TotalUnpaidAmount = kpiRows
                .Where(x => x.Status == InvoiceStatus.Sent || x.Status == InvoiceStatus.Overdue)
                .Sum(x => x.TotalAmount)
        };

        var filteredQuery = baseQuery;
        if (!string.IsNullOrWhiteSpace(filter.Status))
        {
            if (!Enum.TryParse<InvoiceStatus>(filter.Status.Trim(), true, out var parsedStatus))
            {
                throw new BusinessRuleException("FR-27", "Trạng thái hóa đơn lọc không hợp lệ.");
            }

            if (_currentUserService.IsTenant && parsedStatus == InvoiceStatus.Draft)
            {
                return new InvoiceListResponseDto
                {
                    Invoices = new PagedResponse<InvoiceSummaryDto>(Array.Empty<InvoiceSummaryDto>(), 0, page, pageSize),
                    Summary = summary
                };
            }

            filteredQuery = filteredQuery.Where(i => i.Status == parsedStatus);
        }

        var totalCount = await filteredQuery.CountAsync(cancellationToken);
        var todayLocal = _dateTimeProvider.Today;

        var items = await filteredQuery
            .OrderByDescending(i => i.BillingMonth)
            .ThenBy(i => i.Room.Building.Name)
            .ThenBy(i => i.Room.RoomNumber)
            .Skip((page - 1) * pageSize)
            .Take(pageSize)
            .ToListAsync(cancellationToken);

        var mapped = items.Select(i => new InvoiceSummaryDto
        {
            Id = i.Id,
            InvoiceCode = i.InvoiceCode,
            ContractId = i.ContractId,
            BillingMonth = i.BillingMonth,
            Status = FormatStatus(i.Status),
            DueDate = i.DueDate,
            OverdueDays = CalculateOverdueDays(i.Status, i.DueDate, todayLocal),
            RoomId = i.RoomId,
            RoomNumber = i.Room.RoomNumber,
            BuildingId = i.Room.BuildingId,
            BuildingName = i.Room.Building.Name,
            RepresentativeTenantName = i.Contract.RepresentativeTenant.FullName,
            RepresentativeTenantPhone = i.Contract.RepresentativeTenant.PhoneNumber,
            RoomPriceSnapshot = i.RoomPriceSnapshot,
            TotalUtilitiesAmount = i.ElectricityAmount + i.WaterAmount + i.InternetAmount + i.WasteAmount + i.ParkingAmount,
            ExtraFeesAmount = i.ExtraFeesAmount,
            TotalAmount = i.TotalAmount,
            PaymentMethod = FormatPaymentMethod(i.PaymentMethod),
            PaidAt = i.PaidAt,
            CreatedAt = i.CreatedAt
        }).ToList();

        return new InvoiceListResponseDto
        {
            Invoices = new PagedResponse<InvoiceSummaryDto>(mapped, totalCount, page, pageSize),
            Summary = summary
        };
    }

    public async Task<InvoiceDetailDto> GetInvoiceByIdAsync(
        Guid id,
        CancellationToken cancellationToken = default)
    {
        var invoice = await _dbContext.Invoices
            .IgnoreQueryFilters()
            .AsNoTracking()
            .Include(i => i.Room)
                .ThenInclude(r => r.Building)
            .Include(i => i.Contract)
                .ThenInclude(c => c.RepresentativeTenant)
            .Include(i => i.ExtraFees)
            .Include(i => i.PaymentTransactions)
            .FirstOrDefaultAsync(i => i.Id == id && !i.IsDeleted, cancellationToken);

        if (invoice is null)
        {
            throw new NotFoundException("Hóa đơn", id);
        }

        if (_currentUserService.IsManager)
        {
            if (invoice.Room.Building.ManagerId != _currentUserService.UserId)
            {
                throw new ForbiddenAccessException("Bạn không có quyền xem hóa đơn thuộc dãy trọ khác.");
            }
        }
        else if (_currentUserService.IsTenant)
        {
            if (invoice.Contract.RepresentativeTenant.UserId != _currentUserService.UserId)
            {
                throw new ForbiddenAccessException("Bạn không có quyền xem hóa đơn của phòng khác.");
            }

            if (invoice.Status == InvoiceStatus.Draft)
            {
                throw new NotFoundException("Hóa đơn", id);
            }
        }
        else if (!_currentUserService.IsOwner)
        {
            throw new ForbiddenAccessException("Bạn không có quyền truy cập hóa đơn này.");
        }

        var reading = await _dbContext.ElectricityReadings
            .IgnoreQueryFilters()
            .AsNoTracking()
            .Where(er => er.RoomId == invoice.RoomId && er.BillingMonth == invoice.BillingMonth)
            .Select(er => new { er.OldIndex, er.NewIndex })
            .FirstOrDefaultAsync(cancellationToken);

        var todayLocal = _dateTimeProvider.Today;

        return new InvoiceDetailDto
        {
            Id = invoice.Id,
            InvoiceCode = invoice.InvoiceCode,
            ContractId = invoice.ContractId,
            BillingMonth = invoice.BillingMonth,
            Status = FormatStatus(invoice.Status),
            DueDate = invoice.DueDate,
            OverdueDays = CalculateOverdueDays(invoice.Status, invoice.DueDate, todayLocal),
            Room = new InvoiceRoomBriefDto
            {
                Id = invoice.RoomId,
                RoomNumber = invoice.Room.RoomNumber,
                BuildingId = invoice.Room.BuildingId,
                BuildingName = invoice.Room.Building.Name
            },
            RepresentativeTenant = new InvoiceTenantBriefDto
            {
                Id = invoice.Contract.RepresentativeTenantId,
                FullName = invoice.Contract.RepresentativeTenant.FullName,
                PhoneNumber = invoice.Contract.RepresentativeTenant.PhoneNumber
            },
            LineItems = new InvoiceLineItemsDto
            {
                RoomPriceSnapshot = invoice.RoomPriceSnapshot,
                ElectricityOldIndex = reading?.OldIndex,
                ElectricityNewIndex = reading?.NewIndex,
                ElectricityUsageKwh = invoice.ElectricityUsageKwh,
                ElectricityPriceSnapshot = invoice.ElectricityPriceSnapshot,
                ElectricityAmount = invoice.ElectricityAmount,
                WaterOccupantsCount = invoice.WaterOccupantsCount,
                WaterPriceSnapshot = invoice.WaterPriceSnapshot,
                WaterAmount = invoice.WaterAmount,
                InternetOccupantsCount = invoice.InternetOccupantsCount,
                InternetPriceSnapshot = invoice.InternetPriceSnapshot,
                InternetAmount = invoice.InternetAmount,
                WastePriceSnapshot = invoice.WastePriceSnapshot,
                WasteAmount = invoice.WasteAmount,
                VehicleCountSnapshot = invoice.VehicleCountSnapshot,
                ParkingPriceSnapshot = invoice.ParkingPriceSnapshot,
                ParkingAmount = invoice.ParkingAmount,
                ExtraFeesAmount = invoice.ExtraFeesAmount
            },
            ExtraFees = invoice.ExtraFees
                .OrderBy(ef => ef.CreatedAt)
                .Select(ef => new InvoiceExtraFeeItemDto
                {
                    Id = ef.Id,
                    FeeName = ef.FeeName,
                    Amount = ef.Amount,
                    Description = ef.Description,
                    CreatedAt = ef.CreatedAt
                })
                .ToList(),
            PaymentTransactions = invoice.PaymentTransactions
                .OrderBy(pt => pt.TransactionDate)
                .Select(pt => new InvoicePaymentTransactionItemDto
                {
                    Id = pt.Id,
                    ExternalTransactionId = pt.ExternalTransactionId,
                    Amount = pt.Amount,
                    PaymentMethod = FormatPaymentMethod(pt.PaymentMethod) ?? "CASH",
                    TransactionDate = pt.TransactionDate,
                    CreatedAt = pt.CreatedAt
                })
                .ToList(),
            TotalAmount = invoice.TotalAmount,
            PaymentMethod = FormatPaymentMethod(invoice.PaymentMethod),
            PaidAt = invoice.PaidAt,
            CreatedAt = invoice.CreatedAt
        };
    }

    public async Task<InvoiceExtraFeesMutationResponseDto> AddExtraFeeAsync(
        Guid invoiceId,
        UpsertInvoiceExtraFeeRequestDto request,
        CancellationToken cancellationToken = default)
    {
        var normalized = await ValidateExtraFeeRequestAsync(request, cancellationToken);
        var invoice = await LoadMutableDraftInvoiceAsync(invoiceId, cancellationToken);

        var newExtraFeesAmount = invoice.ExtraFees.Sum(f => f.Amount) + normalized.Amount;
        var newTotalAmount = CalculateBaseAmount(invoice) + newExtraFeesAmount;

        if (newTotalAmount < 0m)
        {
            throw new BusinessRuleException(
                "FR-23",
                "Khoản giảm trừ vượt quá tổng tiền hóa đơn (tổng thanh toán không được nhỏ hơn 0 VNĐ).");
        }

        var extraFee = new InvoiceExtraFee
        {
            Id = Guid.CreateVersion7(),
            InvoiceId = invoice.Id,
            FeeName = normalized.FeeName,
            Amount = normalized.Amount,
            Description = normalized.Description,
            CreatedAt = _dateTimeProvider.NowOffset
        };

        await _dbContext.InvoiceExtraFees.AddAsync(extraFee, cancellationToken);
        invoice.ExtraFeesAmount = newExtraFeesAmount;
        invoice.TotalAmount = newTotalAmount;

        await _dbContext.SaveChangesAsync(cancellationToken);

        var orderedFees = invoice.ExtraFees
            .Append(extraFee)
            .DistinctBy(f => f.Id)
            .OrderBy(f => f.CreatedAt)
            .Select(MapExtraFee)
            .ToList();

        return new InvoiceExtraFeesMutationResponseDto
        {
            InvoiceId = invoice.Id,
            InvoiceCode = invoice.InvoiceCode,
            ExtraFeesAmount = invoice.ExtraFeesAmount,
            TotalAmount = invoice.TotalAmount,
            ExtraFees = orderedFees
        };
    }

    public async Task<InvoiceExtraFeesMutationResponseDto> UpdateExtraFeeAsync(
        Guid invoiceId,
        Guid feeId,
        UpsertInvoiceExtraFeeRequestDto request,
        CancellationToken cancellationToken = default)
    {
        var normalized = await ValidateExtraFeeRequestAsync(request, cancellationToken);
        var invoice = await LoadMutableDraftInvoiceAsync(invoiceId, cancellationToken);

        var targetFee = invoice.ExtraFees.FirstOrDefault(f => f.Id == feeId);
        if (targetFee is null)
        {
            throw new NotFoundException("Khoản phụ thu", feeId);
        }

        var newExtraFeesAmount = invoice.ExtraFees
            .Where(f => f.Id != feeId)
            .Sum(f => f.Amount) + normalized.Amount;
        var newTotalAmount = CalculateBaseAmount(invoice) + newExtraFeesAmount;

        if (newTotalAmount < 0m)
        {
            throw new BusinessRuleException(
                "FR-23",
                "Khoản giảm trừ vượt quá tổng tiền hóa đơn (tổng thanh toán không được nhỏ hơn 0 VNĐ).");
        }

        targetFee.FeeName = normalized.FeeName;
        targetFee.Amount = normalized.Amount;
        targetFee.Description = normalized.Description;

        invoice.ExtraFeesAmount = newExtraFeesAmount;
        invoice.TotalAmount = newTotalAmount;

        await _dbContext.SaveChangesAsync(cancellationToken);

        return new InvoiceExtraFeesMutationResponseDto
        {
            InvoiceId = invoice.Id,
            InvoiceCode = invoice.InvoiceCode,
            ExtraFeesAmount = invoice.ExtraFeesAmount,
            TotalAmount = invoice.TotalAmount,
            ExtraFees = invoice.ExtraFees
                .OrderBy(f => f.CreatedAt)
                .Select(MapExtraFee)
                .ToList()
        };
    }

    public async Task<InvoiceExtraFeesMutationResponseDto> DeleteExtraFeeAsync(
        Guid invoiceId,
        Guid feeId,
        CancellationToken cancellationToken = default)
    {
        var invoice = await LoadMutableDraftInvoiceAsync(invoiceId, cancellationToken);

        var targetFee = invoice.ExtraFees.FirstOrDefault(f => f.Id == feeId);
        if (targetFee is null)
        {
            throw new NotFoundException("Khoản phụ thu", feeId);
        }

        var remainingFees = invoice.ExtraFees.Where(f => f.Id != feeId).ToList();
        var newExtraFeesAmount = remainingFees.Sum(f => f.Amount);
        var newTotalAmount = CalculateBaseAmount(invoice) + newExtraFeesAmount;

        if (newTotalAmount < 0m)
        {
            throw new BusinessRuleException(
                "FR-23",
                "Không thể xóa khoản phụ thu này vì sẽ khiến tổng thanh toán hóa đơn nhỏ hơn 0 VNĐ.");
        }

        _dbContext.InvoiceExtraFees.Remove(targetFee);
        invoice.ExtraFeesAmount = newExtraFeesAmount;
        invoice.TotalAmount = newTotalAmount;

        await _dbContext.SaveChangesAsync(cancellationToken);

        return new InvoiceExtraFeesMutationResponseDto
        {
            InvoiceId = invoice.Id,
            InvoiceCode = invoice.InvoiceCode,
            ExtraFeesAmount = invoice.ExtraFeesAmount,
            TotalAmount = invoice.TotalAmount,
            ExtraFees = remainingFees
                .OrderBy(f => f.CreatedAt)
                .Select(MapExtraFee)
                .ToList()
        };
    }

    public async Task<SendInvoiceResponseDto> SendInvoiceAsync(
        Guid invoiceId,
        CancellationToken cancellationToken = default)
    {
        if (!_currentUserService.IsOwner && !_currentUserService.IsManager)
        {
            throw new ForbiddenAccessException("Chỉ Chủ nhà hoặc Quản lý dãy mới có quyền phát hành hóa đơn.");
        }

        var invoice = await _dbContext.Invoices
            .IgnoreQueryFilters()
            .Include(i => i.Room)
                .ThenInclude(r => r.Building)
            .Include(i => i.Contract)
                .ThenInclude(c => c.RepresentativeTenant)
                    .ThenInclude(t => t.User)
            .FirstOrDefaultAsync(i => i.Id == invoiceId && !i.IsDeleted, cancellationToken);

        if (invoice is null)
        {
            throw new NotFoundException("Hóa đơn", invoiceId);
        }

        if (_currentUserService.IsManager && invoice.Room.Building.ManagerId != _currentUserService.UserId)
        {
            throw new ForbiddenAccessException("Bạn không có quyền phát hành hóa đơn thuộc dãy trọ khác.");
        }

        if (invoice.Status != InvoiceStatus.Draft)
        {
            throw new BusinessRuleException(
                "FR-24",
                "Chỉ có thể phát hành hóa đơn đang ở trạng thái Nháp.");
        }

        invoice.Status = InvoiceStatus.Sent;

        var notificationCreated = false;
        var tenant = invoice.Contract.RepresentativeTenant;
        if (tenant.UserId.HasValue && (tenant.User is null || !tenant.User.IsDeleted))
        {
            var notification = BuildInvoiceNotification(invoice, tenant.UserId.Value);
            await _dbContext.Notifications.AddAsync(notification, cancellationToken);
            notificationCreated = true;
        }

        // Lưu nguyên tử trạng thái SENT + Notification + AuditLogs trước khi gửi email ra ngoài
        await _dbContext.SaveChangesAsync(cancellationToken);

        var (emailSent, recipientEmail, emailWarning) =
            await TrySendInvoicePublishedEmailAsync(invoice, cancellationToken);

        return new SendInvoiceResponseDto
        {
            InvoiceId = invoice.Id,
            InvoiceCode = invoice.InvoiceCode,
            Status = FormatStatus(invoice.Status),
            NotificationCreated = notificationCreated,
            EmailSent = emailSent,
            RecipientEmail = recipientEmail,
            EmailWarning = emailWarning
        };
    }

    public async Task<SendInvoicesBatchResponseDto> SendInvoicesBatchAsync(
        SendInvoicesBatchRequestDto request,
        CancellationToken cancellationToken = default)
    {
        if (!_currentUserService.IsOwner && !_currentUserService.IsManager)
        {
            throw new ForbiddenAccessException("Chỉ Chủ nhà hoặc Quản lý dãy mới có quyền phát hành hóa đơn hàng loạt.");
        }

        var normalized = request with
        {
            BillingMonth = (request.BillingMonth ?? string.Empty).Trim()
        };

        var validationResult = await _sendBatchValidator.ValidateAsync(normalized, cancellationToken);
        if (!validationResult.IsValid)
        {
            var errors = validationResult.Errors
                .GroupBy(e => e.PropertyName)
                .ToDictionary(
                    g => g.Key,
                    g => g.Select(e => e.ErrorMessage).Distinct().ToArray());
            throw new ValidationException(errors);
        }

        if (normalized.BuildingId.HasValue)
        {
            var building = await _dbContext.Buildings
                .IgnoreQueryFilters()
                .AsNoTracking()
                .FirstOrDefaultAsync(b => b.Id == normalized.BuildingId.Value && !b.IsDeleted, cancellationToken);

            if (building is null)
            {
                throw new NotFoundException("Dãy trọ", normalized.BuildingId.Value);
            }

            if (_currentUserService.IsManager && building.ManagerId != _currentUserService.UserId)
            {
                throw new ForbiddenAccessException("Bạn không có quyền phát hành hóa đơn cho dãy trọ khác.");
            }
        }

        var query = _dbContext.Invoices
            .IgnoreQueryFilters()
            .Include(i => i.Room)
                .ThenInclude(r => r.Building)
            .Include(i => i.Contract)
                .ThenInclude(c => c.RepresentativeTenant)
                    .ThenInclude(t => t.User)
            .Where(i => !i.IsDeleted
                && i.BillingMonth == normalized.BillingMonth
                && i.Status == InvoiceStatus.Draft
                && !i.Room.IsDeleted
                && !i.Room.Building.IsDeleted);

        if (normalized.BuildingId.HasValue)
        {
            query = query.Where(i => i.Room.BuildingId == normalized.BuildingId.Value);
        }
        else if (_currentUserService.IsManager)
        {
            query = query.Where(i => i.Room.Building.ManagerId == _currentUserService.UserId);
        }

        var draftInvoices = await query
            .OrderBy(i => i.Room.Building.Name)
            .ThenBy(i => i.Room.RoomNumber)
            .ToListAsync(cancellationToken);

        if (draftInvoices.Count == 0)
        {
            return new SendInvoicesBatchResponseDto
            {
                BillingMonth = normalized.BillingMonth,
                SentCount = 0,
                NotificationsCreated = 0,
                EmailsSent = 0,
                EmailsFailedOrSkipped = 0,
                SentInvoiceCodes = Array.Empty<string>()
            };
        }

        var notificationsToAdd = new List<Notification>();
        foreach (var invoice in draftInvoices)
        {
            invoice.Status = InvoiceStatus.Sent;
            var tenant = invoice.Contract.RepresentativeTenant;
            if (tenant.UserId.HasValue && (tenant.User is null || !tenant.User.IsDeleted))
            {
                notificationsToAdd.Add(BuildInvoiceNotification(invoice, tenant.UserId.Value));
            }
        }

        if (notificationsToAdd.Count > 0)
        {
            await _dbContext.Notifications.AddRangeAsync(notificationsToAdd, cancellationToken);
        }

        await _dbContext.SaveChangesAsync(cancellationToken);

        var emailsSent = 0;
        var emailsFailedOrSkipped = 0;
        foreach (var invoice in draftInvoices)
        {
            var (sent, _, _) = await TrySendInvoicePublishedEmailAsync(invoice, cancellationToken);
            if (sent)
            {
                emailsSent++;
            }
            else
            {
                emailsFailedOrSkipped++;
            }
        }

        return new SendInvoicesBatchResponseDto
        {
            BillingMonth = normalized.BillingMonth,
            SentCount = draftInvoices.Count,
            NotificationsCreated = notificationsToAdd.Count,
            EmailsSent = emailsSent,
            EmailsFailedOrSkipped = emailsFailedOrSkipped,
            SentInvoiceCodes = draftInvoices.Select(i => i.InvoiceCode).ToList()
        };
    }

    public async Task<InvoiceQrPaymentDto> GetInvoiceQrAsync(
        Guid invoiceId,
        CancellationToken cancellationToken = default)
    {
        var invoice = await _dbContext.Invoices
            .IgnoreQueryFilters()
            .AsNoTracking()
            .Include(i => i.Room)
                .ThenInclude(r => r.Building)
            .Include(i => i.Contract)
                .ThenInclude(c => c.RepresentativeTenant)
            .FirstOrDefaultAsync(i => i.Id == invoiceId && !i.IsDeleted, cancellationToken);

        if (invoice is null)
        {
            throw new NotFoundException("Hóa đơn", invoiceId);
        }

        if (_currentUserService.IsManager)
        {
            if (invoice.Room.Building.ManagerId != _currentUserService.UserId)
            {
                throw new ForbiddenAccessException("Bạn không có quyền xem mã thanh toán của dãy trọ khác.");
            }
        }
        else if (_currentUserService.IsTenant)
        {
            if (invoice.Contract.RepresentativeTenant.UserId != _currentUserService.UserId)
            {
                throw new ForbiddenAccessException("Bạn không có quyền xem mã thanh toán của phòng khác.");
            }

            if (invoice.Status == InvoiceStatus.Draft)
            {
                throw new NotFoundException("Hóa đơn", invoiceId);
            }
        }
        else if (!_currentUserService.IsOwner)
        {
            throw new ForbiddenAccessException("Bạn không có quyền truy cập mã thanh toán này.");
        }

        if (invoice.Status is InvoiceStatus.Draft or InvoiceStatus.Cancelled)
        {
            throw new BusinessRuleException(
                "FR-25",
                "Chỉ có thể tạo mã thanh toán VietQR cho hóa đơn đã phát hành.");
        }

        var bankCode = (_configuration["SePay:BankCode"] ?? "MBBank").Trim();
        var bankName = (_configuration["SePay:BankName"] ?? "Ngân hàng TMCP Quân Đội").Trim();
        var accountNumber = (_configuration["SePay:AccountNumber"] ?? "0987654321").Trim();
        var accountHolder = (_configuration["SePay:AccountHolder"] ?? "NGUYEN THI LAN").Trim();
        var qrBaseUrl = (_configuration["SePay:QrBaseUrl"] ?? "https://qr.sepay.vn/img").Trim().TrimEnd('?');
        var qrTemplate = (_configuration["SePay:QrTemplate"] ?? "compact").Trim();

        var integerAmount = (long)Math.Round(invoice.TotalAmount, 0, MidpointRounding.AwayFromZero);
        var transferContent = invoice.InvoiceCode;
        var qrImageUrl =
            $"{qrBaseUrl}?acc={Uri.EscapeDataString(accountNumber)}&bank={Uri.EscapeDataString(bankCode)}&amount={integerAmount}&des={Uri.EscapeDataString(transferContent)}&template={Uri.EscapeDataString(qrTemplate)}";

        return new InvoiceQrPaymentDto
        {
            InvoiceId = invoice.Id,
            InvoiceCode = invoice.InvoiceCode,
            Status = FormatStatus(invoice.Status),
            TotalAmount = invoice.TotalAmount,
            BankCode = bankCode,
            BankName = bankName,
            AccountNumber = accountNumber,
            AccountHolder = accountHolder,
            TransferContent = transferContent,
            QrImageUrl = qrImageUrl,
            PaidAt = invoice.PaidAt
        };
    }

    public async Task<MarkCashPaidResponseDto> MarkCashPaidAsync(
        Guid invoiceId,
        MarkCashPaidRequestDto request,
        CancellationToken cancellationToken = default)
    {
        if (!_currentUserService.IsOwner && !_currentUserService.IsManager)
        {
            throw new ForbiddenAccessException("Chỉ Chủ nhà hoặc Quản lý dãy mới có quyền xác nhận thu tiền mặt.");
        }

        var normalizedNote = string.IsNullOrWhiteSpace(request.Note) ? null : request.Note.Trim();
        var normalizedRequest = new MarkCashPaidRequestDto { Note = normalizedNote };
        var validationResult = await _markCashPaidValidator.ValidateAsync(normalizedRequest, cancellationToken);
        if (!validationResult.IsValid)
        {
            var errors = validationResult.Errors
                .GroupBy(e => e.PropertyName)
                .ToDictionary(
                    g => g.Key,
                    g => g.Select(e => e.ErrorMessage).Distinct().ToArray());
            throw new ValidationException(errors);
        }

        var invoice = await _dbContext.Invoices
            .IgnoreQueryFilters()
            .Include(i => i.Room)
                .ThenInclude(r => r.Building)
            .Include(i => i.Contract)
                .ThenInclude(c => c.RepresentativeTenant)
                    .ThenInclude(t => t.User)
            .FirstOrDefaultAsync(i => i.Id == invoiceId && !i.IsDeleted, cancellationToken);

        if (invoice is null)
        {
            throw new NotFoundException("Hóa đơn", invoiceId);
        }

        if (_currentUserService.IsManager && invoice.Room.Building.ManagerId != _currentUserService.UserId)
        {
            throw new ForbiddenAccessException("Bạn không có quyền xác nhận thu tiền cho dãy trọ khác.");
        }

        if (invoice.Status == InvoiceStatus.Paid)
        {
            throw new BusinessRuleException("FR-25", "Hóa đơn này đã được thanh toán trước đó.");
        }

        if (invoice.Status is not (InvoiceStatus.Sent or InvoiceStatus.Overdue))
        {
            throw new BusinessRuleException(
                "FR-25",
                "Chỉ có thể xác nhận thu tiền mặt cho hóa đơn đã phát hành hoặc quá hạn.");
        }

        var now = _dateTimeProvider.NowOffset;
        var externalTxId = $"CASH-{invoice.InvoiceCode}-{now:yyyyMMddHHmmssfff}-{Guid.NewGuid().ToString("N")[..6].ToUpperInvariant()}";

        var payloadJson = JsonSerializer.Serialize(new
        {
            paymentMethod = "CASH",
            recordedByUserId = _currentUserService.UserId,
            recordedByEmail = _currentUserService.Email,
            note = normalizedNote
        });

        var transaction = new PaymentTransaction
        {
            Id = Guid.CreateVersion7(),
            InvoiceId = invoice.Id,
            ExternalTransactionId = externalTxId,
            Amount = invoice.TotalAmount,
            PaymentMethod = PaymentMethod.Cash,
            TransactionDate = now,
            GatewayResponsePayload = payloadJson,
            CreatedAt = now
        };

        await _dbContext.PaymentTransactions.AddAsync(transaction, cancellationToken);

        invoice.Status = InvoiceStatus.Paid;
        invoice.PaymentMethod = PaymentMethod.Cash;
        invoice.PaidAt = now;

        var notificationCreated = false;
        var tenant = invoice.Contract.RepresentativeTenant;
        if (tenant.UserId.HasValue && (tenant.User is null || !tenant.User.IsDeleted))
        {
            var totalFormatted = FormatVnd(invoice.TotalAmount);
            await _dbContext.Notifications.AddAsync(new Notification
            {
                Id = Guid.CreateVersion7(),
                UserId = tenant.UserId.Value,
                Title = $"Đã thanh toán hóa đơn {invoice.InvoiceCode}",
                Content = $"Hệ thống đã xác nhận thanh toán tiền mặt {totalFormatted} cho Phòng {invoice.Room.RoomNumber}.",
                Type = NotificationType.Invoice,
                IsRead = false,
                CreatedAt = now
            }, cancellationToken);
            notificationCreated = true;
        }

        await _dbContext.SaveChangesAsync(cancellationToken);

        var (emailSent, emailWarning) = await TrySendPaymentReceiptEmailAsync(
            invoice,
            paymentMethodLabel: "Tiền mặt",
            paidAt: now,
            note: normalizedNote,
            cancellationToken: cancellationToken);

        return new MarkCashPaidResponseDto
        {
            InvoiceId = invoice.Id,
            InvoiceCode = invoice.InvoiceCode,
            Status = FormatStatus(invoice.Status),
            PaymentMethod = "CASH",
            TotalAmount = invoice.TotalAmount,
            PaidAt = now,
            TransactionId = transaction.Id,
            ExternalTransactionId = externalTxId,
            NotificationCreated = notificationCreated,
            EmailSent = emailSent,
            EmailWarning = emailWarning
        };
    }

    private async Task<(bool EmailSent, string? Warning)> TrySendPaymentReceiptEmailAsync(
        Invoice invoice,
        string paymentMethodLabel,
        DateTimeOffset paidAt,
        string? note,
        CancellationToken cancellationToken)
    {
        var tenant = invoice.Contract.RepresentativeTenant;
        var recipientEmail = !string.IsNullOrWhiteSpace(tenant.User?.Email)
            ? tenant.User.Email.Trim()
            : tenant.Email?.Trim();

        if (string.IsNullOrWhiteSpace(recipientEmail))
        {
            return (false, "Khách thuê chưa có địa chỉ email để gửi biên lai.");
        }

        var frontendUrl = (_configuration["Frontend:BaseUrl"]
            ?? _configuration["FrontendUrl"]
            ?? "http://localhost:3000").TrimEnd('/');
        var actionUrl = $"{frontendUrl}/my-invoices";

        var (subject, htmlBody) = EmailTemplateBuilder.BuildPaymentReceiptEmail(
            recipientName: tenant.FullName,
            invoiceCode: invoice.InvoiceCode,
            billingMonth: invoice.BillingMonth,
            roomNumber: invoice.Room.RoomNumber,
            buildingName: invoice.Room.Building.Name,
            totalAmount: invoice.TotalAmount,
            paymentMethodLabel: paymentMethodLabel,
            paidAt: paidAt,
            note: note,
            actionUrl: actionUrl);

        try
        {
            await _emailService.SendEmailAsync(
                recipientEmail,
                subject,
                htmlBody,
                isHtml: true,
                cancellationToken: cancellationToken);
            return (true, null);
        }
        catch (Exception ex)
        {
            _logger.LogWarning(
                ex,
                "Không thể gửi email biên lai hóa đơn {InvoiceCode} tới {RecipientEmail}. Trạng thái PAID vẫn được bảo toàn.",
                invoice.InvoiceCode,
                recipientEmail);
            return (false, "Đã xác nhận thanh toán nhưng gửi email biên lai thất bại.");
        }
    }

    private static string FormatVnd(decimal amount)
    {
        return string.Format(
            CultureInfo.InvariantCulture,
            "{0:N0}",
            Math.Round(amount, 0, MidpointRounding.AwayFromZero))
            .Replace(",", ".") + "₫";
    }

    private Notification BuildInvoiceNotification(Invoice invoice, Guid recipientUserId)
    {
        var totalFormatted = string.Format(
            CultureInfo.InvariantCulture,
            "{0:N0}",
            Math.Round(invoice.TotalAmount, 0, MidpointRounding.AwayFromZero))
            .Replace(",", ".") + "₫";
        var dueDateText = invoice.DueDate.ToString("dd/MM/yyyy", CultureInfo.InvariantCulture);

        return new Notification
        {
            Id = Guid.CreateVersion7(),
            UserId = recipientUserId,
            Title = $"Hóa đơn kỳ {invoice.BillingMonth} · Phòng {invoice.Room.RoomNumber}",
            Content = $"Mã {invoice.InvoiceCode} · Tổng {totalFormatted} · Hạn thanh toán {dueDateText}.",
            Type = NotificationType.Invoice,
            IsRead = false,
            CreatedAt = _dateTimeProvider.NowOffset
        };
    }

    private async Task<(bool EmailSent, string? RecipientEmail, string? Warning)> TrySendInvoicePublishedEmailAsync(
        Invoice invoice,
        CancellationToken cancellationToken)
    {
        var tenant = invoice.Contract.RepresentativeTenant;
        var recipientEmail = !string.IsNullOrWhiteSpace(tenant.User?.Email)
            ? tenant.User.Email.Trim()
            : tenant.Email?.Trim();

        if (string.IsNullOrWhiteSpace(recipientEmail))
        {
            return (false, null, "Khách thuê chưa có địa chỉ email để gửi hóa đơn.");
        }

        var frontendUrl = (_configuration["Frontend:BaseUrl"]
            ?? _configuration["FrontendUrl"]
            ?? "http://localhost:3000").TrimEnd('/');
        var actionUrl = $"{frontendUrl}/my-invoices";

        var (subject, htmlBody) = EmailTemplateBuilder.BuildInvoicePublishedEmail(
            recipientName: tenant.FullName,
            invoiceCode: invoice.InvoiceCode,
            billingMonth: invoice.BillingMonth,
            roomNumber: invoice.Room.RoomNumber,
            buildingName: invoice.Room.Building.Name,
            dueDate: invoice.DueDate,
            roomPrice: invoice.RoomPriceSnapshot,
            electricityUsageKwh: invoice.ElectricityUsageKwh,
            electricityUnitPrice: invoice.ElectricityPriceSnapshot,
            electricityAmount: invoice.ElectricityAmount,
            waterOccupants: invoice.WaterOccupantsCount,
            waterUnitPrice: invoice.WaterPriceSnapshot,
            waterAmount: invoice.WaterAmount,
            internetOccupants: invoice.InternetOccupantsCount,
            internetUnitPrice: invoice.InternetPriceSnapshot,
            internetAmount: invoice.InternetAmount,
            wasteAmount: invoice.WasteAmount,
            vehicleCount: invoice.VehicleCountSnapshot,
            parkingUnitPrice: invoice.ParkingPriceSnapshot,
            parkingAmount: invoice.ParkingAmount,
            extraFeesAmount: invoice.ExtraFeesAmount,
            totalAmount: invoice.TotalAmount,
            actionUrl: actionUrl);

        try
        {
            await _emailService.SendEmailAsync(
                recipientEmail,
                subject,
                htmlBody,
                isHtml: true,
                cancellationToken: cancellationToken);
            return (true, recipientEmail, null);
        }
        catch (Exception ex)
        {
            _logger.LogWarning(
                ex,
                "Không thể gửi email hóa đơn {InvoiceCode} tới {RecipientEmail}. Hóa đơn vẫn giữ trạng thái SENT.",
                invoice.InvoiceCode,
                recipientEmail);
            return (false, recipientEmail, "Hóa đơn đã phát hành nhưng gửi email thất bại. Vui lòng kiểm tra cấu hình dịch vụ email.");
        }
    }

    private async Task<UpsertInvoiceExtraFeeRequestDto> ValidateExtraFeeRequestAsync(
        UpsertInvoiceExtraFeeRequestDto request,
        CancellationToken cancellationToken)
    {
        var normalized = request with
        {
            FeeName = (request.FeeName ?? string.Empty).Trim(),
            Description = string.IsNullOrWhiteSpace(request.Description)
                ? null
                : request.Description.Trim()
        };

        var validationResult = await _extraFeeValidator.ValidateAsync(normalized, cancellationToken);
        if (!validationResult.IsValid)
        {
            var errors = validationResult.Errors
                .GroupBy(e => e.PropertyName)
                .ToDictionary(
                    g => g.Key,
                    g => g.Select(e => e.ErrorMessage).Distinct().ToArray());
            throw new ValidationException(errors);
        }

        return normalized;
    }

    private async Task<Invoice> LoadMutableDraftInvoiceAsync(
        Guid invoiceId,
        CancellationToken cancellationToken)
    {
        if (!_currentUserService.IsOwner && !_currentUserService.IsManager)
        {
            throw new ForbiddenAccessException("Chỉ Chủ nhà hoặc Quản lý dãy mới có quyền điều chỉnh phụ thu hóa đơn.");
        }

        var invoice = await _dbContext.Invoices
            .IgnoreQueryFilters()
            .Include(i => i.Room)
                .ThenInclude(r => r.Building)
            .Include(i => i.ExtraFees)
            .FirstOrDefaultAsync(i => i.Id == invoiceId && !i.IsDeleted, cancellationToken);

        if (invoice is null)
        {
            throw new NotFoundException("Hóa đơn", invoiceId);
        }

        if (_currentUserService.IsManager && invoice.Room.Building.ManagerId != _currentUserService.UserId)
        {
            throw new ForbiddenAccessException("Bạn không có quyền điều chỉnh hóa đơn thuộc dãy trọ khác.");
        }

        if (invoice.Status != InvoiceStatus.Draft)
        {
            throw new BusinessRuleException(
                "FR-23",
                "Chỉ được phép thêm, sửa hoặc xóa khoản phụ thu khi hóa đơn đang ở trạng thái Nháp.");
        }

        return invoice;
    }

    private static decimal CalculateBaseAmount(Invoice invoice)
    {
        return invoice.RoomPriceSnapshot
            + invoice.ElectricityAmount
            + invoice.WaterAmount
            + invoice.InternetAmount
            + invoice.WasteAmount
            + invoice.ParkingAmount;
    }

    private static InvoiceExtraFeeItemDto MapExtraFee(InvoiceExtraFee ef)
    {
        return new InvoiceExtraFeeItemDto
        {
            Id = ef.Id,
            FeeName = ef.FeeName,
            Amount = ef.Amount,
            Description = ef.Description,
            CreatedAt = ef.CreatedAt
        };
    }

    private static DateOnly CalculateDueDate(string billingMonth)
    {
        var parts = billingMonth.Split('-');
        var year = int.Parse(parts[0], CultureInfo.InvariantCulture);
        var month = int.Parse(parts[1], CultureInfo.InvariantCulture);
        var nextMonthFirst = new DateOnly(year, month, 1).AddMonths(1);
        return new DateOnly(nextMonthFirst.Year, nextMonthFirst.Month, BusinessRulesConstants.InvoicePaymentDueDay);
    }

    private static string BuildUniqueInvoiceCode(
        string compactMonth,
        string roomNumber,
        HashSet<string> usedInvoiceCodes)
    {
        var sb = new StringBuilder();
        foreach (var ch in roomNumber)
        {
            if (char.IsLetterOrDigit(ch))
            {
                sb.Append(char.ToUpperInvariant(ch));
            }
        }

        var cleanRoom = sb.Length > 0 ? sb.ToString() : "ROOM";
        var baseCode = $"HD{compactMonth}{cleanRoom}";
        var candidate = baseCode;
        var suffix = 2;

        while (!usedInvoiceCodes.Add(candidate))
        {
            candidate = $"{baseCode}R{suffix}";
            suffix++;
        }

        return candidate;
    }

    private static int CalculateOverdueDays(InvoiceStatus status, DateOnly dueDate, DateOnly todayLocal)
    {
        if (status is InvoiceStatus.Paid or InvoiceStatus.Cancelled or InvoiceStatus.Draft)
        {
            return 0;
        }

        return todayLocal > dueDate ? todayLocal.DayNumber - dueDate.DayNumber : 0;
    }

    private static string FormatStatus(InvoiceStatus status)
    {
        return status.ToString().ToUpperInvariant();
    }

    private static string? FormatPaymentMethod(PaymentMethod? method)
    {
        return method switch
        {
            PaymentMethod.SePayVietQR => "SEPAY_VIETQR",
            PaymentMethod.Cash => "CASH",
            _ => null
        };
    }
}
