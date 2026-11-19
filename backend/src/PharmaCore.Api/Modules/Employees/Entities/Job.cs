namespace PharmaCore.Api.Modules.Employees.Entities;

public sealed class Job
{
    public Guid Id { get; set; }
    public long? LegacyJobId { get; set; }
    public required string Code { get; set; }
    public string? NameAr { get; set; }
    public string? NameEn { get; set; }
    public bool IsActive { get; set; } = true;
    public DateTimeOffset CreatedAtUtc { get; set; }
    public DateTimeOffset UpdatedAtUtc { get; set; }
}
