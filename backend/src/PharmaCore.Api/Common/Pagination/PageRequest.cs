namespace PharmaCore.Api.Common.Pagination;

public readonly record struct PageRequest
{
    public const int DefaultPageSize = 25;
    public const int MaxPageSize = 100;
    internal const int MaxReportExportPageSize = 1000;

    public PageRequest(int page, int pageSize) : this(page, pageSize, MaxPageSize)
    {
    }

    private PageRequest(int page, int pageSize, int maxPageSize)
    {
        Page = Math.Max(1, page);
        PageSize = Math.Clamp(pageSize <= 0 ? DefaultPageSize : pageSize, 1, maxPageSize);
    }

    /// <summary>
    /// Internal full-report export paging only. Public report endpoints still
    /// validate pageSize to <see cref="MaxPageSize"/> before calling a reader;
    /// exports page through the same definition in larger internal batches so
    /// report totals are not recomputed for every 100 exported rows.
    /// </summary>
    internal static PageRequest ForReportExport(int page, int pageSize) =>
        new(page, pageSize, MaxReportExportPageSize);

    public int Page { get; }

    public int PageSize { get; }

    public int Skip => (Page - 1) * PageSize;
}
