using System.ComponentModel.DataAnnotations;
using System.Text.Json.Serialization;

namespace __RootNamespace__.Common.Pagination;

public enum SortOrder
{
    Asc,
    Desc,
}

/// <summary>
/// The ONE query contract for every list endpoint (offset pagination). Module query DTOs inherit from this
/// and add their own whitelisted filters. Page size is capped: exports must use a dedicated async job.
/// </summary>
public class PagedQuery
{
    public const int DefaultPageSize = 20;
    public const int MaxPageSize = 100;

    /// <summary>1-based page number.</summary>
    [Range(1, int.MaxValue)]
    public int Page { get; set; } = 1;

    /// <summary>Items per page (max 100).</summary>
    [Range(1, MaxPageSize)]
    public int PageSize { get; set; } = DefaultPageSize;

    /// <summary>Free-text search (the module decides which fields).</summary>
    [StringLength(100)]
    public string? Search { get; set; }

    /// <summary>Public sort key. Validated against a whitelist per module (see SortResolver).</summary>
    [StringLength(50)]
    public string? SortBy { get; set; }

    public SortOrder SortOrder { get; set; } = SortOrder.Desc;

    [JsonIgnore]
    public int Offset => (Page - 1) * PageSize;
}

/// <summary>Keyset (cursor) pagination for very large or infinite-scroll feeds.</summary>
public class CursorQuery
{
    [StringLength(500)]
    public string? Cursor { get; set; }

    [Range(1, PagedQuery.MaxPageSize)]
    public int Limit { get; set; } = PagedQuery.DefaultPageSize;
}

public sealed record PageMeta(int Page, int PageSize, int TotalItems, int TotalPages, bool HasNext, bool HasPrevious);

public sealed record CursorMeta(int Limit, string? NextCursor, bool HasNext);

/// <summary>Non-generic view so the response filter can recognise any page.</summary>
public interface IPagedResult
{
    IEnumerable<object?> ItemsAsObjects { get; }
    PageMeta Meta { get; }
}

/// <summary>Result of an offset-paginated query; the response filter turns it into <c>{ data, meta }</c>.</summary>
public sealed record PagedResult<T>(IReadOnlyList<T> Items, PageMeta Meta) : IPagedResult
{
    public IEnumerable<object?> ItemsAsObjects => Items.Cast<object?>();

    public static PagedResult<T> From(IReadOnlyList<T> items, int totalItems, PagedQuery query)
    {
        var totalPages = Math.Max(1, (int)Math.Ceiling(totalItems / (double)query.PageSize));
        return new PagedResult<T>(items, new PageMeta(query.Page, query.PageSize, totalItems, totalPages, query.Page < totalPages, query.Page > 1));
    }

    public PagedResult<TOut> Map<TOut>(Func<T, TOut> map) => new(Items.Select(map).ToList(), Meta);
}

/// <summary>Result of a keyset-paginated query. Fetch limit + 1 rows and pass them in.</summary>
public sealed record CursorPage<T>(IReadOnlyList<T> Items, CursorMeta Meta)
{
    public static CursorPage<T> From(IReadOnlyList<T> rowsPlusOne, int limit, Func<T, string> cursorOf)
    {
        var hasNext = rowsPlusOne.Count > limit;
        var items = hasNext ? rowsPlusOne.Take(limit).ToList() : rowsPlusOne;
        return new CursorPage<T>(items, new CursorMeta(limit, hasNext && items.Count > 0 ? cursorOf(items[^1]) : null, hasNext));
    }
}
