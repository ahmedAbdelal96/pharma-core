using System.Globalization;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using PharmaCore.Api.Common.Auditing;
using PharmaCore.Api.Common.Exceptions;
using PharmaCore.Api.Common.Pagination;
using PharmaCore.Api.Common.Time;
using PharmaCore.Api.Infrastructure.Database;
using PharmaCore.Api.Modules.CashFinancial.DTOs;
using PharmaCore.Api.Modules.CashFinancial.Entities;
using PharmaCore.Api.Modules.CashFinancial.Interfaces;
using PharmaCore.Api.Modules.Customers.Entities;
using PharmaCore.Api.Modules.Identity.Interfaces;
using PharmaCore.Api.Modules.LegacyImport.Entities;
using PharmaCore.Api.Modules.Sales.Entities;
using PharmaCore.Api.Modules.SuppliersPurchases.Entities;

namespace PharmaCore.Api.Modules.CashFinancial.Services;

public sealed class LegacyFinancialArchive(PharmaCoreDbContext db, ICurrentUserContext user, IAuditService audit, IClock clock) : ILegacyFinancialArchive
{
    private static readonly HashSet<string> Tables = new(StringComparer.OrdinalIgnoreCase)
    { "Gedo_Financial", "Gedo_customers", "Gedo_Vendors", "Account_Tree", "Cash_depots", "Co_bank", "Tuning_accounts_reason" };

