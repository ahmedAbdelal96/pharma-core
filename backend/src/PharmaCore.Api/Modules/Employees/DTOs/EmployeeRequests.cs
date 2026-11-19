using PharmaCore.Api.Common.Pagination;
using PharmaCore.Api.Modules.Employees.Entities;

namespace PharmaCore.Api.Modules.Employees.DTOs;

public sealed record QueryEmployeesRequest(
    int Page = 1,
    int PageSize = 25,
    string? Search = null,
    EmploymentStatus? Status = null,
    Guid? JobId = null,
    bool? HasAccount = null)
{
    public PageRequest ToPageRequest() => new(Page, PageSize);
}

public sealed record CreateEmployeeRequest(
    string NameAr,
    string EmployeeCode,
    string? NameEn = null,
    string? PhoneNumber = null,
    DateOnly? HiredOn = null,
    Guid? JobId = null);

public sealed record UpdateEmployeeRequest(
    string NameAr,
    string EmployeeCode,
    uint ConcurrencyToken,
    string? NameEn = null,
    string? PhoneNumber = null,
    DateOnly? HiredOn = null,
    Guid? JobId = null);

public sealed record ChangeEmployeeStatusRequest(EmploymentStatus Status, uint ConcurrencyToken, string Reason);

public sealed record LinkEmployeeAccountRequest(Guid UserAccountId, string Reason);

public sealed record EmployeeResponse(
    Guid Id,
    long? LegacyEmployeeId,
    string? EmployeeCode,
    string NameAr,
    string? NameEn,
    string? PhoneNumber,
    DateOnly? HiredOn,
    EmploymentStatus Status,
    bool LegacyIsActive,
    JobResponse? Job,
    UserAccountSummaryResponse? Account,
    uint ConcurrencyToken,
    DateTimeOffset CreatedAtUtc,
    DateTimeOffset UpdatedAtUtc);

public sealed record EmployeeListResponse(
    Guid Id,
    long? LegacyEmployeeId,
    string? EmployeeCode,
    string NameAr,
    string? NameEn,
    EmploymentStatus Status,
    JobResponse? Job,
    UserAccountSummaryResponse? Account,
    uint ConcurrencyToken);

public sealed record JobResponse(Guid Id, long? LegacyJobId, string Code, string? NameAr, string? NameEn, bool IsActive);

public sealed record UserAccountSummaryResponse(Guid Id, string Username, string DisplayName, string Status);
