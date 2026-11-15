using System.Text.Json;
using __RootNamespace__.Common.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Filters;

namespace __RootNamespace__.Common.Audit;

/// <summary>One immutable fact: who did what to which entity, when, from where.</summary>
public sealed record AuditEntry(
    string Action,
    string Entity,
    string? EntityId,
    Guid? ActorId,
    string? TenantId,
    string? RequestId,
    string? Ip,
    string Outcome,
    IReadOnlyDictionary<string, AuditChange>? Changes,
    IReadOnlyDictionary<string, object?>? Metadata,
    DateTimeOffset OccurredAt);

public sealed record AuditChange(object? From, object? To);

public sealed record AuditInput(
    string Action,
    string Entity,
    string? EntityId = null,
    string Outcome = "success",
    IReadOnlyDictionary<string, AuditChange>? Changes = null,
    IReadOnlyDictionary<string, object?>? Metadata = null);

/// <summary>
/// Where audit entries go. The default writes structured log lines so a new project works on day one.
/// Register a database-backed writer (append-only audit_logs table) before production:
/// see references/errors-logging-audit.md.
/// </summary>
public interface IAuditWriter
{
    Task WriteAsync(AuditEntry entry, CancellationToken cancellationToken = default);
}

public sealed class LoggerAuditWriter(ILogger<LoggerAuditWriter> logger) : IAuditWriter
{
    public Task WriteAsync(AuditEntry entry, CancellationToken cancellationToken = default)
    {
        logger.LogInformation("AUDIT {Audit}", JsonSerializer.Serialize(entry));
        return Task.CompletedTask;
    }
}

public sealed class AuditService(IAuditWriter writer, ICurrentUser user, IHttpContextAccessor accessor, ILogger<AuditService> logger)
{
    /// <summary>
    /// Records an audit entry, filling actor/tenant/request/ip from the current request.
    /// Default (best effort): a failure to write is logged and swallowed so an audit outage cannot break user
    /// requests. For records that MUST NOT be lost (money, permissions) pass strict: true and call it inside the
    /// same database transaction as the change, so both commit or neither does.
    /// </summary>
    public async Task RecordAsync(AuditInput input, bool strict = false, CancellationToken cancellationToken = default)
    {
        var http = accessor.HttpContext;
        var entry = new AuditEntry(
            input.Action,
            input.Entity,
            input.EntityId,
            user.Id,
            user.TenantId,
            http?.TraceIdentifier,
            http?.Connection.RemoteIpAddress?.ToString(),
            input.Outcome,
            input.Changes?.ToDictionary(c => c.Key, c => new AuditChange(Redactor.Redact(c.Key, c.Value.From), Redactor.Redact(c.Key, c.Value.To))),
            input.Metadata,
            DateTimeOffset.UtcNow);

        try
        {
            await writer.WriteAsync(entry, cancellationToken);
        }
        catch (Exception ex)
        {
            logger.LogError(ex, "Failed to write audit entry {Action}", input.Action);
            if (strict) throw;
        }
    }
}

/// <summary>Masks values of sensitive-looking fields before they reach logs or the audit trail.</summary>
public static class Redactor
{
    private static readonly string[] SensitiveFragments =
        ["password", "token", "secret", "apikey", "authorization", "cardnumber", "cvv", "otp", "pin", "ssn"];

    public static object? Redact(string field, object? value) =>
        SensitiveFragments.Any(f => field.Contains(f, StringComparison.OrdinalIgnoreCase)) ? "[REDACTED]" : value;
}

/// <summary>Field-level difference between two snapshots; housekeeping fields are ignored so "no change" stays empty.</summary>
public static class AuditChanges
{
    private static readonly string[] DefaultIgnore = ["updatedAt", "updatedBy", "version"];

    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web)
    {
        Converters = { new System.Text.Json.Serialization.JsonStringEnumConverter(JsonNamingPolicy.CamelCase) },
    };

    public static IReadOnlyDictionary<string, AuditChange> Compute<T>(T before, T after, params string[] ignore)
    {
        var skip = (ignore.Length > 0 ? ignore : DefaultIgnore).ToHashSet(StringComparer.OrdinalIgnoreCase);
        var b = JsonSerializer.SerializeToElement(before, Json);
        var a = JsonSerializer.SerializeToElement(after, Json);
        var changes = new Dictionary<string, AuditChange>();
        foreach (var name in b.EnumerateObject().Select(p => p.Name).Union(a.EnumerateObject().Select(p => p.Name)))
        {
            if (skip.Contains(name)) continue;
            b.TryGetProperty(name, out var left);
            a.TryGetProperty(name, out var right);
            if (left.ToString() != right.ToString())
                changes[name] = new AuditChange(ToValue(left), ToValue(right));
        }

        return changes;
    }

    private static object? ToValue(JsonElement e) => e.ValueKind switch
    {
        JsonValueKind.Undefined or JsonValueKind.Null => null,
        JsonValueKind.String => e.GetString(),
        JsonValueKind.Number => e.GetDecimal(),
        JsonValueKind.True => true,
        JsonValueKind.False => false,
        _ => e.GetRawText(),
    };
}

/// <summary>
/// Records WHO did WHAT to WHICH entity when the action succeeds. For before/after field changes call
/// AuditService.RecordAsync from the service instead (do not use both for the same action).
/// </summary>
[AttributeUsage(AttributeTargets.Method)]
public sealed class AuditAttribute(string action, string entity) : Attribute
{
    public string Action { get; } = action;
    public string Entity { get; } = entity;
    /// <summary>Route value holding the entity id when the result has no "id". Default "id".</summary>
    public string IdRouteKey { get; init; } = "id";
    /// <summary>Also record failed attempts (security-sensitive actions).</summary>
    public bool OnFailure { get; init; }
}

public sealed class AuditActionFilter(AuditService audit) : IAsyncActionFilter
{
    public async Task OnActionExecutionAsync(ActionExecutingContext context, ActionExecutionDelegate next)
    {
        var attribute = context.ActionDescriptor.EndpointMetadata.OfType<AuditAttribute>().FirstOrDefault();
        var executed = await next();
        if (attribute is null) return;

        var routeId = context.RouteData.Values[attribute.IdRouteKey]?.ToString();
        var failed = executed.Exception is not null && !executed.ExceptionHandled
            || executed.Result is ObjectResult { StatusCode: >= 400 };

        if (!failed && executed.Result is ObjectResult { Value: { } value })
        {
            var resultId = value.GetType().GetProperty("Id")?.GetValue(value)?.ToString();
            await audit.RecordAsync(new AuditInput(attribute.Action, attribute.Entity, resultId ?? routeId));
        }
        else if (!failed)
        {
            await audit.RecordAsync(new AuditInput(attribute.Action, attribute.Entity, routeId));
        }
        else if (attribute.OnFailure)
        {
            await audit.RecordAsync(new AuditInput(attribute.Action, attribute.Entity, routeId, "failure"));
        }
    }
}
