using PharmaCore.Api.Common.Pagination;

namespace PharmaCore.Api.Modules.Identity.DTOs;

public sealed record AuditQueryRequest(
    int Page = 1,
    int PageSize = 25,
    string? Search = null,
    string? Module = null,
    string? Action = null,
    string? Result = null,
    Guid? EmployeeId = null,
    DateTimeOffset? FromUtc = null,
    DateTimeOffset? ToUtc = null)
{
    public PageRequest ToPageRequest() => new(Page, PageSize);
}

public sealed record AuditEventResponse(
    Guid Id,
    DateTimeOffset OccurredAtUtc,
    string EventType,
    string Module,
    string Action,
    string Result,
    Guid? ActorUserId,
    string? ActorDisplayName,
    Guid? TargetUserId,
    string? TargetDisplayName,
    string? ResourceType,
    string? ResourceId,
    string? Reason,
    string? BeforeJson,
    string? AfterJson,
    string? CorrelationId,
    string? WorkstationName,
    string? IpAddress);
