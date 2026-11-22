namespace PharmaCore.Api.Modules.Inventory.Entities;

public sealed class OpeningStockBaseline
{
    public Guid Id { get; set; }
    public Guid StockIdentityId { get; set; }
    public Guid UnitDefinitionId { get; set; }
    public OpeningSourceType SourceType { get; set; }
    public OpeningBaselineStatus Status { get; set; } = OpeningBaselineStatus.Draft;
    public ReconciliationStatus ReconciliationStatus { get; set; } = ReconciliationStatus.NotReviewed;
    public string RawQuantityText { get; set; } = string.Empty;
    public decimal? NormalizedQuantity { get; set; }
    public string? ExactQuantityNumerator { get; set; }
    public string? ExactQuantityDenominator { get; set; }
    public string? SourceSystem { get; set; }
    public string? SourceTable { get; set; }
    public string? SourceRecordId { get; set; }
    public string? SourceSnapshotReference { get; set; }
    public DateTimeOffset? SourceSnapshotAtUtc { get; set; }
    public string MappingVersion { get; set; } = string.Empty;
    public string IdempotencyKey { get; set; } = string.Empty;
    public string? DecisionCodes { get; set; }
    public string? Reason { get; set; }
    public string? ReconciliationReference { get; set; }
    public Guid? CreatedByUserId { get; set; }
    public Guid? ApprovedByUserId { get; set; }
    public DateTimeOffset CreatedAtUtc { get; set; }
    public DateTimeOffset UpdatedAtUtc { get; set; }
    public DateTimeOffset? ApprovedAtUtc { get; set; }

    public StockIdentity StockIdentity { get; set; } = null!;
}
