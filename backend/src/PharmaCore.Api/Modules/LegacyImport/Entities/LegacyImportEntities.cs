namespace PharmaCore.Api.Modules.LegacyImport.Entities;

public enum LegacyImportRunStatus
{
    Processing,
    Completed,
    Failed
}

public enum LegacyImportChangeKind
{
    New,
    Changed,
    Unchanged,
    NeedsReview,
    MissingFromLatestSnapshot
}

public enum LegacyMappingStatus
{
    PendingReview,
    Mapped,
    Ambiguous,
    Deferred
}

public enum UnifiedLegacyRefreshStatus
{
    Running,
    Completed,
    Rejected,
    Failed
}

/// <summary>Durable orchestration checkpoint for one coordinated backup refresh.</summary>
public sealed class UnifiedLegacyRefreshExecution
{
    public Guid Id { get; set; }
    public string BackupFileName { get; set; } = string.Empty;
    public string MappingVersion { get; set; } = string.Empty;
    public Guid? LegacyImportRunId { get; set; }
    public string? SourceLineageId { get; set; }
    public string? SourceDatabaseName { get; set; }
    public string? SnapshotFingerprint { get; set; }
    public DateTimeOffset? SourceBackupStartedAtUtc { get; set; }
    public UnifiedLegacyRefreshStatus Status { get; set; }
    public string CurrentStage { get; set; } = "ValidatingAndStaging";
    public string SourceStageStatus { get; set; } = "Pending";
    public string ProductsStageStatus { get; set; } = "Pending";
    public string InventoryStageStatus { get; set; } = "Pending";
    public string BusinessStageStatus { get; set; } = "Pending";
    public string? ProductsResultJson { get; set; }
    public string? InventoryResultJson { get; set; }
    public string? BusinessResultJson { get; set; }
    public string? FailureCode { get; set; }
    public Guid? CreatedByUserId { get; set; }
    public int AttemptCount { get; set; }
    public DateTimeOffset StartedAtUtc { get; set; }
    public DateTimeOffset UpdatedAtUtc { get; set; }
    public DateTimeOffset? CompletedAtUtc { get; set; }
}

public sealed class LegacyImportRun
{
    public Guid Id { get; set; }
    public string BackupFileName { get; set; } = string.Empty;
    public string SourceLineageId { get; set; } = string.Empty;
    public string SourceDatabaseName { get; set; } = string.Empty;
    public string BackupFingerprint { get; set; } = string.Empty;
    public string MappingVersion { get; set; } = string.Empty;
    public LegacyImportRunStatus Status { get; set; }
    public string? FailureReason { get; set; }
    public int ProductRowCount { get; set; }
    public int InventoryRowCount { get; set; }
    public int CustomerRowCount { get; set; }
    public int SupplierRowCount { get; set; }
    public int CompanyRowCount { get; set; }
    public int ProductSupplierRowCount { get; set; }
    public int FinancialEvidenceRowCount { get; set; }
    public int ArchivedTableCount { get; set; }
    public long ArchivedRowCount { get; set; }
    public int ExcludedSensitiveColumnCount { get; set; }
    public int NewCount { get; set; }
    public int ChangedCount { get; set; }
    public int UnchangedCount { get; set; }
    public int ReviewCount { get; set; }
    public int MissingCount { get; set; }
    public Guid? CreatedByUserId { get; set; }
    public DateTimeOffset StartedAtUtc { get; set; }
    public DateTimeOffset? CompletedAtUtc { get; set; }
    public DateTimeOffset UpdatedAtUtc { get; set; }

    public LegacyImportSourceSnapshot Snapshot { get; set; } = null!;
    public ICollection<LegacyImportChange> Changes { get; set; } = [];
}

public sealed class LegacyImportSourceSnapshot
{
    public Guid Id { get; set; }
    public Guid RunId { get; set; }
    public string SourceLineageId { get; set; } = string.Empty;
    public string SourceDatabaseName { get; set; } = string.Empty;
    public string BackupFileName { get; set; } = string.Empty;
    public string BackupFingerprint { get; set; } = string.Empty;
    public string MappingVersion { get; set; } = string.Empty;
    public string AnalysisDatabaseName { get; set; } = string.Empty;
    public string SchemaFingerprint { get; set; } = string.Empty;
    public bool IsReadOnlyVerified { get; set; }
    public int BackupSetPosition { get; set; }
    public DateTimeOffset? BackupStartedAtUtc { get; set; }
    public bool IsCurrentBaseline { get; set; }
    public DateTimeOffset CapturedAtUtc { get; set; }

