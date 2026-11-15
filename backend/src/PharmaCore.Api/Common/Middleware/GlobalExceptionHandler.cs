using System.Diagnostics;
using Microsoft.AspNetCore.Diagnostics;
using Microsoft.AspNetCore.Mvc;
using PharmaCore.Api.Common.Exceptions;

namespace PharmaCore.Api.Common.Middleware;

public sealed class GlobalExceptionHandler(
    IProblemDetailsService problemDetailsService,
    ILogger<GlobalExceptionHandler> logger) : IExceptionHandler
{
    public async ValueTask<bool> TryHandleAsync(
        HttpContext httpContext,
        Exception exception,
        CancellationToken cancellationToken)
    {
        var traceId = (httpContext.Items["X-Correlation-ID"] as string)
            ?? Activity.Current?.Id
            ?? httpContext.TraceIdentifier;
        var statusCode = exception switch
        {
            ApplicationValidationException => StatusCodes.Status400BadRequest,
            ApplicationDataIntegrityException => StatusCodes.Status503ServiceUnavailable,
            _ => StatusCodes.Status500InternalServerError
        };
        var title = exception switch
        {
            ApplicationValidationException => "Validation failed",
            ApplicationDataIntegrityException => "Service temporarily unavailable",
            _ => "An unexpected error occurred"
        };

        if (statusCode >= 500)
        {
            logger.LogError(exception, "Unhandled exception. TraceId: {TraceId}", traceId);
        }
        else
        {
            logger.LogInformation("Request validation failed. TraceId: {TraceId}", traceId);
        }

        var problem = new ProblemDetails
        {
            Status = statusCode,
            Title = title,
            Detail = statusCode switch
            {
                StatusCodes.Status400BadRequest => exception.Message,
                StatusCodes.Status503ServiceUnavailable => "The platform status is temporarily unavailable.",
                _ => "The request could not be completed."
            },
            Instance = httpContext.Request.Path
        };
        problem.Extensions["traceId"] = traceId;

        if (exception is ApplicationValidationException validationException)
        {
            problem.Extensions["errors"] = validationException.Errors;
        }

        httpContext.Response.StatusCode = statusCode;
        await problemDetailsService.WriteAsync(new ProblemDetailsContext
        {
            HttpContext = httpContext,
            ProblemDetails = problem
        });

        return true;
    }
}