    public async Task<LegacyFinancialImportResult> ImportAsync(string lineage, IReadOnlyList<LegacyBusinessObservation> rows, bool apply, CancellationToken ct = default)
    {
        var source = rows.Where(x => Tables.Contains(x.SourceTable)).ToList();
        var existing = await db.LegacyFinancialEvidence.Where(x => x.SourceLineageId == lineage).ToListAsync(ct);
        var currentByKey = existing.Where(x => x.IsCurrentSnapshot).ToDictionary(Key, StringComparer.Ordinal);
        var customerIds = source.Where(x => x.SourceTable == "Gedo_customers").Select(x => Read(x.RawDataJson, "customer_id")).Where(x => x != null).Distinct().ToArray();
        var supplierIds = source.Where(x => x.SourceTable == "Gedo_Vendors").Select(x => Read(x.RawDataJson, "vendor_id")).Where(x => x != null).Distinct().ToArray();
        var customerRows = await db.Customers.AsNoTracking().Where(x => x.LegacySourceSystem == lineage && x.LegacySourceTable == "Customer" && x.LegacySourceId != null && customerIds.Contains(x.LegacySourceId))
            .Select(x => new { x.LegacySourceId, x.Id, x.NameAr }).ToListAsync(ct);
        var supplierRows = await db.Suppliers.AsNoTracking().Where(x => x.LegacySourceSystem == lineage && x.LegacySourceTable == "Vendor" && x.LegacySourceId != null && supplierIds.Contains(x.LegacySourceId))
            .Select(x => new { x.LegacySourceId, x.Id, x.NameAr }).ToListAsync(ct);
        var customerMap = customerRows.ToDictionary(x => x.LegacySourceId!, x => (x.Id, x.NameAr), StringComparer.Ordinal);
        var supplierMap = supplierRows.ToDictionary(x => x.LegacySourceId!, x => (x.Id, x.NameAr), StringComparer.Ordinal);
        var employees = rows.Where(x => x.SourceTable == "Employee").Select(x => new { Id = Read(x.RawDataJson, "emp_id"), Name = Read(x.RawDataJson, "emp_name_ar") })
            .Where(x => x.Id != null).ToDictionary(x => x.Id!, x => x.Name, StringComparer.Ordinal);
        var planned = new List<LegacyFinancialEvidence>(source.Count);
        var created = 0;
        var unchanged = 0;
        var now = clock.UtcNow;
        foreach (var row in source)
        {
            var key = $"{row.SourceTable}:{row.SourceRecordId}";
            if (currentByKey.TryGetValue(key, out var same) && same.SourceFingerprint == row.RowFingerprint)
            { planned.Add(same); unchanged++; continue; }
            currentByKey.TryGetValue(key, out var previous);
            var customerSourceId = row.SourceTable == "Gedo_customers" ? Read(row.RawDataJson, "customer_id") : null;
            var supplierSourceId = row.SourceTable == "Gedo_Vendors" ? Read(row.RawDataJson, "vendor_id") : null;
            var actorId = row.SourceTable == "Gedo_Financial" ? Read(row.RawDataJson, "gf_actual_cashier") : null;
            var dateText = Read(row.RawDataJson, "insert_date");
            var entity = new LegacyFinancialEvidence
            {
                Id = Guid.NewGuid(), SourceLineageId = lineage, SourceTable = row.SourceTable, SourceRecordId = row.SourceRecordId,
                SourceFingerprint = row.RowFingerprint, EvidenceKind = Kind(row.SourceTable), ClassificationStatus = Classification(row),
                SourceInsertedAtText = dateText, SourceDate = DateOnly.TryParse(dateText, CultureInfo.InvariantCulture, out var date) ? date : null,
                AmountText = Amount(row), CustomerId = customerSourceId != null && customerMap.TryGetValue(customerSourceId, out var c) ? c.Id : null,
                SupplierId = supplierSourceId != null && supplierMap.TryGetValue(supplierSourceId, out var s) ? s.Id : null,
                ActorSourceId = actorId, ActorNameAr = actorId != null && employees.TryGetValue(actorId, out var actor) ? actor : null,
                SafeFieldsJson = SafeFields(row), RawEvidenceJson = row.RawDataJson, IsCurrentSnapshot = true,
                ReviewStatus = previous?.ReviewStatus ?? "NeedsReview", ReviewNote = previous?.ReviewNote,
                ReviewedByUserId = previous?.ReviewedByUserId, ReviewedAtUtc = previous?.ReviewedAtUtc, ImportedAtUtc = now
            };
            planned.Add(entity);
            created++;
            if (apply) { if (previous != null) previous.IsCurrentSnapshot = false; db.LegacyFinancialEvidence.Add(entity); }
        }

        var targetDocuments = await ReadTargetDocumentsAsync(lineage, ct);
        var evidenceByKey = planned.ToDictionary(Key, StringComparer.Ordinal);
        var links = BuildLinks(rows, evidenceByKey, targetDocuments, customerMap, supplierMap);
        if (apply)
        {
            var ids = planned.Select(x => x.Id).ToArray();
            var existingKeys = await db.LegacyFinancialEvidenceLinks.AsNoTracking().Where(x => ids.Contains(x.FinancialEvidenceId))
                .Select(x => new { x.FinancialEvidenceId, x.RelationshipKind, x.RelatedSourceTable, x.RelatedSourceRecordId, x.ReferenceField }).ToListAsync(ct);
            var keys = existingKeys.Select(x => LinkKey(x.FinancialEvidenceId, x.RelationshipKind, x.RelatedSourceTable, x.RelatedSourceRecordId, x.ReferenceField)).ToHashSet(StringComparer.Ordinal);
            db.LegacyFinancialEvidenceLinks.AddRange(links.Where(x => !keys.Contains(LinkKey(x.FinancialEvidenceId, x.RelationshipKind, x.RelatedSourceTable, x.RelatedSourceRecordId, x.ReferenceField))));
            await db.SaveChangesAsync(ct);
            audit.Record(new AuditEventData("LEGACY_FINANCIAL_EVIDENCE_IMPORTED", "cash-financial", "legacy_finance_import", "SUCCESS",
                ResourceType: "legacy_import", Reason: "Historical evidence only; no legacy account effects or opening balances posted",
                After: AuditEvidence.Fields(("sourceRows", source.Count), ("newVersions", created), ("relationships", links.Count))));
        }

        var financeLinks = links.Where(x => x.RelationshipKind is "DocumentReference" or "PartyHistoryReference" or "SalesLineReference")
            .GroupBy(x => x.FinancialEvidenceId);
        var compare = CompareAmounts(rows);
        return new LegacyFinancialImportResult(source.Count, created, unchanged,
            source.Count(x => x.SourceTable == "Gedo_Financial"),
            source.Count(x => x.SourceTable is "Gedo_customers" or "Gedo_Vendors"),
            source.Count(x => x.SourceTable == "Account_Tree"), source.Count(x => x.SourceTable == "Cash_depots"),
            source.Count(x => x.SourceTable == "Co_bank"), source.Count(x => x.SourceTable == "Tuning_accounts_reason"),
            links.Count, links.Count(x => x.ResolutionStatus == "Matched"), links.Count(x => x.ResolutionStatus == "Unmatched"),
            financeLinks.Count(g => g.Select(x => x.RelationshipKind + ":" + x.RelatedSourceTable).Distinct(StringComparer.Ordinal).Count() > 1),
            planned.Count(x => x.ReviewStatus == "NeedsReview"), compare, []);
    }

