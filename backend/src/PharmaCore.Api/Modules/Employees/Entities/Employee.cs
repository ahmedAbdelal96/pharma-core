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

    public EmploymentStatus Status { get; set; } = EmploymentStatus.Active;

    public EmploymentStatusSource StatusSource { get; set; } = EmploymentStatusSource.Modern;

    // Preserved source evidence only. Legacy active/deleted flags were not semantically verified.
    public bool LegacyIsActive { get; set; }

    public Guid? JobId { get; set; }

    public Guid? UserAccountId { get; set; }

    public DateTimeOffset CreatedAtUtc { get; set; }

    public DateTimeOffset UpdatedAtUtc { get; set; }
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
