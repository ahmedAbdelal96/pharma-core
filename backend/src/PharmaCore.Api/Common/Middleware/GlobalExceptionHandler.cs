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
            ApplicationUnauthorizedException => StatusCodes.Status401Unauthorized,
            ApplicationForbiddenException => StatusCodes.Status403Forbidden,
            ApplicationNotFoundException => StatusCodes.Status404NotFound,
            ApplicationConflictException => StatusCodes.Status409Conflict,
            ApplicationBlockedException => StatusCodes.Status422UnprocessableEntity,
            ApplicationDataIntegrityException => StatusCodes.Status503ServiceUnavailable,
            _ => StatusCodes.Status500InternalServerError
        };
        var title = exception switch
        {
            ApplicationValidationException => "Validation failed",
            ApplicationUnauthorizedException => "Authentication failed",
            ApplicationForbiddenException => "Access denied",
            ApplicationNotFoundException => "Resource not found",
            ApplicationConflictException => "Conflict",
            ApplicationBlockedException => "Operation blocked by an unresolved business decision",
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
                StatusCodes.Status401Unauthorized => exception.Message,
                StatusCodes.Status403Forbidden => exception.Message,
                StatusCodes.Status404NotFound => exception.Message,
                StatusCodes.Status409Conflict => exception.Message,
                StatusCodes.Status422UnprocessableEntity => exception.Message,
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

        if (exception is ApplicationBlockedException blockedException)
        {
            problem.Extensions["decisionCodes"] = blockedException.DecisionCodes;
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
