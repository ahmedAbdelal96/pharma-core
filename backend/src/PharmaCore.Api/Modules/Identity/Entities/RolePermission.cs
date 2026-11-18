namespace PharmaCore.Api.Modules.Identity.Entities;

public sealed class RolePermission
{
    public Guid RoleId { get; set; }

    public Guid PermissionId { get; set; }

    public DateTimeOffset GrantedAtUtc { get; set; }

    public Guid? GrantedByUserId { get; set; }
}
