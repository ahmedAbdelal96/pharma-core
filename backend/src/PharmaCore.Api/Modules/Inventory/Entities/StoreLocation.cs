namespace PharmaCore.Api.Modules.Inventory.Entities;

public sealed class StoreLocation
{
    public Guid Id { get; set; }
    public string? Code { get; set; }
    public required string NameAr { get; set; }
    public string? NameEn { get; set; }
    public StoreLocationLifecycle Lifecycle { get; set; } = StoreLocationLifecycle.Draft;
    public bool IsPrimary { get; set; }
    public string? LegacySourceSystem { get; set; }
    public string? LegacySourceTable { get; set; }
    public string? LegacySourceId { get; set; }
    public string? LegacyActiveRaw { get; set; }
    public Guid? CreatedByUserId { get; set; }
    public Guid? UpdatedByUserId { get; set; }
    public DateTimeOffset CreatedAtUtc { get; set; }
    public DateTimeOffset UpdatedAtUtc { get; set; }

    public ICollection<StockIdentity> StockIdentities { get; set; } = [];
}
