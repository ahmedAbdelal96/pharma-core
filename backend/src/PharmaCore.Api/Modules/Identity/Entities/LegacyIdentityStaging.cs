namespace PharmaCore.Api.Modules.Identity.Entities;

public sealed class LegacyIdentityStaging
{
    public long LegacyEmployeeId { get; set; }
    public bool LegacyUsernamePresent { get; set; }
    public string LegacyFlagsJson { get; set; } = "{}";
    public long SessionCount { get; set; }
    public DateTimeOffset? FirstSessionAtUtc { get; set; }
    public DateTimeOffset? LastSessionAtUtc { get; set; }
    public Guid? TargetEmployeeId { get; set; }
    public string MigrationStatus { get; set; } = "PENDING";
    public string? MigrationNotes { get; set; }
}
