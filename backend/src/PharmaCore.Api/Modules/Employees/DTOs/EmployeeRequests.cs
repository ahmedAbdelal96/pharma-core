using System.Text.Json.Serialization;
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

public sealed record QueryEmployeeAccountsRequest(int Page = 1, int PageSize = 25, string? Search = null);

public sealed record CreateEmployeeRequest(
    string NameAr,
    string EmployeeCode,
    string? NameEn = null,
    string? PhoneNumber = null,
    DateOnly? HiredOn = null,
    Guid? JobId = null);

public sealed class UpdateEmployeeRequest
{
    public string NameAr { get; set; } = string.Empty;
    public string EmployeeCode { get; set; } = string.Empty;
    public uint ConcurrencyToken { get; set; }

    private string? nameEn;
    private string? phoneNumber;
    private DateOnly? hiredOn;
    private Guid? jobId;

    [JsonPropertyName("nameEn")]
    public string? NameEn { get => nameEn; set { nameEn = value; NameEnProvided = true; } }
    [JsonPropertyName("phoneNumber")]
    public string? PhoneNumber { get => phoneNumber; set { phoneNumber = value; PhoneNumberProvided = true; } }
    [JsonPropertyName("hiredOn")]
    public DateOnly? HiredOn { get => hiredOn; set { hiredOn = value; HiredOnProvided = true; } }
    [JsonPropertyName("jobId")]
    public Guid? JobId { get => jobId; set { jobId = value; JobIdProvided = true; } }

    [JsonIgnore] public bool NameEnProvided { get; private set; }
    [JsonIgnore] public bool PhoneNumberProvided { get; private set; }
    [JsonIgnore] public bool HiredOnProvided { get; private set; }
    [JsonIgnore] public bool JobIdProvided { get; private set; }
}

public sealed record ChangeEmployeeStatusRequest(EmploymentStatus Status, uint ConcurrencyToken, string Reason);

public sealed record LinkEmployeeAccountRequest(Guid UserAccountId, string Reason);
public sealed record SetMonthlySalaryRequest(string? AmountText, uint ConcurrencyToken, string Reason);

public sealed record EmployeeResponse(
    Guid Id,
    long? LegacyEmployeeId,
    string? EmployeeCode,
    string NameAr,
    string? NameEn,
    string? PhoneNumber,
    DateOnly? HiredOn,
    EmploymentStatus Status,
    EmploymentStatusSource StatusSource,
    bool LegacyIsActive,
    JobResponse? Job,
    UserAccountSummaryResponse? Account,
    uint ConcurrencyToken,
    DateTimeOffset CreatedAtUtc,
    DateTimeOffset UpdatedAtUtc,
    string? MonthlySalaryText);

public sealed record EmployeeListResponse(
    Guid Id,
    long? LegacyEmployeeId,
    string? EmployeeCode,
    string NameAr,
    string? NameEn,
    EmploymentStatus Status,
    EmploymentStatusSource StatusSource,
    JobResponse? Job,
    UserAccountSummaryResponse? Account,
    uint ConcurrencyToken,
    string? MonthlySalaryText);

public sealed record MonthlySalaryEmployeeResponse(Guid ObligationId, Guid EmployeeId, string EmployeeName, string? EmployeeCode, string AgreedAmountText, string PaidAmountText, string RemainingAmountText, string Status, IReadOnlyList<SalaryPaymentResponse> Payments);
public sealed record SalaryPaymentResponse(Guid Id, Guid FinancialDocumentId, string AmountText, DateOnly PaymentDate, string Status, Guid? MovementId);
public sealed record MonthlySalarySummaryResponse(int Year, int Month, string AgreedTotalText, string PaidTotalText, string RemainingTotalText, int ConfiguredEmployees, int UnknownSalaryEmployees, IReadOnlyList<MonthlySalaryEmployeeResponse> Employees);
public sealed record PrepareMonthlySalariesRequest(int Year, int Month);
public sealed record CreateSalaryPaymentRequest(Guid ObligationId, Guid AccountId, string AmountText, DateOnly PaymentDate, string IdempotencyKey);

public sealed record JobResponse(Guid Id, long? LegacyJobId, string Code, string? NameAr, string? NameEn, bool IsActive);

public sealed record UserAccountSummaryResponse(Guid Id, string Username, string DisplayName, string Status);
