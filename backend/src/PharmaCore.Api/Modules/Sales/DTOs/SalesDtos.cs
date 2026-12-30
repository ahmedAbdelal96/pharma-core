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

/// <summary>خدمة إضافية على فاتورة البيع مثل حقنة: وصف حر ومبلغ موجب بدقة القرش.</summary>
public sealed class AdditionalChargeRequest
{
    [Required, StringLength(200)] public string Description { get; set; } = string.Empty;
    [Required, StringLength(40)] public string AmountText { get; set; } = string.Empty;
}

public sealed record AdditionalChargeResponse(string Description, string AmountText);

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
    [MaxLength(20)] public List<AdditionalChargeRequest> AdditionalCharges { get; set; } = [];
    /// <summary>عند إكمال فاتورة معلّقة من شاشة البيع مباشرة؛ الإكمال ذري مع ترحيل البيع.</summary>
    public Guid? HeldSaleId { get; set; }
}

public sealed class ReturnLineRequest
{
    /// <summary>سطر الفاتورة الأصلية؛ يُترك فارغًا فقط في مرتجع بدون فاتورة مع ProductId.</summary>
    public Guid? OriginalSaleLineId { get; set; }
    /// <summary>صنف المرتجع بدون فاتورة (معروف أنه من الصيدلية).</summary>
    public Guid? ProductId { get; set; }
    /// <summary>وحدة الإرجاع؛ يمكن أن تكون أصغر من وحدة البيع (شريط من علبة) وتُحوّل تلقائيًا.</summary>
    public Guid? UnitDefinitionId { get; set; }
    public Guid? StockIdentityId { get; set; }
    /// <summary>تاريخ الصلاحية اللي على العلبة في مرتجع بدون فاتورة؛ اختياري لو الصنف مش بيتلاحق بالصلاحية أو الموضع معروف.</summary>
    public DateOnly? ExpiryDate { get; set; }
    [StringLength(120)] public string? BatchReference { get; set; }
    [Required, StringLength(120)] public string QuantityText { get; set; } = string.Empty;
    public ReturnDisposition Disposition { get; set; } = ReturnDisposition.Quarantine;
    /// <summary>اختياري: عند تركه يحسب النظام قيمة الرد من صافي المدفوع فعليًا بعد الخصم.</summary>
    [StringLength(40)] public string? RefundAmountText { get; set; }
    public bool NoRefund { get; set; }
}

public sealed class CreateSalesReturnRequest
{
    /// <summary>فارغ يعني مرتجع بدون فاتورة لصنف معروف أنه خرج من الصيدلية.</summary>
    public Guid? OriginalSaleId { get; set; }
    public Guid? CustomerId { get; set; }
    public Guid? StoreLocationId { get; set; }
    [Required, StringLength(500)] public string IdempotencyKey { get; set; } = string.Empty;
    [Required, StringLength(500)] public string Reason { get; set; } = string.Empty;
    [Required, MinLength(1)] public List<ReturnLineRequest> Lines { get; set; } = [];
    public SaleTenderMethod? RefundMethod { get; set; }
    public Guid? RefundAccountId { get; set; }
}

public sealed class PrintAttemptRequest { [Required, StringLength(40)] public string Outcome { get; set; } = string.Empty; [StringLength(200)] public string? ClientReference { get; set; } }
public sealed class QuerySalesRequest { public int Page { get; set; } = 1; public int PageSize { get; set; } = 25; public Guid? StoreLocationId { get; set; } public string? Search { get; set; } public PageRequest ToPageRequest() => new(Page, PageSize); }
public sealed class QueryPosProductsRequest { public int Page { get; set; } = 1; public int PageSize { get; set; } = 20; public string? Search { get; set; } public Guid? ProductId { get; set; } public Guid StoreLocationId { get; set; } public PageRequest ToPageRequest() => new(Page, Math.Min(PageSize, 50)); }

