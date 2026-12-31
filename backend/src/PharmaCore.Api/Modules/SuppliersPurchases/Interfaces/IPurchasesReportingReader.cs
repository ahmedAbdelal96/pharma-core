namespace PharmaCore.Api.Modules.SuppliersPurchases.Interfaces;

/// <summary>
/// Supplier attribution for one stock identity, derived only from posted goods receipts.
/// SupplierCount &gt; 1 means the same identity was received from more than one supplier;
/// the named supplier is the most recent posted receipt, never an invented single source.
/// </summary>
public sealed record StockIdentitySupplier(
    Guid StockIdentityId, Guid SupplierId, string SupplierNameAr, string SupplierCode,
    int SupplierCount, DateTimeOffset? LastReceivedAtUtc);

/// <summary>Typed read contract owned by SuppliersPurchases for reporting orchestration.</summary>
/// <summary>
/// Owner-dashboard purchase facts. Posted value is each posted purchase invoice's
/// GrandTotal once, dated by the supplier invoice date; held invoices are current
/// parked documents with no stock/payable effect and are never in posted value.
/// </summary>
public sealed record PurchasesOwnerDashboardActivity(
    int PostedInvoiceCount, decimal PostedInvoiceValue, int PostedReceiptCount,
    int HeldCount, decimal HeldValue, DateTimeOffset? OldestHeldAtUtc, int PostingFailedCount);

public interface IPurchasesReportingReader
{
    Task<PurchasesOwnerDashboardActivity> ReadOwnerDashboardActivityAsync(DateOnly from, DateOnly to, DateTimeOffset fromUtc, DateTimeOffset untilUtc, CancellationToken cancellationToken = default);
    Task<IReadOnlyDictionary<Guid, StockIdentitySupplier>> ReadSuppliersByStockIdentityAsync(
        IReadOnlyCollection<Guid> stockIdentityIds, CancellationToken cancellationToken = default);
}