    public async Task<PagedResult<LegacyFinancialEvidenceResponse>> QueryAsync(QueryLegacyFinancialEvidenceRequest request, CancellationToken ct = default)
    {
        Require("cash.balances.view");
        var page = request.ToPageRequest();
        var query = db.LegacyFinancialEvidence.AsNoTracking().Where(x => x.IsCurrentSnapshot);
        if (!string.IsNullOrWhiteSpace(request.SourceTable)) query = query.Where(x => x.SourceTable == request.SourceTable.Trim());
        if (!string.IsNullOrWhiteSpace(request.EvidenceKind)) query = query.Where(x => x.EvidenceKind == request.EvidenceKind.Trim());
        if (request.CustomerId.HasValue) query = query.Where(x => x.CustomerId == request.CustomerId);
        if (request.SupplierId.HasValue) query = query.Where(x => x.SupplierId == request.SupplierId);
        if (request.FromDate.HasValue) query = query.Where(x => x.SourceDate >= request.FromDate);
        if (request.ToDate.HasValue) query = query.Where(x => x.SourceDate <= request.ToDate);
        if (!string.IsNullOrWhiteSpace(request.Search))
        {
            var term = request.Search.Trim();
            query = query.Where(x => EF.Functions.ILike(x.SourceRecordId, $"%{term}%") || EF.Functions.ILike(x.SourceTable, $"%{term}%")
                || (x.AmountText != null && EF.Functions.ILike(x.AmountText, $"%{term}%"))
                || db.LegacyFinancialEvidenceLinks.Any(link => link.FinancialEvidenceId == x.Id && EF.Functions.ILike(link.RelatedSourceRecordId, $"%{term}%")));
        }
        var total = await query.CountAsync(ct);
        var rows = await query.OrderByDescending(x => x.SourceDate).ThenBy(x => x.SourceTable).ThenBy(x => x.SourceRecordId)
            .Skip(page.Skip).Take(page.PageSize).Select(x => new { Evidence = x, LinkCount = x.Links.Count }).ToListAsync(ct);
        var customerIds = rows.Where(x => x.Evidence.CustomerId.HasValue).Select(x => x.Evidence.CustomerId!.Value).Distinct().ToArray();
        var supplierIds = rows.Where(x => x.Evidence.SupplierId.HasValue).Select(x => x.Evidence.SupplierId!.Value).Distinct().ToArray();
        var customers = await db.Customers.AsNoTracking().Where(x => customerIds.Contains(x.Id)).ToDictionaryAsync(x => x.Id, x => x.NameAr, ct);
        var suppliers = await db.Suppliers.AsNoTracking().Where(x => supplierIds.Contains(x.Id)).ToDictionaryAsync(x => x.Id, x => x.NameAr, ct);
        var items = rows.Select(r => new LegacyFinancialEvidenceResponse(r.Evidence.Id, r.Evidence.SourceTable, r.Evidence.SourceRecordId,
            r.Evidence.EvidenceKind, r.Evidence.ClassificationStatus, r.Evidence.ReviewStatus, r.Evidence.SourceInsertedAtText, r.Evidence.AmountText,
            r.Evidence.CustomerId, r.Evidence.CustomerId is Guid customerId ? customers.GetValueOrDefault(customerId) : null,
            r.Evidence.SupplierId, r.Evidence.SupplierId is Guid supplierId ? suppliers.GetValueOrDefault(supplierId) : null,
            r.Evidence.ActorNameAr, r.LinkCount, r.Evidence.ReviewNote)).ToList();
        return new PagedResult<LegacyFinancialEvidenceResponse>(items, page.Page, page.PageSize, total);
    }

