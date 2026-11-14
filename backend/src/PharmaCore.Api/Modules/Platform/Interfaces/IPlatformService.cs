using PharmaCore.Api.Modules.Platform.DTOs;

namespace PharmaCore.Api.Modules.Platform.Interfaces;

public interface IPlatformService
{
    Task<PlatformStatusResponse> GetStatusAsync(CancellationToken cancellationToken);
}
