namespace PharmaCore.Api.Modules.CashFinancial.Entities;

[System.Text.Json.Serialization.JsonConverter(typeof(System.Text.Json.Serialization.JsonStringEnumConverter))]
public enum CashierShiftStatus { Open, Closed, NeedsReview, Reviewed, ClosedWithoutCount }

public sealed class CashierShift
{
    public Guid Id { get; set; }
    public Guid AccountId { get; set; }
    public Guid CashierUserId { get; set; }
    public DateOnly BusinessDate { get; set; }
    public decimal OpeningCount { get; set; }
    public string OpeningCountText { get; set; } = string.Empty;
    public decimal? ExpectedClosing { get; set; }
    public string? ExpectedClosingText { get; set; }
    public decimal? CountedClosing { get; set; }
    public string? CountedClosingText { get; set; }
    public decimal? Variance { get; set; }
    public string? VarianceText { get; set; }
    public CashierShiftStatus Status { get; set; } = CashierShiftStatus.Open;
    public string? CloseReason { get; set; }
    public bool ClosedWithoutCount { get; set; }
    public string? ReviewNote { get; set; }
    public Guid? ClosedByUserId { get; set; }
    public Guid? ReviewedByUserId { get; set; }
    public Guid? HandedOverToUserId { get; set; }
    public DateTimeOffset OpenedAtUtc { get; set; }
    public DateTimeOffset? ClosedAtUtc { get; set; }
    public DateTimeOffset? ReviewedAtUtc { get; set; }
}
