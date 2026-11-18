using System.Text.Json;

namespace PharmaCore.Api.Common.Auditing;

public sealed record AuditEventData(
    string EventType,
    string Module,
    string Action,
    string Result,
    Guid? ActorUserId = null,
    Guid? TargetUserId = null,
    Guid? EmployeeId = null,
    long? LegacyEmployeeId = null,
    long? StoreScopeId = null,
    Guid? SessionId = null,
    string? ResourceType = null,
    string? ResourceId = null,
    string? Reason = null,
    object? Before = null,
    object? After = null,
    string? SourceReference = null);

public interface IAuditService
{
    void Record(AuditEventData data);

    Task RecordAndSaveAsync(AuditEventData data, CancellationToken cancellationToken = default);
}

internal static class AuditJson
{
    private static readonly JsonSerializerOptions Options = new(JsonSerializerDefaults.Web);

    public static string? Serialize(object? value) => value is null ? null : JsonSerializer.Serialize(value, Options);
}