    public async Task<LegacyFinancialEvidenceDetailResponse> GetAsync(Guid id, CancellationToken ct = default)
    {
        Require("cash.balances.view");
        var row = await db.LegacyFinancialEvidence.AsNoTracking().Include(x => x.Links).SingleOrDefaultAsync(x => x.Id == id && x.IsCurrentSnapshot, ct)
            ?? throw new ApplicationNotFoundException("السجل المالي التاريخي غير موجود.");
        var customer = row.CustomerId.HasValue ? await db.Customers.AsNoTracking().Where(x => x.Id == row.CustomerId).Select(x => x.NameAr).FirstOrDefaultAsync(ct) : null;
        var supplier = row.SupplierId.HasValue ? await db.Suppliers.AsNoTracking().Where(x => x.Id == row.SupplierId).Select(x => x.NameAr).FirstOrDefaultAsync(ct) : null;
        var fields = JsonSerializer.Deserialize<Dictionary<string, string?>>(row.SafeFieldsJson) ?? [];
        var links = row.Links.OrderBy(x => x.RelatedSourceTable).ThenBy(x => x.RelatedSourceRecordId)
            .Select(x => new LegacyFinancialEvidenceLinkResponse(x.RelationshipKind, x.RelatedSourceTable, x.RelatedSourceRecordId, x.TargetDocumentId, x.TargetLineId, x.ResolutionStatus, x.ReferenceField)).ToList();
        return new(row.Id, row.SourceTable, row.SourceRecordId, row.EvidenceKind, row.ClassificationStatus, row.ReviewStatus,
            row.SourceInsertedAtText, row.AmountText, row.CustomerId, customer, row.SupplierId, supplier, row.ActorNameAr, fields, links, row.ReviewNote, row.ImportedAtUtc);
    }

    public async Task<LegacyFinancialReconciliationResponse> ReconcileAsync(Guid runId, CancellationToken ct = default)
    {
        Require("cash.reconcile");
        var snapshot = await db.LegacyImportSourceSnapshots.AsNoTracking().Include(x => x.Run).SingleOrDefaultAsync(x => x.RunId == runId, ct)
            ?? throw new ApplicationNotFoundException("عملية فحص النسخة غير موجودة.");
        if (snapshot.Run.Status != LegacyImportRunStatus.Completed || !snapshot.IsReadOnlyVerified) throw new ApplicationConflictException("دليل النسخة غير مكتمل أو غير مؤكد للقراءة فقط.");
        var source = await db.LegacyBusinessObservations.AsNoTracking().Where(x => x.SourceSnapshotId == snapshot.Id).ToListAsync(ct);
        var result = await ImportAsync(snapshot.SourceLineageId, source, false, ct);
        var tables = source.Where(x => Tables.Contains(x.SourceTable)).GroupBy(x => x.SourceTable).OrderBy(x => x.Key, StringComparer.Ordinal)
            .Select(x => new LegacyFinancialTableCount(x.Key, x.Count())).ToList();
        var pending = await db.LegacyFinancialEvidence.AsNoTracking().CountAsync(x => x.SourceLineageId == snapshot.SourceLineageId && x.IsCurrentSnapshot && x.ReviewStatus == "NeedsReview", ct);
        var posted = await db.AccountMovements.AsNoTracking().CountAsync(x => x.SourceModule == "LegacyImport", ct);
        return new(runId, snapshot.BackupFileName, snapshot.BackupFingerprint, tables, result.ArchivedRows,
            result.FinancialTransactions, result.PartyHistoryRows, result.AccountDefinitions, result.CashLocationDefinitions,
            result.BankDefinitions, result.AdjustmentReasons, result.RelationshipOccurrences, result.MatchedRelationships,
            result.UnmatchedRelationships, result.ReusedFinancialIds, posted, pending, result.AmountComparisonCounts,
            "الحركات والأرصدة المصدرية محفوظة كدليل تاريخي فقط. لا توجد أرصدة قديمة مرحلة؛ لا يضاف رصيد بداية إلا بعد مراجعته واعتماد أساسه.");
    }

