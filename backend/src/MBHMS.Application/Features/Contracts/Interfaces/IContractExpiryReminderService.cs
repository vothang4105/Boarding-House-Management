using MBHMS.Application.Features.Contracts.DTOs;

namespace MBHMS.Application.Features.Contracts.Interfaces;

public interface IContractExpiryReminderService
{
    Task<IReadOnlyList<ExpiringContractSummaryDto>> GetExpiringContractsAsync(
        int withinDays = 30,
        CancellationToken cancellationToken = default);

    Task<ContractExpiryReminderRunResultDto> ProcessExpiringContractsAsync(
        CancellationToken cancellationToken = default);
}
