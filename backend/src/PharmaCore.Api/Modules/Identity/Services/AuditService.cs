using System.Security.Claims;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using PharmaCore.Api.Common.Auditing;
using PharmaCore.Api.Infrastructure.Database;
using PharmaCore.Api.Modules.Identity.Entities;
using PharmaCore.Api.Common.Time;

namespace PharmaCore.Api.Modules.Identity.Services;

public sealed class AuditService(
    PharmaCoreDbContext dbContext,
    IHttpContextAccessor httpContextAccessor,
    IClock clock) : IAuditService
{
    public void Record(AuditEventData data)
    {
        var httpContext = httpContextAccessor.HttpContext;
        var actorId = data.ActorUserId ?? ParseGuid(httpContext?.User.FindFirstValue(ClaimTypes.NameIdentifier));
        var sessionId = data.SessionId ?? ParseGuid(httpContext?.User.FindFirstValue("session_id"));
        var correlationId = httpContext?.Items["X-Correlation-ID"] as string;

        dbContext.SecurityAuditLogs.Add(new SecurityAuditLog
        {
            Id = Guid.NewGuid(),
            EventType = data.EventType,
            Module = data.Module,
            Action = data.Action,
            Result = data.Result,
            ActorUserId = actorId,
            TargetUserId = data.TargetUserId,
            EmployeeId = data.EmployeeId,
            LegacyEmployeeId = data.LegacyEmployeeId,
            StoreScopeId = data.StoreScopeId,
            SessionId = sessionId,
            ResourceType = data.ResourceType,
            ResourceId = data.ResourceId,
            Reason = data.Reason,
            BeforeJson = SerializeEvidence(data.Before),
            AfterJson = SerializeEvidence(data.After),
            CorrelationId = correlationId,
            SourceReference = data.SourceReference,
            WorkstationName = httpContext?.Request.Headers["X-Workstation-Name"].ToString() is { Length: > 0 } workstation ? workstation[..Math.Min(100, workstation.Length)] : null,
            IpAddress = httpContext?.Connection.RemoteIpAddress?.ToString(),
            OccurredAtUtc = clock.UtcNow
        });
    }

    public Task RecordAndSaveAsync(AuditEventData data, CancellationToken cancellationToken = default)
    {
        Record(data);
        return dbContext.SaveChangesAsync(cancellationToken);
    }

    private static Guid? ParseGuid(string? value) => Guid.TryParse(value, out var id) ? id : null;

    private static string? SerializeEvidence(object? value)
    {
        if (value is not AuditEvidence evidence)
        {
            return null;
        }

        return JsonSerializer.Serialize(evidence.Values, new JsonSerializerOptions(JsonSerializerDefaults.Web));
    }
}