    public async Task<LegacyFinancialEvidenceDetailResponse> ReviewDeferredAsync(Guid id, ReviewLegacyFinancialEvidenceRequest request, CancellationToken ct = default)
    {
        Require("cash.reconcile");
        var note = string.IsNullOrWhiteSpace(request.ReviewNote) ? null : request.ReviewNote.Trim();
        if (note == null || note.Length < 8 || note.Length > 500) throw new ApplicationValidationException(new Dictionary<string, string[]> { ["reviewNote"] = ["سبب المراجعة مطلوب من 8 إلى 500 حرف."] });
        var row = await db.LegacyFinancialEvidence.SingleOrDefaultAsync(x => x.Id == id && x.IsCurrentSnapshot, ct)
            ?? throw new ApplicationNotFoundException("السجل المالي التاريخي غير موجود.");
        row.ReviewStatus = "ReviewedDeferred"; row.ReviewNote = note; row.ReviewedByUserId = user.UserId; row.ReviewedAtUtc = clock.UtcNow;
        audit.Record(new AuditEventData("LEGACY_FINANCIAL_EVIDENCE_DEFERRED", "cash-financial", "legacy_financial_review", "SUCCESS",
            ResourceType: "legacy_financial_evidence", ResourceId: row.Id.ToString(), Reason: note,
            After: AuditEvidence.Fields(("sourceTable", row.SourceTable), ("sourceRecordId", row.SourceRecordId), ("classificationStatus", row.ClassificationStatus))));
        await db.SaveChangesAsync(ct);
        return await GetAsync(id, ct);
    }

    private async Task<Dictionary<string, Guid>> ReadTargetDocumentsAsync(string lineage, CancellationToken ct)
    {
        var sales = await db.LegacySalesEvidence.AsNoTracking().Where(x => x.SourceLineageId == lineage).Select(x => new { Key = x.SourceTable + ":" + x.SourceRecordId, x.Id }).ToListAsync(ct);
        var purchase = await db.LegacyPurchaseEvidence.AsNoTracking().Where(x => x.SourceLineageId == lineage).Select(x => new { Key = x.SourceTable + ":" + x.SourceRecordId, x.Id }).ToListAsync(ct);
        var saleLines = await db.LegacySalesLineEvidence.AsNoTracking().Where(x => x.SourceTable == "Sales_details").Select(x => new { Key = x.SourceTable + ":" + x.SourceRecordId, x.Id }).ToListAsync(ct);
        sales.AddRange(db.LegacySalesEvidence.Local.Where(x => x.SourceLineageId == lineage).Select(x => new { Key = x.SourceTable + ":" + x.SourceRecordId, x.Id }));
        purchase.AddRange(db.LegacyPurchaseEvidence.Local.Where(x => x.SourceLineageId == lineage).Select(x => new { Key = x.SourceTable + ":" + x.SourceRecordId, x.Id }));
        saleLines.AddRange(db.LegacySalesLineEvidence.Local.Where(x => x.SourceTable == "Sales_details").Select(x => new { Key = x.SourceTable + ":" + x.SourceRecordId, x.Id }));
        return sales.Concat(purchase).Concat(saleLines).GroupBy(x => x.Key, StringComparer.Ordinal).ToDictionary(x => x.Key, x => x.First().Id, StringComparer.Ordinal);
    }

