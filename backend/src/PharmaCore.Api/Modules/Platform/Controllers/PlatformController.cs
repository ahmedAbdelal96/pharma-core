using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using PharmaCore.Api.Common.Authorization;
using PharmaCore.Api.Modules.Platform.DTOs;
using PharmaCore.Api.Modules.Platform.Interfaces;

namespace PharmaCore.Api.Modules.Platform.Controllers;

[ApiController]
[Authorize(Policy = AuthPolicies.ProtectedApi)]
[Route("api/platform")]
public sealed class PlatformController(IPlatformService platformService) : ControllerBase
{
    [HttpGet("status")]
    [ProducesResponseType<PlatformStatusResponse>(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status503ServiceUnavailable)]
    public async Task<ActionResult<PlatformStatusResponse>> GetStatus(CancellationToken cancellationToken)
    {
        var response = await platformService.GetStatusAsync(cancellationToken);
        return response.DatabaseConnected ? Ok(response) : StatusCode(StatusCodes.Status503ServiceUnavailable, response);
    }

    [AllowAnonymous]
    [HttpGet("database-identity")]
    [ProducesResponseType<DatabaseIdentityResponse>(StatusCodes.Status200OK)]
    public async Task<ActionResult<DatabaseIdentityResponse>> GetDatabaseIdentity(CancellationToken cancellationToken)
        => Ok(await platformService.GetDatabaseIdentityAsync(cancellationToken));

    [HttpGet("logs")]
    [RequirePermission("identity.audit.view")]
    [ProducesResponseType<PlatformLogsResponse>(StatusCodes.Status200OK)]
    public async Task<ActionResult<PlatformLogsResponse>> GetLogs([FromQuery] QueryPlatformLogsRequest request, CancellationToken cancellationToken)
        => Ok(await platformService.QueryLogsAsync(request, cancellationToken));

    [HttpGet("logs/days")]
    [RequirePermission("identity.audit.view")]
    [ProducesResponseType<IReadOnlyList<PlatformLogDayResponse>>(StatusCodes.Status200OK)]
    public async Task<ActionResult<IReadOnlyList<PlatformLogDayResponse>>> GetLogDays(CancellationToken cancellationToken)
        => Ok(await platformService.GetLogDaysAsync(cancellationToken));
}
