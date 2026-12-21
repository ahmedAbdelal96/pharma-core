namespace PharmaCore.Api.Modules.Employees.Entities;

public sealed class Employee
{
    public Guid Id { get; set; }

    public long? LegacyEmployeeId { get; set; }

    public string? EmployeeCode { get; set; }

    public required string NameAr { get; set; }

    public string? NameEn { get; set; }

    public string? PhoneNumber { get; set; }

    public DateOnly? HiredOn { get; set; }

    // Current agreed monthly salary. Null means the amount is unknown or not configured.
    public decimal? MonthlySalary { get; set; }

    public EmploymentStatus Status { get; set; } = EmploymentStatus.Active;

    public EmploymentStatusSource StatusSource { get; set; } = EmploymentStatusSource.Modern;

    // Preserved source evidence only. Legacy active/deleted flags were not semantically verified.
    public bool LegacyIsActive { get; set; }

    public Guid? JobId { get; set; }

    public Guid? UserAccountId { get; set; }

    public DateTimeOffset CreatedAtUtc { get; set; }

    public DateTimeOffset UpdatedAtUtc { get; set; }
}

public sealed class MonthlySalaryObligation
{
    public Guid Id { get; set; }
    public Guid EmployeeId { get; set; }
    public int Year { get; set; }
    public int Month { get; set; }
    public decimal AgreedAmount { get; set; }
    public DateTimeOffset CreatedAtUtc { get; set; }
    public Guid CreatedByUserId { get; set; }
}

public sealed class SalaryPayment
{
    public Guid Id { get; set; }
    public Guid ObligationId { get; set; }
    public Guid FinancialDocumentId { get; set; }
    public decimal Amount { get; set; }
    public DateOnly PaymentDate { get; set; }
    public string IdempotencyKey { get; set; } = string.Empty;
    public Guid CreatedByUserId { get; set; }
    public DateTimeOffset CreatedAtUtc { get; set; }
}

[System.Text.Json.Serialization.JsonConverter(typeof(System.Text.Json.Serialization.JsonStringEnumConverter))]
public enum EmploymentStatus
{
    Active,
    Suspended,
    Retired,
    Deactivated
}

[System.Text.Json.Serialization.JsonConverter(typeof(System.Text.Json.Serialization.JsonStringEnumConverter))]
public enum EmploymentStatusSource
{
    Unknown,
    Modern,
    VerifiedLegacy
}
