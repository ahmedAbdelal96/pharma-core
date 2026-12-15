namespace PharmaCore.Api.Modules.SuppliersPurchases.Entities;

/// <summary>Historical source document evidence. It is deliberately separate from operational purchase workflows.</summary>
public sealed class LegacyPurchaseEvidence
{
    public Guid Id { get; set; }
    public string SourceLineageId { get; set; } = string.Empty;
    public string SourceTable { get; set; } = string.Empty;
    public string SourceRecordId { get; set; } = string.Empty;
    public string SourceFingerprint { get; set; } = string.Empty;
    public string DocumentKind { get; set; } = "Purchase";
    public string HistoricalStatus { get; set; } = "HistoricalUnposted";
    public string? DocumentNumber { get; set; }
    public DateOnly? DocumentDate { get; set; }
    public Guid? SupplierId { get; set; }
    public Guid? StoreLocationId { get; set; }
    public string RawHeaderJson { get; set; } = "{}";
    public string MappingReviewJson { get; set; } = "[]";
    public DateTimeOffset UpdatedAtUtc { get; set; }
    public ICollection<LegacyPurchaseLineEvidence> Lines { get; set; } = [];
}

public sealed class LegacyPurchaseLineEvidence
{
    public Guid Id { get; set; }
    public Guid DocumentId { get; set; }
    public string SourceRecordId { get; set; } = string.Empty;
    public string SourceFingerprint { get; set; } = string.Empty;
    public Guid? CatalogProductId { get; set; }
    public string UnitStatus { get; set; } = "Unknown";
    public string RawLineJson { get; set; } = "{}";
    public string MappingReviewJson { get; set; } = "[]";
    public LegacyPurchaseEvidence Document { get; set; } = null!;
}
