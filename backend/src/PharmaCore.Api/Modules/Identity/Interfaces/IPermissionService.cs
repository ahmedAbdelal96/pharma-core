using PharmaCore.Api.Modules.Identity.DTOs;

namespace PharmaCore.Api.Modules.Identity.Interfaces;

public interface IPermissionService
{
    Task<PermissionResolution> EvaluateAsync(Guid userId, long? storeId = null, CancellationToken cancellationToken = default);
    Task<IReadOnlySet<string>> ResolveEffectivePermissionsAsync(Guid userId, long? storeId = null, CancellationToken cancellationToken = default);
    Task<IReadOnlyList<EffectivePermissionResponse>> GetEffectivePermissionDetailsAsync(Guid userId, CancellationToken cancellationToken = default);
}

public sealed record PermissionResolution(
    IReadOnlySet<string> Permissions,
    long? RequestedStoreId,
    bool ScopeConfigured,
    string ScopeStatus);

public static class PermissionStates
{
    public const string Grant = "GRANT";
    public const string Deny = "DENY";
    public const string Inherit = "INHERIT";
    public const string None = "NONE";
    public const string Role = "ROLE";
    public const string Direct = "DIRECT";
    public const string Default = "DEFAULT";
    public const string ScopeBlocked = "SCOPE_BLOCKED";
}
