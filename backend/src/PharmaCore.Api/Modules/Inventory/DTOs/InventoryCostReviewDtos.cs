using System.ComponentModel.DataAnnotations;
using PharmaCore.Api.Common.Pagination;
using PharmaCore.Api.Modules.Inventory.Entities;

namespace PharmaCore.Api.Modules.Inventory.DTOs;

public sealed class QueryInventoryCostReviewRequest
{
    public int Page { get; set; } = 1;
    public int PageSize { get; set; } = 25;
    public string? Search { get; set; }
    public Guid? StoreId { get; set; }
    public DateOnly? ExpiryFrom { get; set; }
    public DateOnly? ExpiryTo { get; set; }
    public PageRequest ToPageRequest() => new(Page, PageSize);
}

public sealed record InventoryCostReviewRow(Guid CostLayerId, Guid StockIdentityId, Guid ProductId, string ProductNameAr,
    Guid StoreId, string StoreNameAr, Guid UnitId, string UnitNameAr, string ExactQuantityNumerator,
    string ExactQuantityDenominator, string RemainingQuantityNumerator, string RemainingQuantityDenominator,
    DateOnly? ExpiryDate, string SourceDocumentId, string? SourceLineId, string CostStatus, uint ConcurrencyToken,
    int ApprovalEventCount);

public sealed record InventoryCostReviewPage(IReadOnlyList<InventoryCostReviewRow> Items, int Page, int PageSize, int TotalCount);
public sealed record InventoryCostApprovalHistoryRow(Guid Id, Guid CostLayerId, string ProductNameAr, string StoreNameAr,
    string UnitNameAr, string ExactQuantityNumerator, string ExactQuantityDenominator, string AmountText,
    string Status, string? ActorName, string Reason, string SourceEvidenceReference, DateTimeOffset ApprovedAtUtc);
public sealed record InventoryCostApprovalHistoryPage(IReadOnlyList<InventoryCostApprovalHistoryRow> Items, int Page, int PageSize, int TotalCount);

public sealed class ApproveOpeningCostRequest
{
    [Range(1, uint.MaxValue)] public uint ConcurrencyToken { get; set; }
    [Required, StringLength(32)] public string AcquisitionAmountText { get; set; } = string.Empty;
    [Required, StringLength(500)] public string Reason { get; set; } = string.Empty;
    [Required, StringLength(200)] public string SourceEvidenceReference { get; set; } = string.Empty;
    [Required, StringLength(500)] public string IdempotencyKey { get; set; } = string.Empty;
}

public sealed record InventoryCostReviewResult(Guid CostLayerId, string Status, string? Message, string? ApprovedAmountText);
public sealed class BulkApproveOpeningCostRequest
{
    [Required, MinLength(1), MaxLength(100)] public List<BulkOpeningCostApprovalItem> Items { get; set; } = [];
}
public sealed record BulkOpeningCostApprovalItem(Guid CostLayerId, ApproveOpeningCostRequest Approval);
public sealed record BulkInventoryCostReviewResult(IReadOnlyList<InventoryCostReviewResult> Items, int ApprovedCount, int NeedsReviewCount);

public sealed class CorrectHistoricalCostRequest
{
    [Required, StringLength(32)] public string CostAmountText { get; set; } = string.Empty;
    [Required, StringLength(500)] public string Reason { get; set; } = string.Empty;
    [Required, StringLength(200)] public string SourceEvidenceReference { get; set; } = string.Empty;
    [Required, StringLength(500)] public string IdempotencyKey { get; set; } = string.Empty;
}
public sealed record HistoricalCostCorrectionResponse(Guid CorrectionId, Guid OriginalCostMovementId, string CostAmountText, string Status, bool WasAlreadyRecorded);

public sealed record OpeningCostImportInput(int RowNumber, string CostLayerIdText, string AcquisitionAmountText, string Reason, string SourceEvidenceReference, string IdempotencyKey, string ConcurrencyTokenText);
public sealed record OpeningCostImportRow(int RowNumber, Guid? CostLayerId, string? ProductNameAr, string AcquisitionAmountText, string Reason, string SourceEvidenceReference, string IdempotencyKey, uint? ConcurrencyToken, bool IsValid, IReadOnlyList<string> Errors);
public sealed record OpeningCostImportPreview(IReadOnlyList<OpeningCostImportRow> Rows, int ValidCount, int RejectedCount);
