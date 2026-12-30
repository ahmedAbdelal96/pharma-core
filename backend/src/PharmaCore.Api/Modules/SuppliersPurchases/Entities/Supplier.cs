namespace PharmaCore.Api.Modules.SuppliersPurchases.Entities;

public sealed class Supplier
{
    public Guid Id { get; set; }
    public required string Code { get; set; }
    public required string NameAr { get; set; }
    public string? NameEn { get; set; }
    public string? Phone { get; set; }
    public string? Mobile { get; set; }
    public string? Telephone { get; set; }
    public string? Address { get; set; }
    public string? CompanyCode { get; set; }
    public SupplierLifecycle Lifecycle { get; set; } = SupplierLifecycle.Active;
    // Null means open/unlimited, per owner rule.
    public decimal? MaxPayableLimit { get; set; }
    public string Provenance { get; set; } = "MODERN";
    public string? LegacySourceSystem { get; set; }
    public string? LegacySourceTable { get; set; }
    public string? LegacySourceId { get; set; }
    public string? LegacySourceFingerprint { get; set; }
    public string? LegacyActiveRaw { get; set; }
    public string? LegacyDeletedRaw { get; set; }
    public string? LegacyOriginalCodeRaw { get; set; }
    public string? LegacyImportedProfileJson { get; set; }
    public string? LegacyReviewReason { get; set; }
    public Guid? CreatedByUserId { get; set; }
    public Guid? UpdatedByUserId { get; set; }
    public DateTimeOffset CreatedAtUtc { get; set; }
    public DateTimeOffset UpdatedAtUtc { get; set; }
    public ICollection<SupplierProductAssociation> ProductAssociations { get; set; } = [];
    public ICollection<PurchaseDocument> PurchaseDocuments { get; set; } = [];
}
