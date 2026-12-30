using PharmaCore.Api.Modules.Reports.DTOs;

namespace PharmaCore.Api.Modules.Reports.Interfaces;

public interface IOwnerAlertsService
{
    Task<OwnerAlertsResponse> GetAsync(CancellationToken cancellationToken = default);
}
