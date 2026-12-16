using PharmaCore.Api.Modules.LegacyImport.DTOs;

namespace PharmaCore.Api.Modules.LegacyImport.Interfaces;

public interface IUnifiedLegacyRefreshService
{
    LegacyRefreshModeResponse GetMode();
    Task<UnifiedLegacyRefreshResponse> StartAsync(StartUnifiedLegacyRefreshRequest request, CancellationToken cancellationToken = default);
    Task<UnifiedLegacyRefreshResponse> RetryAsync(Guid executionId, CancellationToken cancellationToken = default);
    Task<UnifiedLegacyRefreshResponse> GetAsync(Guid executionId, CancellationToken cancellationToken = default);
    Task<UnifiedLegacyRefreshResponse?> GetLatestAsync(CancellationToken cancellationToken = default);
}
