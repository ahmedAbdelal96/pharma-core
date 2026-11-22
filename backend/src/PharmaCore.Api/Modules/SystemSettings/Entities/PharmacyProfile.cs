namespace PharmaCore.Api.Modules.SystemSettings.Entities;

public sealed class PharmacyProfile
{
    public Guid Id { get; set; }

    public Guid PlatformInstallationId { get; set; }

    public required string NameAr { get; set; }

    public string? NameEn { get; set; }

    public string? OwnerName { get; set; }

    public string? ManagerName { get; set; }

    public string? Phone { get; set; }

    public string? Address { get; set; }

    public DateTimeOffset CreatedAtUtc { get; set; }

    public DateTimeOffset UpdatedAtUtc { get; set; }
}
