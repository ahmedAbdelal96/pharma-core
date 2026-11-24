using PharmaCore.Api.Common.Pagination;
using PharmaCore.Api.Modules.SuppliersPurchases.Entities;

namespace PharmaCore.Api.Modules.SuppliersPurchases.DTOs;

public sealed record SupplierResponse(Guid Id, string Code, string NameAr, string? NameEn, string? Phone, string? Address, SupplierLifecycle Lifecycle, DateTimeOffset CreatedAtUtc, DateTimeOffset UpdatedAtUtc, uint ConcurrencyToken = 0, int AssociationCount = 0);
public sealed record SupplierAssociationResponse(Guid Id, Guid SupplierId, Guid CatalogProductId, string? SupplierProductCode, decimal? LastBuyPrice, string? Notes, bool IsActive, DateTimeOffset UpdatedAtUtc, uint ConcurrencyToken = 0);
public sealed record PurchaseLineResponse(Guid Id, int LineNumber, Guid CatalogProductId, Guid UnitDefinitionId, string QuantityText, string? BonusQuantityText, decimal UnitCost, decimal LineTotal, DateOnly? ExpiryDate, string? BatchReference, Guid? PackagingDefinitionId, int? PackagingVersionNumber, string? ReceivedQuantityText = null, string? OutstandingQuantityText = null, string? ReturnableQuantityText = null, string? PackagingSnapshotJson = null);
public sealed record PurchaseResponse(Guid Id, Guid SupplierId, Guid StoreLocationId, string InvoiceNumber, DateOnly InvoiceDate, PurchaseDocumentStatus Status, decimal Subtotal, decimal DiscountTotal, decimal ChargesTotal, decimal GrandTotal, string? Notes, IReadOnlyList<PurchaseLineResponse> Lines, DateTimeOffset CreatedAtUtc, DateTimeOffset UpdatedAtUtc, uint ConcurrencyToken = 0, int ReceiptCount = 0, int ReturnCount = 0, string? LastPostingError = null);
public sealed record ReceiptLineResponse(Guid Id, Guid PurchaseLineId, Guid StockIdentityId, Guid UnitDefinitionId, string QuantityText, Guid? InventoryMovementId, string? PostingError, string? ReturnableQuantityText = null);
public sealed record ReceiptResponse(Guid Id, Guid PurchaseDocumentId, string IdempotencyKey, GoodsReceiptStatus Status, string FinancialStatus, IReadOnlyList<ReceiptLineResponse> Lines, string? LastPostingError, DateTimeOffset CreatedAtUtc, DateTimeOffset? PostedAtUtc);
public sealed record ReturnLineResponse(Guid Id, Guid OriginalPurchaseLineId, Guid OriginalReceiptLineId, string QuantityText, Guid? InventoryMovementId, string? PostingError);
public sealed record PurchaseReturnResponse(Guid Id, Guid PurchaseDocumentId, string IdempotencyKey, PurchaseReturnStatus Status, string FinancialStatus, IReadOnlyList<ReturnLineResponse> Lines, string? LastPostingError, DateTimeOffset CreatedAtUtc, DateTimeOffset? PostedAtUtc);
