namespace PharmaCore.Api.Modules.Inventory.Entities;

public sealed class StockCountLine
{
    public Guid Id { get; set; }
    public Guid StockCountSessionId { get; set; }
    public Guid StockIdentityId { get; set; }
    public string CountedQuantityText { get; set; } = string.Empty;
    public decimal? CountedQuantity { get; set; }
    public string? ExactCountedQuantityNumerator { get; set; }
    public string? ExactCountedQuantityDenominator { get; set; }
    public decimal? ExpectedQuantity { get; set; }
    public string? ExactExpectedQuantityNumerator { get; set; }
    public string? ExactExpectedQuantityDenominator { get; set; }
    public decimal? VarianceQuantity { get; set; }
    public string? ExactVarianceQuantityNumerator { get; set; }
    public string? ExactVarianceQuantityDenominator { get; set; }
    public string? ReviewState { get; set; }
    public DateTimeOffset CreatedAtUtc { get; set; }
    public DateTimeOffset UpdatedAtUtc { get; set; }

    public StockCountSession StockCountSession { get; set; } = null!;
    public StockIdentity StockIdentity { get; set; } = null!;
}
