using PharmaCore.Api.Modules.Platform.DTOs;

namespace PharmaCore.Api.Modules.Platform.Interfaces;

public interface IPlatformService
{
    Task<PlatformStatusResponse> GetStatusAsync(CancellationToken cancellationToken);
    PlatformBusinessTimeResponse GetBusinessTime();
    Task<DatabaseIdentityResponse> GetDatabaseIdentityAsync(CancellationToken cancellationToken);
    Task<PlatformLogsResponse> QueryLogsAsync(QueryPlatformLogsRequest request, CancellationToken cancellationToken);
    Task<IReadOnlyList<PlatformLogDayResponse>> GetLogDaysAsync(CancellationToken cancellationToken);
}
