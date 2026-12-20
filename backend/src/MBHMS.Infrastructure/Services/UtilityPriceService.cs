using FluentValidation;
using MBHMS.Application.Common.Interfaces;
using MBHMS.Application.Features.ElectricityReadings.DTOs;
using MBHMS.Application.Features.ElectricityReadings.Interfaces;
using MBHMS.Application.Features.ElectricityReadings.Services;
using MBHMS.Domain.Constants;
using MBHMS.Domain.Entities;
using MBHMS.Domain.Exceptions;
using Microsoft.EntityFrameworkCore;
using ValidationException = MBHMS.Domain.Exceptions.ValidationException;

namespace MBHMS.Infrastructure.Services;

public class UtilityPriceService : IUtilityPriceService
{
    private readonly IApplicationDbContext _dbContext;
    private readonly ICurrentUserService _currentUserService;
    private readonly IValidator<UpdateUtilityPricesRequestDto> _updateValidator;

    public UtilityPriceService(
        IApplicationDbContext dbContext,
        ICurrentUserService currentUserService,
        IValidator<UpdateUtilityPricesRequestDto> updateValidator)
    {
        _dbContext = dbContext;
        _currentUserService = currentUserService;
        _updateValidator = updateValidator;
    }

    public async Task<UtilityPricesDto> GetCurrentPricesAsync(CancellationToken cancellationToken = default)
    {
        var setting = await _dbContext.UtilityPriceSettings
            .IgnoreQueryFilters()
            .AsNoTracking()
            .Where(x => !x.IsDeleted)
            .OrderByDescending(x => x.UpdatedAt)
            .FirstOrDefaultAsync(cancellationToken);

        if (setting is null)
        {
            return new UtilityPricesDto
            {
                ElectricityUnitPrice = BusinessRulesConstants.ElectricityUnitPrice,
                WaterUnitPricePerPerson = BusinessRulesConstants.WaterUnitPricePerPerson,
                InternetUnitPricePerPerson = BusinessRulesConstants.InternetUnitPricePerPerson,
                WasteUnitPricePerRoom = BusinessRulesConstants.WasteUnitPricePerRoom,
                ParkingUnitPricePerVehicle = BusinessRulesConstants.ParkingUnitPricePerVehicle,
                IsCustomized = false,
                UpdatedAt = null
            };
        }

        return MapToDto(setting);
    }

    public async Task<UtilityPriceRates> GetCurrentRatesAsync(CancellationToken cancellationToken = default)
    {
        var dto = await GetCurrentPricesAsync(cancellationToken);
        return new UtilityPriceRates
        {
            ElectricityUnitPrice = dto.ElectricityUnitPrice,
            WaterUnitPricePerPerson = dto.WaterUnitPricePerPerson,
            InternetUnitPricePerPerson = dto.InternetUnitPricePerPerson,
            WasteUnitPricePerRoom = dto.WasteUnitPricePerRoom,
            ParkingUnitPricePerVehicle = dto.ParkingUnitPricePerVehicle
        };
    }

    public async Task<UtilityPricesDto> UpdatePricesAsync(
        UpdateUtilityPricesRequestDto request,
        CancellationToken cancellationToken = default)
    {
        if (!_currentUserService.IsOwner)
        {
            throw new ForbiddenAccessException("Chỉ Chủ nhà mới có quyền điều chỉnh đơn giá dịch vụ.");
        }

        var validationResult = await _updateValidator.ValidateAsync(request, cancellationToken);
        if (!validationResult.IsValid)
        {
            var errors = validationResult.Errors
                .GroupBy(e => e.PropertyName)
                .ToDictionary(
                    g => g.Key,
                    g => g.Select(e => e.ErrorMessage).Distinct().ToArray());

            throw new ValidationException(errors);
        }

        var existing = await _dbContext.UtilityPriceSettings
            .IgnoreQueryFilters()
            .Where(x => !x.IsDeleted)
            .OrderByDescending(x => x.UpdatedAt)
            .FirstOrDefaultAsync(cancellationToken);

        if (existing is null)
        {
            existing = new UtilityPriceSetting
            {
                Id = Guid.CreateVersion7(),
                ElectricityUnitPrice = request.ElectricityUnitPrice,
                WaterUnitPricePerPerson = request.WaterUnitPricePerPerson,
                InternetUnitPricePerPerson = request.InternetUnitPricePerPerson,
                WasteUnitPricePerRoom = request.WasteUnitPricePerRoom,
                ParkingUnitPricePerVehicle = request.ParkingUnitPricePerVehicle
            };

            await _dbContext.UtilityPriceSettings.AddAsync(existing, cancellationToken);
        }
        else
        {
            existing.ElectricityUnitPrice = request.ElectricityUnitPrice;
            existing.WaterUnitPricePerPerson = request.WaterUnitPricePerPerson;
            existing.InternetUnitPricePerPerson = request.InternetUnitPricePerPerson;
            existing.WasteUnitPricePerRoom = request.WasteUnitPricePerRoom;
            existing.ParkingUnitPricePerVehicle = request.ParkingUnitPricePerVehicle;
        }

        await _dbContext.SaveChangesAsync(cancellationToken);

        return MapToDto(existing);
    }

    private static UtilityPricesDto MapToDto(UtilityPriceSetting setting)
    {
        return new UtilityPricesDto
        {
            ElectricityUnitPrice = setting.ElectricityUnitPrice,
            WaterUnitPricePerPerson = setting.WaterUnitPricePerPerson,
            InternetUnitPricePerPerson = setting.InternetUnitPricePerPerson,
            WasteUnitPricePerRoom = setting.WasteUnitPricePerRoom,
            ParkingUnitPricePerVehicle = setting.ParkingUnitPricePerVehicle,
            IsCustomized = true,
            UpdatedAt = setting.UpdatedAt
        };
    }
}
