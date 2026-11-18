using System.Security.Claims;
using System.Text.Json;
using System.Text.Json.Nodes;
using Microsoft.EntityFrameworkCore;
using PharmaCore.Api.Common.Auditing;
using PharmaCore.Api.Infrastructure.Database;
using PharmaCore.Api.Modules.Identity.Entities;

namespace PharmaCore.Api.Modules.Identity.Services;

public sealed class AuditService(
    PharmaCoreDbContext dbContext,
    IHttpContextAccessor httpContextAccessor) : IAuditService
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
            BeforeJson = Redact(data.Before),
            AfterJson = Redact(data.After),
            CorrelationId = correlationId,
            SourceReference = data.SourceReference,
            WorkstationName = httpContext?.Request.Headers.UserAgent.ToString() is { Length: > 0 } userAgent ? userAgent[..Math.Min(100, userAgent.Length)] : null,
            IpAddress = httpContext?.Connection.RemoteIpAddress?.ToString(),
            OccurredAtUtc = DateTimeOffset.UtcNow
        });
    }

    public Task RecordAndSaveAsync(AuditEventData data, CancellationToken cancellationToken = default)
    {
        Record(data);
        return dbContext.SaveChangesAsync(cancellationToken);
    }

    private static Guid? ParseGuid(string? value) => Guid.TryParse(value, out var id) ? id : null;

    private static string? Redact(object? value)
    {
        if (value is null)
        {
            return null;
        }

        var node = JsonSerializer.SerializeToNode(value);
        RemoveSensitiveProperties(node);
        return node?.ToJsonString();
    }

    private static void RemoveSensitiveProperties(JsonNode? node)
    {
        if (node is JsonObject obj)
        {
            foreach (var property in obj.ToList())
            {
                if (property.Key.Contains("password", StringComparison.OrdinalIgnoreCase)
                    || property.Key.Contains("token", StringComparison.OrdinalIgnoreCase)
                    || property.Key.Contains("secret", StringComparison.OrdinalIgnoreCase)
                    || property.Key.Contains("hash", StringComparison.OrdinalIgnoreCase))
                {
                    obj.Remove(property.Key);
                }
                else
                {
                    RemoveSensitiveProperties(property.Value);
                }
            }
        }
        else if (node is JsonArray array)
        {
            foreach (var child in array)
            {
                RemoveSensitiveProperties(child);
            }
        }
    }
}
