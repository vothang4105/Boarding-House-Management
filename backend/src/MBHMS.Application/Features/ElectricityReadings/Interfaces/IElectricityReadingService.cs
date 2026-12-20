using MBHMS.Application.Features.ElectricityReadings.DTOs;

namespace MBHMS.Application.Features.ElectricityReadings.Interfaces;

public interface IElectricityReadingService
{
    Task<ElectricityBuildingSheetDto> GetBuildingReadingsAsync(
        ElectricityReadingsQueryDto query,
        CancellationToken cancellationToken = default);

    Task<UpsertElectricityReadingResponseDto> UpsertReadingAsync(
        UpsertElectricityReadingRequestDto request,
        MeterPhotoUploadItem? meterPhoto = null,
        CancellationToken cancellationToken = default);

    Task<MeterPhotoSignedUrlDto> GetMeterPhotoSignedUrlAsync(
        Guid readingId,
        CancellationToken cancellationToken = default);

    Task<SyncElectricityReadingsBatchResponseDto> SyncBatchAsync(
        SyncElectricityReadingsBatchRequestDto request,
        CancellationToken cancellationToken = default);
}