    public LegacyImportRun Run { get; set; } = null!;
    public ICollection<LegacyProductObservation> Products { get; set; } = [];
    public ICollection<LegacyInventoryObservation> Inventory { get; set; } = [];
    public ICollection<LegacyStoreObservation> Stores { get; set; } = [];
    public ICollection<LegacyBusinessObservation> BusinessRows { get; set; } = [];
    public ICollection<LegacyArchiveTable> ArchiveTables { get; set; } = [];
    public ICollection<LegacyArchiveRow> ArchiveRows { get; set; } = [];
}

/// <summary>Source schema and row count for a complete, read-only legacy table snapshot.</summary>
public sealed class LegacyArchiveTable
{
    public Guid Id { get; set; }
    public Guid SourceSnapshotId { get; set; }
    public string SourceTable { get; set; } = string.Empty;
    public string SchemaJson { get; set; } = "[]";
    public long SourceRowCount { get; set; }
    public string ExcludedSensitiveColumnsJson { get; set; } = "[]";
    public DateTimeOffset CapturedAtUtc { get; set; }
    public LegacyImportSourceSnapshot SourceSnapshot { get; set; } = null!;
}

/// <summary>Lossless non-credential field values from each legacy row, kept as immutable source evidence.</summary>
public sealed class LegacyArchiveRow
{
    public Guid Id { get; set; }
    public Guid SourceSnapshotId { get; set; }
    public string SourceTable { get; set; } = string.Empty;
    public long RowOrdinal { get; set; }
    public string? SourceKeyJson { get; set; }
    public string RowFingerprint { get; set; } = string.Empty;
    public string DataJson { get; set; } = "{}";
    public LegacyImportSourceSnapshot SourceSnapshot { get; set; } = null!;
}

/// <summary>Immutable source evidence for customer, supplier, company and supplier-product rows.</summary>
public sealed class LegacyBusinessObservation
{
    public Guid Id { get; set; }
    public Guid SourceSnapshotId { get; set; }
    public string SourceTable { get; set; } = string.Empty;
    public string SourceRecordId { get; set; } = string.Empty;
    public string CanonicalSourceKeyJson { get; set; } = string.Empty;
    public string RowFingerprint { get; set; } = string.Empty;
    public string? DisplayName { get; set; }
    public string RawDataJson { get; set; } = "{}";
    public LegacyImportChangeKind ChangeKind { get; set; }
    public string ReviewReason { get; set; } = string.Empty;
    public DateTimeOffset CreatedAtUtc { get; set; }
    public LegacyImportSourceSnapshot SourceSnapshot { get; set; } = null!;
}

public sealed class LegacyStoreObservation
{
    public Guid Id { get; set; }
    public Guid SourceSnapshotId { get; set; }
    public string SourceRecordId { get; set; } = string.Empty;
    public string RowFingerprint { get; set; } = string.Empty;
    public string? Code { get; set; }
    public string? NameAr { get; set; }
    public string? NameEn { get; set; }
    public string? ActiveRaw { get; set; }
    public int InventoryRowCount { get; set; }
    public int SalesHeaderCount { get; set; }
    public int PurchaseHeaderCount { get; set; }
    public DateTimeOffset CreatedAtUtc { get; set; }
    public LegacyImportSourceSnapshot SourceSnapshot { get; set; } = null!;
}

public sealed class LegacyProductMapping
{
    public Guid Id { get; set; }
    public string SourceLineageId { get; set; } = string.Empty;
    public string SourceTable { get; set; } = string.Empty;
    public string SourceRecordId { get; set; } = string.Empty;
    public Guid? TargetProductId { get; set; }
    public LegacyMappingStatus Status { get; set; }
    public string? CurrentFingerprint { get; set; }
    public string? LastPromotedFingerprint { get; set; }
    public Guid? LastObservedSnapshotId { get; set; }
    public DateTimeOffset CreatedAtUtc { get; set; }
    public DateTimeOffset UpdatedAtUtc { get; set; }
}

public sealed class LegacyCatalogReferenceCandidate
{
    public Guid Id { get; set; }
    public string SourceLineageId { get; set; } = string.Empty;
    public string ReferenceKind { get; set; } = string.Empty;
    public string SourceTable { get; set; } = string.Empty;
    public string SourceRecordId { get; set; } = string.Empty;
    public string? NameAr { get; set; }
    public string? NameEn { get; set; }
    public string? SourceStatusRaw { get; set; }
    public string RowFingerprint { get; set; } = string.Empty;
    public string ReviewState { get; set; } = "UNREVIEWED";
    public DateTimeOffset CreatedAtUtc { get; set; }
    public DateTimeOffset UpdatedAtUtc { get; set; }
}