public sealed record SaleLineStockAllocationResponse(Guid Id, Guid StockIdentityId, Guid? InventoryMovementId, string QuantityText, string? ExpiryDateText, string? BatchReference, string? CostAmountText);
public sealed record SaleLineResponse(Guid Id, int LineNumber, Guid ProductId, string ProductNameAr, Guid UnitDefinitionId, string UnitNameAr, Guid StockIdentityId, string QuantityText, string ExactQuantityNumerator, string ExactQuantityDenominator, string UnitPriceText, string LineTotalText, Guid PackagingDefinitionId, int PackagingVersionNumber, Guid? InventoryMovementId, string? OriginalUnitPriceText = null, string? GrossAmountText = null, string? LineDiscountAmountText = null, string? InvoiceDiscountAmountText = null, string? DiscountReason = null, bool IsPriceOverride = false, string? PriceOverrideReason = null, string? CostAmountText = null, string? ProfitAmountText = null, IReadOnlyList<SaleLineStockAllocationResponse>? StockAllocations = null);
public sealed record SaleCheckoutResponse(Guid Id, long DocumentNumber, Guid StoreLocationId, Guid? CustomerId, SaleDocumentStatus Status, string TotalText, string Currency, IReadOnlyList<SaleLineResponse> Lines, IReadOnlyList<SaleSettlementAllocation> Allocations, IReadOnlyList<Guid> FinancialMovementIds, Guid? ReceivableId, string InventoryStatus, string FinancialStatus, string ChangeText, string ReceiptSnapshotJson, bool ReceiptAvailable, string RecoveryKey, DateTimeOffset PostedAtUtc, string? SubtotalText = null, string? LineDiscountTotalText = null, string? InvoiceDiscountAmountText = null, string? InvoiceDiscountReason = null, IReadOnlyList<AdditionalChargeResponse>? AdditionalCharges = null, string? AdditionalChargeTotalText = null, bool? PrintSalesInvoices = null, string? CostTotalText = null, string? ProfitTotalText = null, Guid? HeldSaleId = null);
public sealed record PosRecoveryStatusResponse(string Status, string RecoveryKey, string Message, SaleCheckoutResponse? Sale);
public sealed record PosRecoveryResolveRequest([param: Required, StringLength(500)] string Reason);
public sealed record SaleSummaryResponse(Guid Id, long DocumentNumber, Guid StoreLocationId, Guid? CustomerId, SaleDocumentStatus Status, string TotalText, DateTimeOffset CreatedAtUtc, int LineCount);
public sealed record SaleDetailResponse(SaleCheckoutResponse Sale, string ReceiptSnapshotJson);
public sealed record SalesReturnLineResponse(Guid Id, Guid? OriginalSaleLineId, Guid? ProductId, Guid? UnitDefinitionId, Guid? StockIdentityId, string QuantityText, ReturnDisposition Disposition, string? RefundAmountText, string? RefundUnitPriceText, bool NoRefund, Guid? InventoryMovementId);
public sealed record SalesReturnResponse(Guid Id, long DocumentNumber, Guid? OriginalSaleId, SaleReturnStatus Status, IReadOnlyList<Guid> InventoryMovementIds, IReadOnlyList<Guid> FinancialMovementIds, DateTimeOffset CreatedAtUtc, Guid? CustomerId = null, Guid? StoreLocationId = null, string? RefundMethod = null, string? TotalRefundAmountText = null, IReadOnlyList<SalesReturnLineResponse>? Lines = null);
public sealed record ProductSaleResolutionResponse(string Outcome, string NormalizedValue, IReadOnlyList<PharmaCore.Api.Modules.ProductsCatalog.DTOs.ProductIdentifierMatchResponse> Matches);
public sealed record PosProductSearchResponse(ProductCatalogReferenceResponse Product, ProductPackagingSnapshotResponse? ApprovedPackaging, IReadOnlyList<ProductSalePriceResponse> Prices, InventoryStockDetailResponse Stock);
public sealed record PosAlternativeUnitResponse(Guid UnitDefinitionId, string UnitNameAr, Guid PriceId, string PriceText, string SellableQuantityText, DateOnly? NearestExpiryDate);
public sealed record PosAlternativeItemResponse(PosProductSearchResponse Product, string MatchSummaryAr, IReadOnlyList<string> DifferencesAr, IReadOnlyList<PosAlternativeUnitResponse> SellableUnits, DateOnly? NearestExpiryDate);
public sealed record PosAlternativesResponse(Guid SourceProductId, string SourceProductNameAr, string Status, string MessageAr, string? DocumentedMatchAr, IReadOnlyList<PosAlternativeItemResponse> Items);
public sealed record PosStoreOption(Guid Id, string Code, string NameAr);
public sealed record PosContextResponse(Guid? StoreLocationId, string StoreCode, string StoreNameAr, string Status, string Message, IReadOnlyList<PosStoreOption>? AvailableStores = null);
public sealed record ReturnUnitOptionResponse(Guid UnitDefinitionId, string UnitNameAr, string UnitsPerReferenceUnit, bool IsSoldUnit);
public sealed record ReturnEligibilityLineResponse(Guid SaleLineId, Guid ProductId, string ProductNameAr, string SoldQuantityText, string ReturnedQuantityText, string RemainingQuantityText, string UnitPriceText, string MaximumRefundText, Guid UnitDefinitionId = default, string UnitNameAr = "", string NetLineTotalText = "", IReadOnlyList<ReturnUnitOptionResponse>? AvailableUnits = null);
public sealed record ReturnEligibilityResponse(Guid SaleId, string TotalText, IReadOnlyList<ReturnEligibilityLineResponse> Lines, long DocumentNumber = 0, Guid? CustomerId = null, DateTimeOffset? CreatedAtUtc = null, Guid? ActorUserId = null, bool IsMine = true);
public sealed record ReturnSearchSaleResponse(Guid SaleId, long DocumentNumber, DateTimeOffset CreatedAtUtc, Guid? CustomerId, Guid StoreLocationId, string TotalText, Guid? ActorUserId, bool IsMine, IReadOnlyList<ReturnEligibilityLineResponse> Lines);
public sealed class QueryReturnSearchRequest { public int Page { get; set; } = 1; public int PageSize { get; set; } = 25; public string? Search { get; set; } public Guid? StoreLocationId { get; set; } public PageRequest ToPageRequest() => new(Page, Math.Min(PageSize, 50)); }
public sealed record SalesReturnSummaryResponse(Guid Id, long DocumentNumber, Guid? OriginalSaleId, Guid? CustomerId, Guid? StoreLocationId, SaleReturnStatus Status, string TotalRefundAmountText, string? RefundMethod, Guid? ActorUserId, DateTimeOffset CreatedAtUtc, int LineCount);
public sealed class QuerySalesReturnsRequest { public int Page { get; set; } = 1; public int PageSize { get; set; } = 25; public Guid? StoreLocationId { get; set; } public PageRequest ToPageRequest() => new(Page, PageSize); }