    private static List<LegacyFinancialEvidenceLink> BuildLinks(
        IReadOnlyList<LegacyBusinessObservation> rows, IReadOnlyDictionary<string, LegacyFinancialEvidence> evidence, IReadOnlyDictionary<string, Guid> targets,
        IReadOnlyDictionary<string, (Guid Id, string Name)> customers, IReadOnlyDictionary<string, (Guid Id, string Name)> suppliers)
    {
        var result = new List<LegacyFinancialEvidenceLink>();
        var finance = evidence.Values.Where(x => x.SourceTable == "Gedo_Financial")
            .Select(x => (Evidence: x, SourceId: Read(x.SafeFieldsJson, "gf_id")))
            .Where(x => !string.IsNullOrWhiteSpace(x.SourceId))
            .ToDictionary(x => x.SourceId!, x => x.Evidence, StringComparer.Ordinal);
        var documentRows = new Dictionary<(string Table, string SourceId), List<LegacyBusinessObservation>>();
        var salesLinesByFinanceId = new Dictionary<string, List<LegacyBusinessObservation>>(StringComparer.Ordinal);
        var accountRowsById = new Dictionary<string, LegacyBusinessObservation>(StringComparer.Ordinal);
        var bankRowsById = new Dictionary<string, LegacyBusinessObservation>(StringComparer.Ordinal);
        foreach (var row in rows)
        {
            var raw = row.RawDataJson;
            switch (row.SourceTable)
            {
                case "Sales_header": case "Back_sales_header": case "Purchase_header": case "Back_purchase_header":
                {
                    var refId = Read(raw, "gf_id");
                    if (!string.IsNullOrEmpty(refId)) Add(documentRows, (row.SourceTable, refId), row);
                    break;
                }
                case "Sales_details":
                {
                    var financeId = Read(raw, "back_gf_id");
                    if (!string.IsNullOrEmpty(financeId) && financeId != "0") Add(salesLinesByFinanceId, financeId, row);
                    break;
                }
                case "Account_Tree":
                {
                    var id = Read(raw, "account_id");
                    if (!string.IsNullOrEmpty(id)) accountRowsById.TryAdd(id, row);
                    break;
                }
                case "Co_bank":
                {
                    var id = Read(raw, "bank_id");
                    if (!string.IsNullOrEmpty(id)) bankRowsById.TryAdd(id, row);
                    break;
                }
            }
        }

        foreach (var row in rows)
        {
            var raw = row.RawDataJson;
            var financialSourceId = row.SourceTable == "Gedo_Financial" ? Read(raw, "gf_id") : null;
            if (row.SourceTable == "Gedo_Financial" && financialSourceId is not null && finance.TryGetValue(financialSourceId, out var transaction))
            {
                foreach (var table in new[] { "Sales_header", "Back_sales_header", "Purchase_header", "Back_purchase_header" })
                    if (documentRows.TryGetValue((table, financialSourceId), out var documents))
                        foreach (var document in documents)
                        {
                            var matched = targets.TryGetValue($"{table}:{document.SourceRecordId}", out var target);
                            result.Add(Link(transaction.Id, "DocumentReference", table, document.SourceRecordId, matched ? target : null, null, matched ? "Matched" : "Unmatched", "gf_id"));
                        }
                if (salesLinesByFinanceId.TryGetValue(financialSourceId, out var lines))
                    foreach (var line in lines)
                    {
                        var matched = targets.TryGetValue($"Sales_details:{line.SourceRecordId}", out var target);
                        result.Add(Link(transaction.Id, "SalesLineReference", "Sales_details", line.SourceRecordId, null, matched ? target : null, matched ? "Matched" : "Unmatched", "back_gf_id"));
                    }
            }
            else if (row.SourceTable is "Gedo_customers" or "Gedo_Vendors")
            {
                var isCustomer = row.SourceTable == "Gedo_customers";
                var sourceId = Read(raw, isCustomer ? "customer_id" : "vendor_id") ?? "";
                var found = isCustomer ? customers.TryGetValue(sourceId, out _) : suppliers.TryGetValue(sourceId, out _);
                Guid? target = isCustomer && customers.TryGetValue(sourceId, out var customer) ? customer.Id : !isCustomer && suppliers.TryGetValue(sourceId, out var supplier) ? supplier.Id : null;
                var evidenceId = evidence[$"{row.SourceTable}:{row.SourceRecordId}"].Id;
                result.Add(Link(evidenceId, isCustomer ? "CustomerHistory" : "SupplierHistory", isCustomer ? "Customer" : "Vendor", sourceId, target, null, found ? "Matched" : "Unmatched", isCustomer ? "customer_id" : "vendor_id"));
                var financeId = Read(raw, "gf_id");
                if (financeId is not null && financeId != "0")
                {
                    var matchedFinancial = finance.TryGetValue(financeId, out var financial);
                    result.Add(Link(evidenceId, "PartyHistoryReference", "Gedo_Financial", financeId,
                        matchedFinancial ? financial!.Id : null, null, matchedFinancial ? "Matched" : "Unmatched", "gf_id"));
                }
            }
            else if (row.SourceTable == "Account_Tree")
            {
                var parent = Read(raw, "account_major");
                if (parent is null || parent == "0") continue;
                var match = accountRowsById.GetValueOrDefault(parent);
                result.Add(Link(evidence[$"Account_Tree:{row.SourceRecordId}"].Id, "AccountParentCandidate", "Account_Tree", parent,
                    match is null ? null : evidence[$"Account_Tree:{match.SourceRecordId}"].Id, null, match is null ? "Unmatched" : "CandidateOnly", "account_major"));
            }
            else if (row.SourceTable == "Cash_depots")
            {
                var bank = Read(raw, "bank_id");
                if (bank is null || bank == "0") continue;
                var match = bankRowsById.GetValueOrDefault(bank);
                result.Add(Link(evidence[$"Cash_depots:{row.SourceRecordId}"].Id, "BankReference", "Co_bank", bank,
                    match is null ? null : evidence[$"Co_bank:{match.SourceRecordId}"].Id, null, match is null ? "Unmatched" : "CandidateOnly", "bank_id"));
            }
        }
        return result.GroupBy(x => $"{x.FinancialEvidenceId:N}|{x.RelationshipKind}|{x.RelatedSourceTable}|{x.RelatedSourceRecordId}|{x.ReferenceField}", StringComparer.Ordinal)
            .Select(x => x.First()).ToList();
    }

