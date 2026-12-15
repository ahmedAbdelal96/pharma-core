namespace PharmaCore.Api.Modules.Sales.Entities;

/// <summary>Read-only source evidence for legacy sales and returns. It is never an operational posting.</summary>
public sealed class LegacySalesEvidence
{
    public Guid Id { get; set; }
    public string SourceLineageId { get; set; } = string.Empty;
    public string SourceTable { get; set; } = string.Empty;
    public string SourceRecordId { get; set; } = string.Empty;
    public string SourceFingerprint { get; set; } = string.Empty;
    public string DocumentKind { get; set; } = string.Empty;
    public string HistoricalStatus { get; set; } = "HistoricalUnposted";
    public string? SourceDocumentNumber { get; set; }
    public DateTimeOffset? SourceDocumentDate { get; set; }
    public DateTimeOffset? SourceInsertedAt { get; set; }
    public string CustomerAttribution { get; set; } = "Unknown";
    public Guid? CustomerId { get; set; }
    public Guid? StoreLocationId { get; set; }
    public string? CashierSourceId { get; set; }
    public Guid? CashierEmployeeId { get; set; }
    public string? InsertActorSourceId { get; set; }
    public Guid? InsertActorEmployeeId { get; set; }
    public string RawHeaderJson { get; set; } = "{}";
    public string MappingReviewJson { get; set; } = "[]";
    public DateTimeOffset ImportedAtUtc { get; set; }
    public ICollection<LegacySalesLineEvidence> Lines { get; set; } = [];
}

public sealed class LegacySalesLineEvidence
{
    public Guid Id { get; set; }
    public Guid DocumentId { get; set; }
    public string SourceTable { get; set; } = string.Empty;
    public string SourceRecordId { get; set; } = string.Empty;
    public string SourceFingerprint { get; set; } = string.Empty;
    public Guid? CatalogProductId { get; set; }
    public Guid? OriginalSaleDocumentId { get; set; }
    public Guid? OriginalSaleLineId { get; set; }
    public string? OriginalSalesSourceId { get; set; }
    public string? OriginalDetailsSourceId { get; set; }
    public string UnitStatus { get; set; } = "Unverified";
    public string MappingReviewJson { get; set; } = "[]";
    public string RawLineJson { get; set; } = "{}";
    public LegacySalesEvidence Document { get; set; } = null!;
}
