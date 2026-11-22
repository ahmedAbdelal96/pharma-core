namespace PharmaCore.Api.Modules.Platform.DTOs;

public sealed class QueryPlatformLogsRequest
{
    public DateOnly? Date { get; set; }
    public string? Level { get; set; }
    public string? Search { get; set; }
    public int Page { get; set; } = 1;
    public int PageSize { get; set; } = 25;
}
