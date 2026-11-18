using PharmaCore.Api.Common.Pagination;
using PharmaCore.Api.Modules.Identity.DTOs;

namespace PharmaCore.Api.Modules.Identity.Interfaces;

public interface IAuditQueryService
{
    Task<PagedResult<AuditEventResponse>> QueryAsync(Guid actorUserId, AuditQueryRequest request, CancellationToken cancellationToken = default);
}
