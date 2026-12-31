using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using PharmaCore.Api.Common.Time;
using PharmaCore.Api.Infrastructure.Database;
using PharmaCore.Api.Modules.SuppliersPurchases.Entities;
using PharmaCore.Api.Modules.SuppliersPurchases.Interfaces;

namespace PharmaCore.Api.Modules.SuppliersPurchases.Services;

/// <summary>Read-only supplier attribution for reporting. Never writes purchase facts.
/// R11 supplier/purchase reports live in the partial files beside this one and
/// share the metric-dictionary §11 definitions.</summary>
public sealed partial class PurchasesReportingReader(
    PharmaCoreDbContext db, IPharmacyCalendar? calendar = null, IClock? clock = null)
    : IPurchasesReportingReader, ISupplierPurchasesReportingReader
{
    private IPharmacyCalendar Calendar => calendar
        ?? new PharmacyCalendar(Options.Create(new PharmacyTimeOptions { TimeZoneId = "Africa/Cairo" }));

    private DateOnly TodayBusinessDate => Calendar.GetBusinessDate((clock ?? new SystemClock()).UtcNow);

    public async Task<PurchasesOwnerDashboardActivity> ReadOwnerDashboardActivityAsync(
        DateOnly from, DateOnly to, DateTimeOffset fromUtc, DateTimeOffset untilUtc, CancellationToken cancellationToken = default)
    {
        var posted = db.PurchaseDocuments.AsNoTracking()
            .Where(x => x.Status == PurchaseDocumentStatus.Posted && x.InvoiceDate >= from && x.InvoiceDate <= to);
        var postedSummary = await posted.GroupBy(_ => 1)
            .Select(g => new { Count = g.Count(), Value = g.Sum(x => x.GrandTotal) })
            .SingleOrDefaultAsync(cancellationToken);
        var receipts = await db.GoodsReceipts.AsNoTracking()
            .CountAsync(x => x.Status == GoodsReceiptStatus.Posted && x.PostedAtUtc >= fromUtc && x.PostedAtUtc < untilUtc, cancellationToken);
        var held = db.PurchaseDocuments.AsNoTracking().Where(x => x.Status == PurchaseDocumentStatus.Held);
        var heldSummary = await held.GroupBy(_ => 1)
            .Select(g => new { Count = g.Count(), Value = g.Sum(x => x.GrandTotal), Oldest = g.Min(x => x.HeldAtUtc ?? x.CreatedAtUtc) })
            .SingleOrDefaultAsync(cancellationToken);
        var failed = await db.PurchaseDocuments.AsNoTracking()
            .CountAsync(x => x.Status == PurchaseDocumentStatus.PostingFailed, cancellationToken);
        return new(postedSummary?.Count ?? 0, postedSummary?.Value ?? 0m, receipts,
            heldSummary?.Count ?? 0, heldSummary?.Value ?? 0m, heldSummary?.Oldest, failed);
    }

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
