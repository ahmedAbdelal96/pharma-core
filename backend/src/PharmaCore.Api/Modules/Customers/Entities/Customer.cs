namespace PharmaCore.Api.Modules.Customers.Entities;

public sealed class Customer
{
    public Guid Id { get; set; }
    public string Code { get; set; } = string.Empty;
    public string NameAr { get; set; } = string.Empty;
    public string? NameEn { get; set; }
    public string? Phone { get; set; }
    public string? Mobile { get; set; }
    public string? Telephone { get; set; }
    public string? Address { get; set; }
    public bool IsActive { get; set; } = true;
    public bool CreditEligible { get; set; }
    public decimal? CreditLimit { get; set; }
    public string? LegacySourceSystem { get; set; }
    public string? LegacySourceTable { get; set; }
    public string? LegacySourceId { get; set; }
    public string? LegacySourceFingerprint { get; set; }
    public string? LegacyActiveRaw { get; set; }
    public string? LegacyDeletedRaw { get; set; }
    public bool LegacyLifecycleReviewRequired { get; set; }
    public string? LegacyImportedProfileJson { get; set; }
    public Guid? CreatedByUserId { get; set; }
    public Guid? UpdatedByUserId { get; set; }
    public DateTimeOffset CreatedAtUtc { get; set; }
    public DateTimeOffset UpdatedAtUtc { get; set; }
}
