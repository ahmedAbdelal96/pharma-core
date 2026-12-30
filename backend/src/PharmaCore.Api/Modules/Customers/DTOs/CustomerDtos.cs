using System.ComponentModel.DataAnnotations;
using PharmaCore.Api.Common.Pagination;

namespace PharmaCore.Api.Modules.Customers.DTOs;

public sealed class QueryCustomersRequest
{
    public int Page { get; set; } = 1;
    public int PageSize { get; set; } = 25;
    public string? Search { get; set; }
    public bool? ActiveOnly { get; set; } = true;
    public bool IncludeInactive { get; set; }
    public PageRequest ToPageRequest() => new(Page, PageSize);
}

public sealed class CreateCustomerRequest
{
    [Required, StringLength(50)] public string Code { get; set; } = string.Empty;
    [Required, StringLength(200)] public string NameAr { get; set; } = string.Empty;
    [StringLength(50)] public string? Phone { get; set; }
    public bool CreditEligible { get; set; }
    [StringLength(40)] public string? CreditLimitText { get; set; }
}

public sealed class UpdateCustomerRequest
{
    [Required, StringLength(200)] public string NameAr { get; set; } = string.Empty;
    [StringLength(50)] public string? Phone { get; set; }
    public bool? IsActive { get; set; }
    public bool? CreditEligible { get; set; }
    /// <summary>Optional maximum the customer may owe. Null/omitted keeps the current value; use ClearCreditLimit to make it open/unlimited.</summary>
    [StringLength(40)] public string? CreditLimitText { get; set; }
    public bool ClearCreditLimit { get; set; }
    [Range(1, uint.MaxValue)] public uint ConcurrencyToken { get; set; }
}

public sealed record CustomerResponse(Guid Id, string Code, string NameAr, string? Phone, bool IsActive, bool CreditEligible, string? CreditLimitText, DateTimeOffset CreatedAtUtc, DateTimeOffset UpdatedAtUtc, uint ConcurrencyToken, string? NameEn = null, string? Mobile = null, string? Telephone = null, string? Address = null, string? LegacySourceId = null, string? LegacyActiveRaw = null, string? LegacyDeletedRaw = null, bool LegacyLifecycleReviewRequired = false);
public sealed record BulkCustomerLifecycleRequest(IReadOnlyList<Guid> CustomerIds, bool IsActive, string Reason);
public sealed record BulkCustomerLifecycleResponse(int ChangedCount, IReadOnlyList<Guid> CustomerIds, bool IsActive);
