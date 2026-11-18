namespace PharmaCore.Api.Modules.Identity.Entities;

public sealed class Permission
{
    public Guid Id { get; set; }

    public required string Code { get; set; }

    public required string NameEn { get; set; }

    public required string NameAr { get; set; }

    public required string Module { get; set; }

    public PermissionSensitivity Sensitivity { get; set; }

    public string? Description { get; set; }

    public bool IsActive { get; set; } = true;

    public DateTimeOffset CreatedAtUtc { get; set; }

    public DateTimeOffset UpdatedAtUtc { get; set; }
}

public enum PermissionSensitivity
{
    Low,
    Medium,
    High,
    Critical
}