// ---- فواتير البيع المعلّقة: بلا أثر مخزون أو حساب حتى الإكمال ----
public sealed class HeldSaleLineRequest
{
    [Required] public Guid ProductId { get; set; }
    [Required] public Guid UnitDefinitionId { get; set; }
    [Required, StringLength(120)] public string QuantityText { get; set; } = string.Empty;
    public Guid? StockIdentityId { get; set; }
    public Guid? PriceId { get; set; }
    [StringLength(200)] public string? ProductNameAr { get; set; }
    [StringLength(120)] public string? UnitNameAr { get; set; }
    [StringLength(40)] public string? UnitPriceText { get; set; }
    public SalesDiscountKind? DiscountKind { get; set; }
    [StringLength(40)] public string? DiscountValueText { get; set; }
    [StringLength(500)] public string? DiscountReason { get; set; }
    [StringLength(40)] public string? PriceOverrideText { get; set; }
    [StringLength(500)] public string? PriceOverrideReason { get; set; }
}

public sealed class HeldSaleRequest
{
    [Required] public Guid StoreLocationId { get; set; }
    public Guid? CustomerId { get; set; }
    [StringLength(40)] public string? PaymentMethod { get; set; }
    [StringLength(500)] public string? Notes { get; set; }
    [StringLength(500)] public string? IdempotencyKey { get; set; }
    public SalesDiscountKind? InvoiceDiscountKind { get; set; }
    [StringLength(40)] public string? InvoiceDiscountValueText { get; set; }
    [StringLength(500)] public string? InvoiceDiscountReason { get; set; }
    [MaxLength(20)] public List<AdditionalChargeRequest> AdditionalCharges { get; set; } = [];
    /// <summary>طريقة/حساب الدفع المختار عند التعليق. يُحفظ التقسيم كاملًا
    /// (الطريقة والمبلغ الدقيق والحساب الرقمي المختار ومرجع العملية) في
    /// payment_allocations_json، وpaymentMethod هي أول طريقة للملخص.</summary>
    public List<SaleSettlementAllocation> Allocations { get; set; } = [];
    [Required, MinLength(1), MaxLength(100)] public List<HeldSaleLineRequest> Lines { get; set; } = [];
}

