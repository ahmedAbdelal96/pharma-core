using Microsoft.AspNetCore.Mvc;
using PharmaCore.Api.Common.Authorization;
using PharmaCore.Api.Common.Pagination;
using PharmaCore.Api.Modules.Identity.DTOs;
using PharmaCore.Api.Modules.Identity.Interfaces;

namespace PharmaCore.Api.Modules.Identity.Controllers;

[ApiController]
[Route("api/audit")]
public sealed class AuditController(IAuditQueryService service, ICurrentUserContext currentUser) : ControllerBase
{
    [HttpGet]
    [RequirePermission("identity.audit.view")]
    public async Task<ActionResult<PagedResult<AuditEventResponse>>> Query([FromQuery] AuditQueryRequest request, CancellationToken cancellationToken) => Ok(await service.QueryAsync(currentUser.UserId!.Value, request, cancellationToken));
}
