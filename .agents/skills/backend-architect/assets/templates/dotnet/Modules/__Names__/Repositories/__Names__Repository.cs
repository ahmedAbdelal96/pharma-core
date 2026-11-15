using __RootNamespace__.Common.Pagination;
using __RootNamespace__.Modules.__Names__.Dtos;
using __RootNamespace__.Modules.__Names__.Entities;

namespace __RootNamespace__.Modules.__Names__.Repositories;

/// <summary>
/// SCAFFOLD:IN_MEMORY - this storage exists so the module runs and its tests pass on day one.
/// Replace the BODIES with EF Core / Dapper queries (keep the interface and the contract each method documents),
/// register it as Scoped, then delete this banner.
/// </summary>
public sealed class __Names__Repository : I__Names__Repository
{
    /// <summary>Public sort keys to real columns. Anything else is rejected with 400.</summary>
    private static readonly IReadOnlyDictionary<string, string> Sortable = new Dictionary<string, string>
    {
        ["createdAt"] = "CreatedAt",
        ["name"] = "Name",
        ["code"] = "Code",
        ["status"] = "Status",
    };

    private readonly Dictionary<Guid, __Name__> _rows = [];
    private readonly object _gate = new();

    public Task<__Name__?> FindByIdAsync(Guid id, CancellationToken cancellationToken)
    {
        lock (_gate) return Task.FromResult(_rows.TryGetValue(id, out var row) && row.DeletedAt is null ? row : null);
    }

    public Task<__Name__?> FindByCodeAsync(string code, CancellationToken cancellationToken)
    {
        lock (_gate) return Task.FromResult(_rows.Values.FirstOrDefault(r => r.Code == code && r.DeletedAt is null));
    }

    public Task<PagedResult<__Name__>> FindPageAsync(Query__Names__Request query, CancellationToken cancellationToken)
    {
        var sort = SortResolver.Resolve(query.SortBy, query.SortOrder, Sortable, "createdAt");
        var search = query.Search?.ToLowerInvariant();

        List<__Name__> filtered;
        lock (_gate)
        {
            filtered = _rows.Values
                .Where(r => r.DeletedAt is null
                    && (query.Status is null || r.Status == query.Status)
                    && (search is null || r.Name.Contains(search, StringComparison.OrdinalIgnoreCase) || r.Code.Contains(search, StringComparison.OrdinalIgnoreCase)))
                .ToList();
        }

        Func<__Name__, IComparable> key = sort.Column switch
        {
            "Name" => r => r.Name,
            "Code" => r => r.Code,
            "Status" => r => r.Status,
            _ => r => r.CreatedAt,
        };
        var ordered = (sort.Direction == SortOrder.Asc ? filtered.OrderBy(key) : filtered.OrderByDescending(key)).ThenBy(r => r.Id);

        var items = ordered.Skip(query.Offset).Take(query.PageSize).ToList();
        return Task.FromResult(PagedResult<__Name__>.From(items, filtered.Count, query));
    }

    public Task<__Name__> InsertAsync(New__Name__ data, CancellationToken cancellationToken)
    {
        var now = DateTimeOffset.UtcNow;
        var row = new __Name__
        {
            Id = Guid.NewGuid(), // on .NET 9+ prefer Guid.CreateVersion7(): time-ordered ids keep B-tree indexes compact
            Name = data.Name,
            Code = data.Code,
            Description = data.Description,
            Status = __Name__Status.Draft,
            Version = 1,
            CreatedAt = now,
            UpdatedAt = now,
            CreatedBy = data.CreatedBy,
            UpdatedBy = data.CreatedBy,
        };
        lock (_gate) _rows[row.Id] = row;
        return Task.FromResult(row);
    }

    public Task<__Name__?> UpdateAsync(Guid id, int expectedVersion, __Name__Patch patch, CancellationToken cancellationToken)
    {
        lock (_gate)
        {
            if (!_rows.TryGetValue(id, out var row) || row.DeletedAt is not null || row.Version != expectedVersion)
                return Task.FromResult<__Name__?>(null);

            var updated = row with
            {
                Name = patch.Name ?? row.Name,
                Description = patch.Description ?? row.Description,
                Status = patch.Status ?? row.Status,
                UpdatedBy = patch.UpdatedBy,
                UpdatedAt = DateTimeOffset.UtcNow,
                Version = row.Version + 1,
            };
            _rows[id] = updated;
            return Task.FromResult<__Name__?>(updated);
        }
    }

    public Task<bool> SoftDeleteAsync(Guid id, Guid deletedBy, CancellationToken cancellationToken)
    {
        lock (_gate)
        {
            if (!_rows.TryGetValue(id, out var row) || row.DeletedAt is not null) return Task.FromResult(false);
            _rows[id] = row with { DeletedAt = DateTimeOffset.UtcNow, UpdatedBy = deletedBy };
            return Task.FromResult(true);
        }
    }
}