    private static void Add<TKey>(Dictionary<TKey, List<LegacyBusinessObservation>> index, TKey key, LegacyBusinessObservation row) where TKey : notnull
    {
        if (!index.TryGetValue(key, out var values)) index[key] = values = [];
        values.Add(row);
    }

    private static Dictionary<string, int> CompareAmounts(IReadOnlyList<LegacyBusinessObservation> rows)
    {
        var values = rows.Where(x => x.SourceTable == "Gedo_Financial")
            .Where(x => Read(x.RawDataJson, "gf_id") is not null)
            .ToDictionary(x => Read(x.RawDataJson, "gf_id")!, x => Number(Read(x.RawDataJson, "gf_value")), StringComparer.Ordinal);
        var result = new Dictionary<string, int>(StringComparer.Ordinal);
        Compare("SalesHeaderTotal", "Sales_header", "total_bill"); Compare("SalesHeaderAfterDiscount", "Sales_header", "total_after_disc");
        Compare("SalesHeaderNet", "Sales_header", "total_bill_net"); Compare("SalesHeaderCash", "Sales_header", "bill_cash");
        Compare("SalesReturnNet", "Back_sales_header", "total_bill_net"); Compare("PurchaseTotal", "Purchase_header", "total_bill");
        Compare("PurchaseReturnTotal", "Back_purchase_header", "total");
        return result;
        void Compare(string key, string table, string field)
        {
            var compared = 0;
            var within = 0;
            foreach (var row in rows.Where(x => x.SourceTable == table))
            {
                var id = Read(row.RawDataJson, "gf_id");
                if (id is null || !values.TryGetValue(id, out var sourceAmount)) continue;
                compared++;
                if (Number(Read(row.RawDataJson, field)) is decimal amount && sourceAmount is decimal other && Math.Abs(amount - other) <= .01m) within++;
            }
            result[key + ".Compared"] = compared;
            result[key + ".Within0_01"] = within;
        }
    }

