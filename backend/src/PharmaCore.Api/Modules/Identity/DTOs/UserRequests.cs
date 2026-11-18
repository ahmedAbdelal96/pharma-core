using System.ComponentModel.DataAnnotations;
using PharmaCore.Api.Common.Pagination;

namespace PharmaCore.Api.Modules.Identity.DTOs;

public sealed record QueryUsersRequest(
    int Page = 1,
    int PageSize = 25,
    string? Search = null,
    string? Status = null,
    Guid? RoleId = null)
{
    public PageRequest ToPageRequest() => new(Page, PageSize);
}

public sealed record CreateUserRequest(
    [param: Required, StringLength(100, MinimumLength = 2)] string Username,
    [param: Required, StringLength(200, MinimumLength = 2)] string DisplayName,
    Guid? EmployeeId = null,
    IReadOnlyList<Guid>? RoleIds = null);

public sealed record UpdateUserRequest(
    [param: Required, StringLength(200, MinimumLength = 2)] string DisplayName,
    Guid? EmployeeId = null);

public sealed record SetPermissionOverrideRequest(
    bool? IsGranted,
    [param: StringLength(500)] string? Reason = null,
    long? ScopeStoreId = null);