public sealed class CompleteHeldSaleRequest
{
    [StringLength(500)] public string? IdempotencyKey { get; set; }
    public Guid? CustomerId { get; set; }
    [StringLength(500)] public string? Notes { get; set; }
    [StringLength(40)] public string? CashReceivedText { get; set; }
    public List<SaleSettlementAllocation> Allocations { get; set; } = [];
}

public sealed class QueryHeldSalesRequest { public int Page { get; set; } = 1; public int PageSize { get; set; } = 25; public Guid? StoreLocationId { get; set; } public HeldSaleStatus? Status { get; set; } public PageRequest ToPageRequest() => new(Page, PageSize); }
public sealed record HeldSaleLineResponse(Guid Id, int LineNumber, Guid ProductId, string ProductNameAr, Guid UnitDefinitionId, string UnitNameAr, Guid? StockIdentityId, Guid? PriceId, string QuantityText, string? UnitPriceText, SalesDiscountKind? DiscountKind, string? DiscountValueText, string? DiscountReason, string? PriceOverrideReason);
public sealed record HeldSaleResponse(Guid Id, Guid StoreLocationId, Guid? CustomerId, HeldSaleStatus Status, string PaymentMethod, string? Notes, SalesDiscountKind? InvoiceDiscountKind, string? InvoiceDiscountValueText, string? InvoiceDiscountReason, IReadOnlyList<AdditionalChargeResponse> AdditionalCharges, string AdditionalChargeTotalText, string? EstimatedTotalText, IReadOnlyList<HeldSaleLineResponse> Lines, Guid CreatedByUserId, Guid UpdatedByUserId, Guid? CompletedSaleDocumentId, DateTimeOffset CreatedAtUtc, DateTimeOffset UpdatedAtUtc, DateTimeOffset? CompletedAtUtc, DateTimeOffset? CancelledAtUtc, IReadOnlyList<SaleSettlementAllocation>? Allocations = null, string? CustomerNameAr = null, string? CreatedByNameAr = null);
public sealed record HeldSaleSummaryResponse(Guid Id, Guid StoreLocationId, Guid? CustomerId, HeldSaleStatus Status, string PaymentMethod, int LineCount, string? EstimatedTotalText, Guid CreatedByUserId, DateTimeOffset CreatedAtUtc, DateTimeOffset UpdatedAtUtc, Guid? CompletedSaleDocumentId, string? CustomerNameAr = null, string? CreatedByNameAr = null, string? FirstProductNameAr = null, IReadOnlyList<string>? ItemNames = null);
