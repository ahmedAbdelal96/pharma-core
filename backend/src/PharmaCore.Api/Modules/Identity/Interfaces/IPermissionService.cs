using PharmaCore.Api.Modules.Identity.DTOs;

namespace PharmaCore.Api.Modules.Identity.Interfaces;

public interface IPermissionService
{
    Task<IReadOnlySet<string>> ResolveEffectivePermissionsAsync(Guid userId, long? storeId = null, CancellationToken cancellationToken = default);

    Task<IReadOnlyList<EffectivePermissionResponse>> GetEffectivePermissionDetailsAsync(Guid userId, CancellationToken cancellationToken = default);
}
