using Microsoft.AspNetCore.Mvc;

namespace __RootNamespace__.Common.Errors;

/// <summary>
/// Writes a problem body with the RFC 9457 media type. Used for MVC-level failures (model validation) because
/// [Produces("application/json")] on a controller would otherwise force plain application/json on them.
/// </summary>
public sealed class ProblemJsonResult(ProblemDetails problem) : IActionResult
{
    public Task ExecuteResultAsync(ActionContext context)
    {
        var response = context.HttpContext.Response;
        response.StatusCode = problem.Status ?? StatusCodes.Status500InternalServerError;
        return response.WriteAsJsonAsync(problem, options: null, contentType: "application/problem+json", cancellationToken: context.HttpContext.RequestAborted);
    }
}
