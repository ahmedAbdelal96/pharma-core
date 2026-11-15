using __RootNamespace__.Common.Pagination;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Filters;

namespace __RootNamespace__.Common.Http;

/// <summary>Documented shape of a single-item response: <c>{ "data": ... }</c>.</summary>
public sealed record DataEnvelope<T>(T Data);

/// <summary>Documented shape of a list response: <c>{ "data": [...], "meta": {...} }</c>.</summary>
public sealed record PagedEnvelope<T>(IReadOnlyList<T> Data, PageMeta Meta);

/// <summary>Return the handler result as-is (file downloads, webhooks that need a raw body).</summary>
[AttributeUsage(AttributeTargets.Class | AttributeTargets.Method)]
public sealed class SkipEnvelopeAttribute : Attribute;

/// <summary>
/// Wraps every successful JSON result in the same shape: <c>{ data }</c> or <c>{ data, meta }</c> for pages.
/// Errors (ProblemDetails), empty results and files are left untouched.
/// </summary>
public sealed class ResponseEnvelopeFilter : IAlwaysRunResultFilter
{
    public void OnResultExecuting(ResultExecutingContext context)
    {
        if (context.Result is not ObjectResult result || result.Value is null or ProblemDetails) return;
        if (context.ActionDescriptor.EndpointMetadata.OfType<SkipEnvelopeAttribute>().Any()) return;

        result.Value = result.Value is IPagedResult page
            ? new { data = page.ItemsAsObjects, meta = page.Meta }
            : new { data = result.Value };
    }

    public void OnResultExecuted(ResultExecutedContext context)
    {
    }
}
