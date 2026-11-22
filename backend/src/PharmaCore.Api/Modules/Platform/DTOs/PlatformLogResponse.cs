namespace PharmaCore.Api.Modules.Platform.DTOs;

public sealed record PlatformLogResponse(
    string Id,
    DateTimeOffset TimestampUtc,
    string Level,
    string Category,
    int EventId,
    string Message,
    string? ExceptionType,
    string? ExceptionMessage,
    string? HttpMethod,
    string? RequestPath,
    int? StatusCode,
    double? DurationMs,
    string? CorrelationId,
    string? UserId);
