namespace PharmaCore.Api.Modules.Identity.Entities;

public sealed class Role
{
    public Guid Id { get; set; }

    public required string Code { get; set; }

    public required string NameEn { get; set; }

    public required string NameAr { get; set; }

    public string? Description { get; set; }

    public bool IsSystemRole { get; set; }

    public bool IsActive { get; set; } = true;

    public DateTimeOffset CreatedAtUtc { get; set; }

    public DateTimeOffset UpdatedAtUtc { get; set; }
}
