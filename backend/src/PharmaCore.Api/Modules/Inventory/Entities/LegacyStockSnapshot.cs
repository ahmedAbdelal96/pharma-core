namespace PharmaCore.Api.Modules.Inventory.Entities;

public sealed class LegacyStockSnapshot
{
    public Guid Id { get; set; }
    public string SourceSystem { get; set; } = string.Empty;
    public string SourceTable { get; set; } = string.Empty;
    public string SourceRecordId { get; set; } = string.Empty;
    public long? LegacyStoreId { get; set; }
    public long? LegacyProductId { get; set; }
    public long? LegacyCounterId { get; set; }
    public string RawQuantityText { get; set; } = string.Empty;
    public string? RawExpiryText { get; set; }
    public string? RawBuyPriceText { get; set; }
    public string? RawSellPriceText { get; set; }
    public string? RawTaxPriceText { get; set; }
    public long? LegacyVendorId { get; set; }
    public decimal? ParsedQuantity { get; set; }
    public DateOnly? ParsedExpiryDate { get; set; }
    public string MappingVersion { get; set; } = string.Empty;
    public ReconciliationStatus ReconciliationStatus { get; set; } = ReconciliationStatus.NotReviewed;
    public string? RejectReason { get; set; }
    public Guid? TargetStoreLocationId { get; set; }
    public Guid? TargetStockIdentityId { get; set; }
    public DateTimeOffset? SourceObservedAtUtc { get; set; }
    public DateTimeOffset CreatedAtUtc { get; set; }
}