public sealed class LegacyProductObservation
{
    public Guid Id { get; set; }
    public Guid SourceSnapshotId { get; set; }
    public string SourceTable { get; set; } = "Products";
    public string SourceRecordId { get; set; } = string.Empty;
    public string CanonicalSourceKeyJson { get; set; } = string.Empty;
    public string RowFingerprint { get; set; } = string.Empty;
    public string? NameAr { get; set; }
    public string? NameEn { get; set; }
    public string? ScientificName { get; set; }
    public string? ProductCode { get; set; }
    public string? FastCode { get; set; }
    public string? InternalCode { get; set; }
    public string? PrintBarcodeFlagRaw { get; set; }
    public long? CompanyId { get; set; }
    public long? GroupId { get; set; }
    public long? DescriptionId { get; set; }
    public long? SiteId { get; set; }
    public string? Unit1Raw { get; set; }
    public string? Unit2Raw { get; set; }
    public string? Unit3Raw { get; set; }
    public string? Unit1Part2Raw { get; set; }
    public string? Unit1Part3Raw { get; set; }
    public string? SaleUnitRaw { get; set; }
    public string? SellPriceText { get; set; }
    public string? Unit2SellPriceText { get; set; }
    public string? Unit3SellPriceText { get; set; }
    public string? BuyPriceText { get; set; }
    public string? TaxPriceText { get; set; }
    public string? ActiveRaw { get; set; }
    public string? DeletedRaw { get; set; }
    public string? HasExpiryRaw { get; set; }
    public string IdentifierCandidatesJson { get; set; } = "[]";
    public string? CompanyNameArCandidate { get; set; }
    public string? CompanyNameEnCandidate { get; set; }
    public string? GroupNameArCandidate { get; set; }
    public string? GroupNameEnCandidate { get; set; }
    public string? DescriptionNameArCandidate { get; set; }
    public string? DescriptionNameEnCandidate { get; set; }
    public string? Unit1NameCandidate { get; set; }
    public string? Unit2NameCandidate { get; set; }
    public string? Unit3NameCandidate { get; set; }
    public string? Unit1SaleRaw { get; set; }
    public string? DrugRaw { get; set; }
    public string? AmountZeroRaw { get; set; }
    public string? MinusRaw { get; set; }
    public string? MadeRaw { get; set; }
    public string ReviewReason { get; set; } = string.Empty;
    public LegacyImportChangeKind ChangeKind { get; set; }
    public DateTimeOffset CreatedAtUtc { get; set; }

    public LegacyImportSourceSnapshot SourceSnapshot { get; set; } = null!;
}

public sealed class LegacyInventoryObservation
{
    public Guid Id { get; set; }
    public Guid SourceSnapshotId { get; set; }
    public string SourceTable { get; set; } = "Product_Amount";
    public string SourceRecordId { get; set; } = string.Empty;
    public string CanonicalSourceKeyJson { get; set; } = string.Empty;
    public string RowFingerprint { get; set; } = string.Empty;
    public long? LegacyStoreId { get; set; }
    public long? LegacyProductId { get; set; }
    public long? LegacyCounterId { get; set; }
    public long? LegacyVendorId { get; set; }
    public string RawQuantityText { get; set; } = string.Empty;
    public string? RawBuyPriceText { get; set; }
    public string? RawSellPriceText { get; set; }
    public string? RawTaxPriceText { get; set; }
    public string? RawExpiryText { get; set; }
    public string? RawInsertDateText { get; set; }
    public string? RawUpdateDateText { get; set; }
    public string ReviewReason { get; set; } = string.Empty;
    public LegacyImportChangeKind ChangeKind { get; set; }
    public DateTimeOffset CreatedAtUtc { get; set; }

    public LegacyImportSourceSnapshot SourceSnapshot { get; set; } = null!;
}

public sealed class LegacyImportChange
{
    public Guid Id { get; set; }
    public Guid RunId { get; set; }
    public string Domain { get; set; } = string.Empty;
    public string SourceTable { get; set; } = string.Empty;
    public string SourceRecordId { get; set; } = string.Empty;
    public string? DisplayName { get; set; }
    public LegacyImportChangeKind ChangeKind { get; set; }
    public string? PreviousFingerprint { get; set; }
    public string? CurrentFingerprint { get; set; }
    public string ReviewReason { get; set; } = string.Empty;
    public DateTimeOffset CreatedAtUtc { get; set; }

    public LegacyImportRun Run { get; set; } = null!;
}
