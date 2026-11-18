namespace PharmaCore.Api.Modules.Identity.Entities;

public sealed class SecurityAuditLog
{
    public Guid Id { get; set; }
    public required string EventType { get; set; }
    public required string Module { get; set; }
    public required string Action { get; set; }
    public string? ResourceType { get; set; }
    public string? ResourceId { get; set; }
    public Guid? ActorUserId { get; set; }
    public Guid? TargetUserId { get; set; }
    public Guid? EmployeeId { get; set; }
    public long? LegacyEmployeeId { get; set; }
    public long? StoreScopeId { get; set; }
    public Guid? SessionId { get; set; }
    public string? WorkstationName { get; set; }
    public string? IpAddress { get; set; }
    public required string Result { get; set; }
    public string? Reason { get; set; }
    public string? BeforeJson { get; set; }
    public string? AfterJson { get; set; }
    public string? CorrelationId { get; set; }
    public string? SourceReference { get; set; }
    public string SchemaVersion { get; set; } = "1";
    public DateTimeOffset OccurredAtUtc { get; set; }
}
