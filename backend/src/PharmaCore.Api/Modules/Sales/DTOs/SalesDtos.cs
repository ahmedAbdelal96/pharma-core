using System.ComponentModel.DataAnnotations;
using PharmaCore.Api.Common.Pagination;
using PharmaCore.Api.Modules.CashFinancial.DTOs;
using PharmaCore.Api.Modules.Inventory.DTOs;
using PharmaCore.Api.Modules.ProductsCatalog.DTOs;
using PharmaCore.Api.Modules.Sales.Entities;

namespace PharmaCore.Api.Modules.Sales.DTOs;

public sealed class CheckoutLineRequest
{
    [Required] public Guid ProductId { get; set; }
    [Required] public Guid UnitDefinitionId { get; set; }
    [Required, StringLength(120)] public string QuantityText { get; set; } = string.Empty;
    public Guid? StockIdentityId { get; set; }
    public Guid? PriceId { get; set; }
    public SalesDiscountKind? DiscountKind { get; set; }
    [StringLength(40)] public string? DiscountValueText { get; set; }
    [StringLength(500)] public string? DiscountReason { get; set; }
    [StringLength(40)] public string? PriceOverrideText { get; set; }
    [StringLength(500)] public string? PriceOverrideReason { get; set; }
}

public sealed class CheckoutRequest
{
    [Required] public Guid StoreLocationId { get; set; }
    public Guid? CustomerId { get; set; }
    [Required, StringLength(500)] public string IdempotencyKey { get; set; } = string.Empty;
    [StringLength(500)] public string? Notes { get; set; }
    [StringLength(40)] public string? CashReceivedText { get; set; }
    public SalesDiscountKind? InvoiceDiscountKind { get; set; }
    [StringLength(40)] public string? InvoiceDiscountValueText { get; set; }
    [StringLength(500)] public string? InvoiceDiscountReason { get; set; }
    [Required, MinLength(1), MaxLength(100)] public List<CheckoutLineRequest> Lines { get; set; } = [];
    public List<SaleSettlementAllocation> Allocations { get; set; } = [];
}

public sealed class ReturnLineRequest
{
    [Required] public Guid OriginalSaleLineId { get; set; }
    [Required, StringLength(120)] public string QuantityText { get; set; } = string.Empty;
    public ReturnDisposition Disposition { get; set; } = ReturnDisposition.Quarantine;
    [StringLength(40)] public string? RefundAmountText { get; set; }
    public bool NoRefund { get; set; }
}

public sealed class CreateSalesReturnRequest
{
    [Required] public Guid OriginalSaleId { get; set; }
    [Required, StringLength(500)] public string IdempotencyKey { get; set; } = string.Empty;
    [Required, StringLength(500)] public string Reason { get; set; } = string.Empty;
    [Required, MinLength(1)] public List<ReturnLineRequest> Lines { get; set; } = [];
    public SaleTenderMethod? RefundMethod { get; set; }
    public Guid? RefundAccountId { get; set; }
}

public sealed class PrintAttemptRequest { [Required, StringLength(40)] public string Outcome { get; set; } = string.Empty; [StringLength(200)] public string? ClientReference { get; set; } }
public sealed class QuerySalesRequest { public int Page { get; set; } = 1; public int PageSize { get; set; } = 25; public Guid? StoreLocationId { get; set; } public string? Search { get; set; } public PageRequest ToPageRequest() => new(Page, PageSize); }
public sealed class QueryPosProductsRequest { public int Page { get; set; } = 1; public int PageSize { get; set; } = 20; public string? Search { get; set; } public Guid? ProductId { get; set; } public Guid StoreLocationId { get; set; } public PageRequest ToPageRequest() => new(Page, Math.Min(PageSize, 50)); }

public sealed record SaleLineResponse(Guid Id, int LineNumber, Guid ProductId, string ProductNameAr, Guid UnitDefinitionId, string UnitNameAr, Guid StockIdentityId, string QuantityText, string ExactQuantityNumerator, string ExactQuantityDenominator, string UnitPriceText, string LineTotalText, Guid PackagingDefinitionId, int PackagingVersionNumber, Guid? InventoryMovementId, string? OriginalUnitPriceText = null, string? GrossAmountText = null, string? LineDiscountAmountText = null, string? InvoiceDiscountAmountText = null, string? DiscountReason = null, bool IsPriceOverride = false, string? PriceOverrideReason = null);
public sealed record SaleCheckoutResponse(Guid Id, long DocumentNumber, Guid StoreLocationId, Guid? CustomerId, SaleDocumentStatus Status, string TotalText, string Currency, IReadOnlyList<SaleLineResponse> Lines, IReadOnlyList<SaleSettlementAllocation> Allocations, IReadOnlyList<Guid> FinancialMovementIds, Guid? ReceivableId, string InventoryStatus, string FinancialStatus, string ChangeText, string ReceiptSnapshotJson, bool ReceiptAvailable, string RecoveryKey, DateTimeOffset PostedAtUtc, string? SubtotalText = null, string? LineDiscountTotalText = null, string? InvoiceDiscountAmountText = null, string? InvoiceDiscountReason = null);
public sealed record PosRecoveryStatusResponse(string Status, string RecoveryKey, string Message, SaleCheckoutResponse? Sale);
public sealed record PosRecoveryResolveRequest([param: Required, StringLength(500)] string Reason);
public sealed record SaleSummaryResponse(Guid Id, long DocumentNumber, Guid StoreLocationId, Guid? CustomerId, SaleDocumentStatus Status, string TotalText, DateTimeOffset CreatedAtUtc, int LineCount);
public sealed record SaleDetailResponse(SaleCheckoutResponse Sale, string ReceiptSnapshotJson);
public sealed record SalesReturnResponse(Guid Id, long DocumentNumber, Guid OriginalSaleId, SaleReturnStatus Status, IReadOnlyList<Guid> InventoryMovementIds, IReadOnlyList<Guid> FinancialMovementIds, DateTimeOffset CreatedAtUtc);
public sealed record ProductSaleResolutionResponse(string Outcome, string NormalizedValue, IReadOnlyList<PharmaCore.Api.Modules.ProductsCatalog.DTOs.ProductIdentifierMatchResponse> Matches);
public sealed record PosProductSearchResponse(ProductCatalogReferenceResponse Product, ProductPackagingSnapshotResponse? ApprovedPackaging, IReadOnlyList<ProductSalePriceResponse> Prices, InventoryStockDetailResponse Stock);
public sealed record PosStoreOption(Guid Id, string Code, string NameAr);
public sealed record PosContextResponse(Guid? StoreLocationId, string StoreCode, string StoreNameAr, string Status, string Message, IReadOnlyList<PosStoreOption>? AvailableStores = null);
public sealed record ReturnEligibilityLineResponse(Guid SaleLineId, Guid ProductId, string ProductNameAr, string SoldQuantityText, string ReturnedQuantityText, string RemainingQuantityText, string UnitPriceText, string MaximumRefundText);
public sealed record ReturnEligibilityResponse(Guid SaleId, string TotalText, IReadOnlyList<ReturnEligibilityLineResponse> Lines);
