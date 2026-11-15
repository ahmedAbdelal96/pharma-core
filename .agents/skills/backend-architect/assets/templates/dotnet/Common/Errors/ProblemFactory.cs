using System.Text.Json;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.ModelBinding;
using Microsoft.AspNetCore.WebUtilities;

namespace __RootNamespace__.Common.Errors;

/// <summary>Builds the one problem shape every error path uses (exceptions, 401/403, 429, model validation).</summary>
public static class ProblemFactory
{
    public static ProblemDetails Create(
        HttpContext context,
        int status,
        string code,
        string detail,
        IReadOnlyList<FieldError>? errors = null,
        IReadOnlyDictionary<string, object?>? details = null)
    {
        var problem = new ProblemDetails
        {
            Type = "about:blank",
            Title = ReasonPhrases.GetReasonPhrase(status),
            Status = status,
            Detail = detail,
            Instance = context.Request.Path, // path only: the query string can carry secrets
        };
        problem.Extensions["code"] = code;
        problem.Extensions["traceId"] = context.TraceIdentifier;
        problem.Extensions["timestamp"] = DateTimeOffset.UtcNow;
        if (errors is { Count: > 0 }) problem.Extensions["errors"] = errors;
        if (details is { Count: > 0 } && status < 500) problem.Extensions["details"] = details;
        return problem;
    }

    /// <summary>
    /// Turns MVC model-state errors into the unified <c>errors[]</c> shape, with client-friendly messages: framework
    /// text that exposes server type names or parser positions is replaced by neutral wording.
    /// </summary>
    public static IReadOnlyList<FieldError> FromModelState(ModelStateDictionary modelState)
    {
        var errors = new List<FieldError>();
        foreach (var (key, entry) in modelState)
        {
            foreach (var error in entry.Errors)
            {
                // Noise produced when the body itself failed to bind.
                if (key == "request" && error.ErrorMessage.Contains("field is required", StringComparison.Ordinal)) continue;
                errors.Add(Map(key, error));
            }
        }

        if (errors.Count == 0) errors.Add(new FieldError("body", "required", "A request body is required"));
        return errors;
    }

    private static FieldError Map(string key, ModelError error)
    {
        var message = error.ErrorMessage;
        if (message.Contains("could not be mapped to any .NET member", StringComparison.Ordinal))
            return new FieldError(ToFieldName(key), "unknown_property", "Unknown property");
        if (error.Exception is JsonException || message.Contains("LineNumber:", StringComparison.Ordinal))
            return new FieldError("body", "malformed_json", "The request body is not valid JSON");
        if (message.Contains("could not be converted", StringComparison.Ordinal))
            return new FieldError(ToFieldName(key), "invalid_type", "The value has the wrong type");
        return new FieldError(ToFieldName(key), "invalid", string.IsNullOrWhiteSpace(message) ? "Invalid value" : message);
    }

    /// <summary>"$.name" or "Name" becomes "name" so field names match the JSON the client sent.</summary>
    private static string ToFieldName(string key)
    {
        var trimmed = key.StartsWith("$.", StringComparison.Ordinal) ? key[2..] : key;
        return string.Join('.', trimmed.Split('.').Select(part => JsonNamingPolicy.CamelCase.ConvertName(part)));
    }
}
