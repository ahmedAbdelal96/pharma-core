using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using System.Net;
using PharmaCore.Api.Common.Authorization;
using PharmaCore.Api.Modules.Platform.DTOs;
using PharmaCore.Api.Modules.Platform.Interfaces;

namespace PharmaCore.Api.Modules.Platform.Controllers;

[ApiController]
[Authorize(Policy = AuthPolicies.ProtectedApi)]
[Route("api/platform")]
public sealed class PlatformController(IPlatformService platformService, IFieldAcceptanceService fieldAcceptance, IHostEnvironment hostEnvironment) : ControllerBase
{
    [HttpGet("status")]
    [ProducesResponseType<PlatformStatusResponse>(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status503ServiceUnavailable)]
    public async Task<ActionResult<PlatformStatusResponse>> GetStatus(CancellationToken cancellationToken)
    {
        var response = await platformService.GetStatusAsync(cancellationToken);
        return response.DatabaseConnected ? Ok(response) : StatusCode(StatusCodes.Status503ServiceUnavailable, response);
    }

    [HttpGet("business-time")]
    [RequirePermission("platform.status.view")]
    [ProducesResponseType<PlatformBusinessTimeResponse>(StatusCodes.Status200OK)]
    public ActionResult<PlatformBusinessTimeResponse> GetBusinessTime()
        => Ok(platformService.GetBusinessTime());

    [AllowAnonymous]
    [HttpGet("database-identity")]
    [ProducesResponseType<DatabaseIdentityResponse>(StatusCodes.Status200OK)]
    public async Task<ActionResult<DatabaseIdentityResponse>> GetDatabaseIdentity(CancellationToken cancellationToken)
    {
        var remote = HttpContext.Connection.RemoteIpAddress;
        if ((!hostEnvironment.IsDevelopment() && !hostEnvironment.IsEnvironment("Testing"))
            || (remote is not null && !IPAddress.IsLoopback(remote)))
            return NotFound();
        return Ok(await platformService.GetDatabaseIdentityAsync(cancellationToken));
    }

    [HttpGet("field-acceptance")]
    [RequirePermission("platform.acceptance.view")]
    [ProducesResponseType<FieldAcceptanceResponse>(StatusCodes.Status200OK)]
    public Task<FieldAcceptanceResponse> GetFieldAcceptance(CancellationToken cancellationToken)
        => fieldAcceptance.GetAsync(cancellationToken);

    [HttpPut("field-acceptance/{itemCode}")]
    [RequirePermission("platform.acceptance.manage")]
    [ProducesResponseType<FieldAcceptanceResponse>(StatusCodes.Status200OK)]
    public Task<FieldAcceptanceResponse> AttestFieldAcceptance(string itemCode, FieldAcceptanceAttestationRequest request, CancellationToken cancellationToken)
        => fieldAcceptance.AttestAsync(itemCode, request, cancellationToken);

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
