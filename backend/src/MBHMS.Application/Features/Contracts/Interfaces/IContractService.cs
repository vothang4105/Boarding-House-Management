using MBHMS.Application.Common.Models;
using MBHMS.Application.Features.Contracts.DTOs;

namespace MBHMS.Application.Features.Contracts.Interfaces;

public interface IContractService
{
    Task<PagedResponse<ContractListItemDto>> GetContractsAsync(
        ContractListQueryDto query,
        CancellationToken cancellationToken = default);

    Task<ContractDetailDto> GetContractByIdAsync(
        Guid id,
        CancellationToken cancellationToken = default);

    Task<ContractDetailDto> CreateContractAsync(
        CreateContractRequestDto request,
        CancellationToken cancellationToken = default);

    Task<ContractDetailDto> ActivateContractAsync(
        Guid id,
        CancellationToken cancellationToken = default);

    Task<ContractPdfStatusDto> UploadContractPdfAsync(
        Guid id,
        ContractPdfUploadItem file,
        CancellationToken cancellationToken = default);

    Task<ContractPdfSignedUrlDto> GetContractPdfSignedUrlAsync(
        Guid id,
        CancellationToken cancellationToken = default);

    Task<ContractDetailDto> RenewContractAsync(
        Guid id,
        RenewContractRequestDto request,
        CancellationToken cancellationToken = default);

    Task<TerminateContractResponseDto> TerminateContractAsync(
        Guid id,
        TerminateContractRequestDto request,
        CancellationToken cancellationToken = default);
}
