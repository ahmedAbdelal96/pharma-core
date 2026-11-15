namespace __RootNamespace__.Common.Errors;

/// <summary>One field-level problem, returned in <c>errors[]</c> of a problem response.</summary>
public sealed record FieldError(string Field, string Code, string Message);

/// <summary>
/// Base class for every error WE throw on purpose. Services throw these; GlobalExceptionHandler turns them
/// into an RFC 9457 problem response. Anything else becomes a generic 500 with no internals leaked.
/// </summary>
public class AppException(
    int statusCode,
    string code,
    string message,
    IReadOnlyList<FieldError>? errors = null,
    IReadOnlyDictionary<string, object?>? details = null,
    Exception? inner = null) : Exception(message, inner)
{
    public int StatusCode { get; } = statusCode;
    public string Code { get; } = code;
    public IReadOnlyList<FieldError>? Errors { get; } = errors;
    /// <summary>Safe structured context for the client (ids, limits). Not returned for 5xx.</summary>
    public IReadOnlyDictionary<string, object?>? Details { get; } = details;
}

/// <summary>400 - malformed request or failed input validation.</summary>
public sealed class InvalidInputException(IReadOnlyList<FieldError> errors, string message = "Request validation failed")
    : AppException(StatusCodes.Status400BadRequest, ErrorCodes.ValidationFailed, message, errors);

/// <summary>401 - no valid credentials.</summary>
public sealed class UnauthorizedException(string message = "Authentication is required")
    : AppException(StatusCodes.Status401Unauthorized, ErrorCodes.Unauthenticated, message);

/// <summary>403 - authenticated but not allowed.</summary>
public sealed class ForbiddenException(string message = "You do not have permission to perform this action", string code = ErrorCodes.Forbidden)
    : AppException(StatusCodes.Status403Forbidden, code, message);

/// <summary>404 - the resource does not exist (or is hidden from this caller).</summary>
public sealed class NotFoundException(string entity, object? id = null, string code = ErrorCodes.NotFound)
    : AppException(
        StatusCodes.Status404NotFound,
        code,
        id is null ? $"{entity} was not found" : $"{entity} '{id}' was not found",
        details: new Dictionary<string, object?> { ["entity"] = entity, ["id"] = id });

/// <summary>409 - the request conflicts with the current state (duplicate, wrong state...).</summary>
public sealed class ConflictException(string message, string code = ErrorCodes.Conflict, IReadOnlyDictionary<string, object?>? details = null)
    : AppException(StatusCodes.Status409Conflict, code, message, details: details);

/// <summary>409 - optimistic concurrency failure: the record changed since the client read it.</summary>
public sealed class VersionConflictException(string entity, object id)
    : AppException(
        StatusCodes.Status409Conflict,
        ErrorCodes.VersionConflict,
        $"{entity} '{id}' was modified by someone else. Reload and retry",
        details: new Dictionary<string, object?> { ["entity"] = entity, ["id"] = id });

/// <summary>422 - well-formed request that a business rule forbids.</summary>
public sealed class BusinessRuleException(string message, string code = ErrorCodes.BusinessRuleViolation, IReadOnlyDictionary<string, object?>? details = null)
    : AppException(StatusCodes.Status422UnprocessableEntity, code, message, details: details);
