namespace PharmaCore.Api.Modules.Identity.Entities;

public sealed class UserPermissionOverride
{
    public Guid Id { get; set; }
    public Guid UserAccountId { get; set; }
    public Guid PermissionId { get; set; }
    public bool IsGranted { get; set; }
    public long? ScopeStoreId { get; set; }
    public string? Reason { get; set; }
    public DateTimeOffset GrantedAtUtc { get; set; }
    public Guid GrantedByUserId { get; set; }
}
