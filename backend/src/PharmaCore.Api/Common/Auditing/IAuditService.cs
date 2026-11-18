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

public sealed record AuditEvidence(IReadOnlyDictionary<string, object?> Values)
{
    public static AuditEvidence Fields(params (string Name, object? Value)[] fields)
        => new(fields.ToDictionary(item => item.Name, item => item.Value, StringComparer.Ordinal));
}

public interface IAuditService
{
    void Record(AuditEventData data);

    Task RecordAndSaveAsync(AuditEventData data, CancellationToken cancellationToken = default);
}
