namespace PharmaCore.Api.Modules.CashFinancial.Entities;

/// <summary>Immutable, versioned evidence from legacy financial and account source tables.</summary>
public sealed class LegacyFinancialEvidence
{
    public Guid Id { get; set; }
    public string SourceLineageId { get; set; } = string.Empty;
    public string SourceTable { get; set; } = string.Empty;
    public string SourceRecordId { get; set; } = string.Empty;
    public string SourceFingerprint { get; set; } = string.Empty;
    public string EvidenceKind { get; set; } = string.Empty;
    public string ClassificationStatus { get; set; } = "Unclassified";
    public string? SourceInsertedAtText { get; set; }
    public DateOnly? SourceDate { get; set; }
    public string? AmountText { get; set; }
    public Guid? CustomerId { get; set; }
    public Guid? SupplierId { get; set; }
    public string? ActorSourceId { get; set; }
    public string? ActorNameAr { get; set; }
    public string SafeFieldsJson { get; set; } = "{}";
    public string RawEvidenceJson { get; set; } = "{}";
    public bool IsCurrentSnapshot { get; set; } = true;
    public string ReviewStatus { get; set; } = "NeedsReview";
    public string? ReviewNote { get; set; }
    public Guid? ReviewedByUserId { get; set; }
    public DateTimeOffset? ReviewedAtUtc { get; set; }
    public DateTimeOffset ImportedAtUtc { get; set; }
    public ICollection<LegacyFinancialEvidenceLink> Links { get; set; } = [];
}

/// <summary>A source reference occurrence. Reused legacy financial IDs intentionally have multiple links.</summary>
public sealed class LegacyFinancialEvidenceLink
{
    public Guid Id { get; set; }
    public Guid FinancialEvidenceId { get; set; }
    public string RelationshipKind { get; set; } = string.Empty;
    public string RelatedSourceTable { get; set; } = string.Empty;
    public string RelatedSourceRecordId { get; set; } = string.Empty;
    public Guid? TargetDocumentId { get; set; }
    public Guid? TargetLineId { get; set; }
    public string ResolutionStatus { get; set; } = "Unresolved";
    public string ReferenceField { get; set; } = string.Empty;
    public LegacyFinancialEvidence FinancialEvidence { get; set; } = null!;
}
