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

    public bool IsActive { get; set; } = true;

    public Guid? UserAccountId { get; set; }

    public DateTimeOffset CreatedAtUtc { get; set; }

    public DateTimeOffset UpdatedAtUtc { get; set; }
}
