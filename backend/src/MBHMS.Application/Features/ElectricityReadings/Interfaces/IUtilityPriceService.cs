using MBHMS.Application.Features.ElectricityReadings.DTOs;
using MBHMS.Application.Features.ElectricityReadings.Services;

namespace MBHMS.Application.Features.ElectricityReadings.Interfaces;

public interface IUtilityPriceService
{
    Task<UtilityPricesDto> GetCurrentPricesAsync(CancellationToken cancellationToken = default);
    Task<UtilityPriceRates> GetCurrentRatesAsync(CancellationToken cancellationToken = default);
    Task<UtilityPricesDto> UpdatePricesAsync(UpdateUtilityPricesRequestDto request, CancellationToken cancellationToken = default);
}
