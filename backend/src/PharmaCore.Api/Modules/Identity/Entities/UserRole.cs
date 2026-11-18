namespace PharmaCore.Api.Modules.Identity.Entities;

public sealed class UserRole
{
    public Guid UserAccountId { get; set; }

    public Guid RoleId { get; set; }

    public DateTimeOffset AssignedAtUtc { get; set; }

    public Guid? AssignedByUserId { get; set; }
}
