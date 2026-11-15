using __RootNamespace__.Common.Audit;
using __RootNamespace__.Common.Errors;
using __RootNamespace__.Common.Pagination;
using __RootNamespace__.Modules.__Names__.Dtos;
using __RootNamespace__.Modules.__Names__.Entities;
using __RootNamespace__.Modules.__Names__.Repositories;

namespace __RootNamespace__.Modules.__Names__.Services;

/// <summary>
/// Business rules live HERE: validation that needs data, state transitions, uniqueness, orchestration and
/// transactions. No HTTP types and no query code. Methods receive the acting user id explicitly, which keeps them
/// easy to test and to call from jobs or other modules (other modules inject this class, never the repository).
/// </summary>
public sealed class __Names__Service(I__Names__Repository repository, AuditService audit)
{
    public Task<PagedResult<__Name__>> FindAllAsync(Query__Names__Request query, CancellationToken cancellationToken) =>
        repository.FindPageAsync(query, cancellationToken);

    public async Task<__Name__> GetAsync(Guid id, CancellationToken cancellationToken) =>
        await repository.FindByIdAsync(id, cancellationToken) ?? throw new NotFoundException(nameof(__Name__), id);

    public async Task<__Name__> CreateAsync(Create__Name__Request request, Guid actorId, CancellationToken cancellationToken)
    {
        var code = request.Code.Trim();

        // Friendly pre-check for a clear error. The unique index remains the real guard against races.
        if (await repository.FindByCodeAsync(code, cancellationToken) is not null)
        {
            throw new ConflictException(
                $"__Name__ code '{code}' is already in use",
                __Name__ErrorCodes.CodeTaken,
                new Dictionary<string, object?> { ["field"] = "code" });
        }

        return await repository.InsertAsync(
            new New__Name__(request.Name.Trim(), code, request.Description?.Trim(), actorId), cancellationToken);
    }

    public async Task<__Name__> UpdateAsync(Guid id, Update__Name__Request request, Guid actorId, CancellationToken cancellationToken)
    {
        var current = await GetAsync(id, cancellationToken);

        // RULE: archived records are read-only; they come back by changing the status explicitly.
        if (current.Status == __Name__Status.Archived && request.Status is null)
        {
            throw new BusinessRuleException(
                "Archived records cannot be edited", __Name__ErrorCodes.NotEditable, new Dictionary<string, object?> { ["id"] = id });
        }

        var updated = await repository.UpdateAsync(
            id,
            request.Version,
            new __Name__Patch(request.Name?.Trim(), request.Description?.Trim(), request.Status, actorId),
            cancellationToken);

        // No row matched although the record exists => someone else changed it after the client read it.
        if (updated is null) throw new VersionConflictException(nameof(__Name__), id);

        await audit.RecordAsync(
            new AuditInput("__name-kebab__.update", "__name-kebab__", id.ToString(), Changes: AuditChanges.Compute(current, updated)),
            cancellationToken: cancellationToken);
        return updated;
    }

    public async Task DeleteAsync(Guid id, Guid actorId, CancellationToken cancellationToken)
    {
        var current = await GetAsync(id, cancellationToken);
        if (current.Status == __Name__Status.Active)
        {
            throw new BusinessRuleException(
                "Active records must be archived before deletion", __Name__ErrorCodes.NotEditable, new Dictionary<string, object?> { ["id"] = id });
        }

        await repository.SoftDeleteAsync(id, actorId, cancellationToken);
    }
}
