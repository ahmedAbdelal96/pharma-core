using Microsoft.EntityFrameworkCore;
using PharmaCore.Api.Common.Exceptions;
using PharmaCore.Api.Common.Pagination;
using PharmaCore.Api.Infrastructure.Database;
using PharmaCore.Api.Modules.Identity.DTOs;
using PharmaCore.Api.Modules.Identity.Interfaces;

namespace PharmaCore.Api.Modules.Identity.Services;

public sealed class AuditQueryService(PharmaCoreDbContext dbContext, IPermissionService permissionService) : IAuditQueryService
{
    public async Task<PagedResult<AuditEventResponse>> QueryAsync(Guid actorUserId, AuditQueryRequest request, CancellationToken cancellationToken = default)
    {
        if (!(await permissionService.ResolveEffectivePermissionsAsync(actorUserId, cancellationToken: cancellationToken)).Contains("identity.audit.view")) throw new ApplicationForbiddenException("ليس لديك صلاحية لعرض سجل الأمان.");
        var query = from audit in dbContext.SecurityAuditLogs.AsNoTracking()
                    join actor in dbContext.UserAccounts.AsNoTracking() on audit.ActorUserId equals actor.Id into actors
                    from actor in actors.DefaultIfEmpty()
                    join target in dbContext.UserAccounts.AsNoTracking() on audit.TargetUserId equals target.Id into targets
                    from target in targets.DefaultIfEmpty()
                    select new { audit, ActorDisplayName = actor == null ? null : actor.DisplayName, TargetDisplayName = target == null ? null : target.DisplayName };
        if (!string.IsNullOrWhiteSpace(request.Search))
        {
            var search = request.Search.Trim();
            query = query.Where(item => (item.audit.ResourceId != null && item.audit.ResourceId.Contains(search)) || (item.audit.Reason != null && item.audit.Reason.Contains(search)) || (item.ActorDisplayName != null && item.ActorDisplayName.Contains(search)));
        }
        if (!string.IsNullOrWhiteSpace(request.Module)) query = query.Where(item => item.audit.Module == request.Module);
        if (!string.IsNullOrWhiteSpace(request.Action)) query = query.Where(item => item.audit.Action == request.Action);
        if (!string.IsNullOrWhiteSpace(request.Result)) query = query.Where(item => item.audit.Result == request.Result);
        if (request.EmployeeId.HasValue) query = query.Where(item => item.audit.EmployeeId == request.EmployeeId.Value);
        if (request.FromUtc.HasValue) query = query.Where(item => item.audit.OccurredAtUtc >= request.FromUtc.Value);
        if (request.ToUtc.HasValue) query = query.Where(item => item.audit.OccurredAtUtc <= request.ToUtc.Value);
        var page = request.ToPageRequest();
        var total = await query.CountAsync(cancellationToken);
        var items = await query.OrderByDescending(item => item.audit.OccurredAtUtc).ThenByDescending(item => item.audit.Id).Skip(page.Skip).Take(page.PageSize).Select(item => new AuditEventResponse(item.audit.Id, item.audit.OccurredAtUtc, item.audit.EventType, item.audit.Module, item.audit.Action, item.audit.Result, item.audit.ActorUserId, item.ActorDisplayName, item.audit.TargetUserId, item.TargetDisplayName, item.audit.ResourceType, item.audit.ResourceId, item.audit.Reason, item.audit.BeforeJson, item.audit.AfterJson, item.audit.CorrelationId, item.audit.WorkstationName, item.audit.IpAddress)).ToListAsync(cancellationToken);
        return new PagedResult<AuditEventResponse>(items, page.Page, page.PageSize, total);
    }
}
