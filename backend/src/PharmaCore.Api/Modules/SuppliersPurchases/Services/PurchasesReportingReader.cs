using Microsoft.EntityFrameworkCore;
using PharmaCore.Api.Infrastructure.Database;
using PharmaCore.Api.Modules.SuppliersPurchases.Entities;
using PharmaCore.Api.Modules.SuppliersPurchases.Interfaces;

namespace PharmaCore.Api.Modules.SuppliersPurchases.Services;

/// <summary>Read-only supplier attribution for reporting. Never writes purchase facts.</summary>
public sealed class PurchasesReportingReader(PharmaCoreDbContext db) : IPurchasesReportingReader
{
    public async Task<IReadOnlyDictionary<Guid, StockIdentitySupplier>> ReadSuppliersByStockIdentityAsync(
        IReadOnlyCollection<Guid> stockIdentityIds, CancellationToken cancellationToken = default)
    {
        if (stockIdentityIds.Count == 0) return new Dictionary<Guid, StockIdentitySupplier>();
        var ids = stockIdentityIds.Distinct().ToArray();
        var rows = await (from line in db.GoodsReceiptLines.AsNoTracking()
                          join receipt in db.GoodsReceipts.AsNoTracking() on line.GoodsReceiptId equals receipt.Id
                          join document in db.PurchaseDocuments.AsNoTracking() on receipt.PurchaseDocumentId equals document.Id
                          join supplier in db.Suppliers.AsNoTracking() on document.SupplierId equals supplier.Id
                          where ids.Contains(line.StockIdentityId) && receipt.Status == GoodsReceiptStatus.Posted
                          select new
                          {
                              line.StockIdentityId,
                              SupplierId = supplier.Id,
                              supplier.NameAr,
                              supplier.Code,
                              receipt.PostedAtUtc,
                              ReceiptId = receipt.Id
                          }).ToListAsync(cancellationToken);
        return rows.GroupBy(row => row.StockIdentityId).ToDictionary(
            group => group.Key,
            group =>
            {
                var latest = group.OrderByDescending(row => row.PostedAtUtc ?? DateTimeOffset.MinValue)
                    .ThenByDescending(row => row.ReceiptId).First();
                return new StockIdentitySupplier(group.Key, latest.SupplierId, latest.NameAr, latest.Code,
                    group.Select(row => row.SupplierId).Distinct().Count(), latest.PostedAtUtc);
            });
    }
}