    private static LegacyFinancialEvidenceLink Link(Guid evidence, string kind, string table, string sourceId, Guid? document, Guid? line, string status, string field)
        => new() { Id = Guid.NewGuid(), FinancialEvidenceId = evidence, RelationshipKind = kind, RelatedSourceTable = table, RelatedSourceRecordId = sourceId, TargetDocumentId = document, TargetLineId = line, ResolutionStatus = status, ReferenceField = field };
    private static string Key(LegacyFinancialEvidence x) => $"{x.SourceTable}:{x.SourceRecordId}";
    private static string LinkKey(Guid id, string kind, string table, string source, string field) => $"{id:N}|{kind}|{table}|{source}|{field}";
    private static string Kind(string table) => table switch { "Gedo_Financial" => "FinancialTransaction", "Gedo_customers" or "Gedo_Vendors" => "PartyHistory", "Account_Tree" => "AccountDefinition", "Cash_depots" => "CashLocationDefinition", "Co_bank" => "BankDefinition", "Tuning_accounts_reason" => "AdjustmentReason", _ => "UnclassifiedEvidence" };
    private static string Classification(LegacyBusinessObservation row) => row.SourceTable switch
    {
        "Gedo_Financial" => "UnclassifiedAccountingDirection", "Gedo_customers" or "Gedo_Vendors" => "PartyHistoryBalanceSemanticsUnknown",
        "Account_Tree" => "AccountHierarchyCandidate", "Cash_depots" => "CashLocationCandidate", "Co_bank" => "BankDefinitionCandidate",
        "Tuning_accounts_reason" => "ReasonLabelOnly", _ => "Unclassified"
    };
    private static string? Amount(LegacyBusinessObservation row) => row.SourceTable switch
    {
        "Gedo_Financial" => Read(row.RawDataJson, "gf_value"), "Gedo_customers" or "Gedo_Vendors" => Read(row.RawDataJson, "total"),
        "Account_Tree" => Read(row.RawDataJson, "account_start_money"), "Cash_depots" => Read(row.RawDataJson, "cash_depot_current_money"), _ => null
    };
    private static decimal? Number(string? value) => decimal.TryParse(value, NumberStyles.Number, CultureInfo.InvariantCulture, out var parsed) ? parsed : null;
    private static string SafeFields(LegacyBusinessObservation row)
    {
        var fields = row.SourceTable switch
        {
            "Gedo_Financial" => new[] { "gf_id", "gf_code", "gf_gedo_type", "gf_value", "gf_from_type", "gf_from_id", "gf_to_type", "gf_to_id", "gf_form_type", "gf_actual_cashier", "insert_date" },
            "Gedo_customers" => new[] { "gc_id", "customer_id", "gf_id", "total", "gc_for_him", "gc_for_me", "insert_date" },
            "Gedo_Vendors" => new[] { "gv_id", "vendor_id", "gf_id", "total", "gv_for_him", "gv_for_me", "insert_date" },
            "Account_Tree" => new[] { "account_id", "account_code", "account_name_ar", "account_name_en", "account_major", "account_start_money", "insert_date" },
            "Cash_depots" => new[] { "cash_depot_id", "cash_depot_code", "cash_depot_name_ar", "cash_depot_name_en", "cash_depot_class", "cash_depot_current_money", "bank_id", "insert_date" },
            "Co_bank" => new[] { "bank_id", "bank_code", "bank_name_ar", "bank_name_en", "insert_date" },
            "Tuning_accounts_reason" => new[] { "Tuning_accounts_reason_id", "Tuning_accounts_reason_name_ar", "Tuning_accounts_reason_name_en", "deleted", "insert_date" },
            _ => Array.Empty<string>()
        };
        return JsonSerializer.Serialize(fields.ToDictionary(x => x, x => Read(row.RawDataJson, x), StringComparer.Ordinal));
    }
    private static string? Read(string json, string name)
    {
        try { using var doc = JsonDocument.Parse(json); foreach (var prop in doc.RootElement.EnumerateObject()) if (string.Equals(prop.Name, name, StringComparison.OrdinalIgnoreCase)) return prop.Value.ValueKind is JsonValueKind.Null or JsonValueKind.Undefined ? null : prop.Value.GetString(); }
        catch (JsonException) { }
        return null;
    }
    private void Require(string permission) { if (!user.HasPermission(permission)) throw new ApplicationForbiddenException(); }
}
