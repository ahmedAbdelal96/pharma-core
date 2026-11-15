using __RootNamespace__.Common.Pagination;
using __RootNamespace__.Modules.__Names__.Dtos;
using __RootNamespace__.Modules.__Names__.Entities;

namespace __RootNamespace__.Modules.__Names__.Repositories;

public sealed record New__Name__(string Name, string Code, string? Description, Guid CreatedBy);

/// <summary>Only non-null fields are applied (PATCH semantics). Use a dedicated "clear" operation for nullable fields.</summary>
public sealed record __Name__Patch(string? Name, string? Description, __Name__Status? Status, Guid UpdatedBy);

/// <summary>
/// The only layer that knows how data is stored. Services depend on this interface and never see
/// DbContext, SQL or query builders, so the storage can change without touching business rules.
/// </summary>
public interface I__Names__Repository
{
    /// <summary>SELECT ... WHERE id = $1 AND deleted_at IS NULL</summary>
    Task<__Name__?> FindByIdAsync(Guid id, CancellationToken cancellationToken);

    /// <summary>SELECT ... WHERE code = $1 AND deleted_at IS NULL (backed by a partial unique index).</summary>
    Task<__Name__?> FindByCodeAsync(string code, CancellationToken cancellationToken);

    /// <summary>
    /// Paginated list. Contract: WHERE built only from whitelisted filters, ORDER BY from the whitelist plus id as a
    /// tie-breaker, LIMIT/OFFSET from the query, total from a COUNT with the same WHERE.
    /// </summary>
    Task<PagedResult<__Name__>> FindPageAsync(Query__Names__Request query, CancellationToken cancellationToken);

    /// <summary>INSERT ... RETURNING * (version = 1). A unique violation surfaces as 409 DUPLICATE_VALUE.</summary>
    Task<__Name__> InsertAsync(New__Name__ data, CancellationToken cancellationToken);

    /// <summary>
    /// UPDATE ... SET ..., version = version + 1 WHERE id = $1 AND version = $2 AND deleted_at IS NULL RETURNING *.
    /// Returns null when no row matched (wrong id OR stale version); the service tells them apart.
    /// </summary>
    Task<__Name__?> UpdateAsync(Guid id, int expectedVersion, __Name__Patch patch, CancellationToken cancellationToken);

    /// <summary>UPDATE ... SET deleted_at = now() WHERE id = $1 AND deleted_at IS NULL. True when a row changed.</summary>
    Task<bool> SoftDeleteAsync(Guid id, Guid deletedBy, CancellationToken cancellationToken);
}
