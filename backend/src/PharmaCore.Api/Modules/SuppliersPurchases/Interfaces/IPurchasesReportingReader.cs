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
public interface IPurchasesReportingReader
{
    Task<IReadOnlyDictionary<Guid, StockIdentitySupplier>> ReadSuppliersByStockIdentityAsync(
        IReadOnlyCollection<Guid> stockIdentityIds, CancellationToken cancellationToken = default);
}
