using System.Globalization;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using PharmaCore.Api.Common.Exceptions;
using PharmaCore.Api.Common.Pagination;
using PharmaCore.Api.Common.Time;
using PharmaCore.Api.Infrastructure.Database;
using PharmaCore.Api.Modules.LegacyImport.Entities;
using PharmaCore.Api.Modules.Sales.DTOs;
using PharmaCore.Api.Modules.Sales.Entities;
using PharmaCore.Api.Modules.Sales.Interfaces;

namespace PharmaCore.Api.Modules.Sales.Services;

public sealed class LegacySalesArchive(PharmaCoreDbContext db, IClock clock) : ILegacySalesArchive
{
    private static readonly string[] HeaderTables = ["Sales_header", "Back_sales_header"];
    private static readonly string[] LineTables = ["Sales_details", "Back_Sales_details"];

    public async Task<LegacySalesImportResult> ImportAsync(string lineage, IReadOnlyList<LegacyBusinessObservation> rows, bool apply, CancellationToken cancellationToken = default)
    {
        var headers = rows.Where(row => HeaderTables.Contains(row.SourceTable, StringComparer.Ordinal))
            .OrderBy(row => row.SourceTable == "Sales_header" ? 0 : 1).ThenBy(row => row.SourceRecordId, StringComparer.Ordinal).ToList();
        var lines = rows.Where(row => LineTables.Contains(row.SourceTable, StringComparer.Ordinal)).ToList();
        var salesHeaders = headers.Where(row => row.SourceTable == "Sales_header").ToList();
        var returnHeaders = headers.Where(row => row.SourceTable == "Back_sales_header").ToList();
        var salesLines = lines.Where(row => row.SourceTable == "Sales_details").ToList();
        var returnLines = lines.Where(row => row.SourceTable == "Back_Sales_details").ToList();
        var linesByParent = lines.GroupBy(row => ParentKey(row.SourceTable, row.RawDataJson)).ToDictionary(group => group.Key, group => group.ToList(), StringComparer.Ordinal);
        var customerMap = await db.Customers.AsNoTracking().Where(row => row.LegacySourceSystem == lineage && row.LegacySourceTable == "Customer" && row.LegacySourceId != null)
            .ToDictionaryAsync(row => row.LegacySourceId!, row => row.Id, StringComparer.Ordinal, cancellationToken);
        var storeMap = await db.StoreLocations.AsNoTracking().Where(row => row.LegacySourceSystem == lineage && row.LegacySourceTable == "Stores" && row.LegacySourceId != null)
            .ToDictionaryAsync(row => row.LegacySourceId!, row => row.Id, StringComparer.Ordinal, cancellationToken);
        var sourceProducts = lines.Select(row => Read(row.RawDataJson, "product_id")).Where(id => id is not null).Distinct(StringComparer.Ordinal).ToArray();
        var productMap = sourceProducts.Length == 0 ? new Dictionary<string, Guid>(StringComparer.Ordinal) : await db.LegacyProductMappings.AsNoTracking()
            .Where(row => row.SourceLineageId == lineage && row.SourceTable == "Products" && row.TargetProductId.HasValue && sourceProducts.Contains(row.SourceRecordId))
            .ToDictionaryAsync(row => row.SourceRecordId, row => row.TargetProductId!.Value, StringComparer.Ordinal, cancellationToken);
        var employees = await db.Employees.AsNoTracking().Where(row => row.LegacyEmployeeId.HasValue)
            .ToDictionaryAsync(row => row.LegacyEmployeeId!.Value.ToString(CultureInfo.InvariantCulture), row => row.Id, StringComparer.Ordinal, cancellationToken);
        var sourceEmployeeNames = rows.Where(row => row.SourceTable == "Employee").ToDictionary(row => row.SourceRecordId,
            row => Read(row.RawDataJson, "emp_name_ar") ?? Read(row.RawDataJson, "emp_name_en"), StringComparer.Ordinal);
        var existing = await db.LegacySalesEvidence.Include(row => row.Lines).Where(row => row.SourceLineageId == lineage).ToListAsync(cancellationToken);
        var byKey = existing.ToDictionary(row => Key(row.SourceTable, row.SourceRecordId), StringComparer.Ordinal);
        var originalLines = existing.Where(row => row.SourceTable == "Sales_header").SelectMany(row => row.Lines.Select(line => (Document: row, Line: line)))
            .ToDictionary(item => Pair(Read(item.Line.RawLineJson, "sales_id"), Read(item.Line.RawLineJson, "details_id")), item => item, StringComparer.Ordinal);
        var duplicatePairs = returnLines.GroupBy(row => Pair(Read(row.RawDataJson, "sales_id"), Read(row.RawDataJson, "details_id")), StringComparer.Ordinal)
            .Where(group => group.Count() > 1).ToDictionary(group => group.Key, group => group.Count(), StringComparer.Ordinal);

        var created = 0; var mappedCustomers = 0; var anonymous = 0; var unmappedCustomers = 0; var mappedStores = 0; var unmappedStores = 0;
        var mappedProducts = 0; var unmappedProducts = 0; var mappedCashiers = 0; var unmappedCashiers = 0; var mappedActors = 0; var unmappedActors = 0;
        var linkedReturns = 0; var unlinkedReturns = 0; var duplicateReferences = 0; var exceptionCount = 0; var updated = 0;
        var exceptionDetails = new List<LegacySalesImportException>();
        var processedLines = new HashSet<string>(StringComparer.Ordinal);
        var now = clock.UtcNow;

        foreach (var source in headers)
        {
            var raw = source.RawDataJson;
            var sourceId = Read(raw, source.SourceTable == "Sales_header" ? "sales_id" : "back_sales_id") ?? source.SourceRecordId;
            var customerSource = Read(raw, "customer_id");
            var isAnonymous = source.SourceTable == "Sales_header" && customerSource == "0";
            var isAnonymousReturn = source.SourceTable == "Back_sales_header" && customerSource == "0";
            Guid? customer = customerSource is not null && customerSource != "0" && customerMap.TryGetValue(customerSource, out var cid) ? cid : null;
            var storeSource = Read(raw, "store_id");
            Guid? store = storeSource is not null && storeMap.TryGetValue(storeSource, out var sid) ? sid : null;
            var cashierSource = Read(raw, "cashier_id");
            var actorSource = Read(raw, "insert_uid");
            Guid? cashier = cashierSource is not null && employees.TryGetValue(cashierSource, out var cashierId) ? cashierId : null;
            Guid? actor = actorSource is not null && employees.TryGetValue(actorSource, out var actorId) ? actorId : null;
            var review = new List<string>();
            if (customer.HasValue) mappedCustomers++; else if (isAnonymous) anonymous++; else if (!isAnonymousReturn) { unmappedCustomers++; Review("UnmappedCustomer", source.SourceTable, source.SourceRecordId, review); }
            if (store.HasValue) mappedStores++; else { unmappedStores++; Review("UnmappedStore", source.SourceTable, source.SourceRecordId, review); }
            if (cashier.HasValue || cashierSource is not null && sourceEmployeeNames.ContainsKey(cashierSource)) mappedCashiers++;
            else { unmappedCashiers++; Review("CashierAttributionUnmapped", source.SourceTable, source.SourceRecordId, review); }
            if (actor.HasValue || actorSource is not null && sourceEmployeeNames.ContainsKey(actorSource)) mappedActors++;
            else { unmappedActors++; Review("InsertActorAttributionUnmapped", source.SourceTable, source.SourceRecordId, review); }

            var key = Key(source.SourceTable, source.SourceRecordId);
            if (!byKey.TryGetValue(key, out var target))
            {
                target = new LegacySalesEvidence { Id = Guid.NewGuid(), SourceLineageId = lineage, SourceTable = source.SourceTable, SourceRecordId = source.SourceRecordId };
                if (apply) db.LegacySalesEvidence.Add(target);
                byKey[key] = target; created++;
            }
            else if (target.SourceFingerprint != source.RowFingerprint) updated++;

            var lineTable = source.SourceTable == "Sales_header" ? "Sales_details" : "Back_Sales_details";
            if (linesByParent.TryGetValue(lineTable + ":" + sourceId, out var documentLines))
            foreach (var sourceLine in documentLines)
            {
                processedLines.Add(Key(sourceLine.SourceTable, sourceLine.SourceRecordId));
                var productSource = Read(sourceLine.RawDataJson, "product_id");
                Guid? product = productSource is not null && productMap.TryGetValue(productSource, out var pid) ? pid : null;
                var lineReview = new List<string>();
                if (product.HasValue) mappedProducts++; else { unmappedProducts++; Review("UnmappedProduct", sourceLine.SourceTable, sourceLine.SourceRecordId, lineReview); }
                Guid? originalDocument = null; Guid? originalLine = null;
                var originalSales = Read(sourceLine.RawDataJson, "sales_id");
                var originalDetails = Read(sourceLine.RawDataJson, "details_id");
                if (sourceLine.SourceTable == "Back_Sales_details")
                {
                    var pair = Pair(originalSales, originalDetails);
                    if (originalLines.TryGetValue(pair, out var original))
                    { originalDocument = original.Document.Id; originalLine = original.Line.Id; linkedReturns++; }
                    else { unlinkedReturns++; Review("OriginalSaleLineNotFound", sourceLine.SourceTable, sourceLine.SourceRecordId, lineReview); }
                    if (duplicatePairs.TryGetValue(pair, out var duplicateCount))
                    {
                        if (returnLines.Where(row => Pair(Read(row.RawDataJson, "sales_id"), Read(row.RawDataJson, "details_id")) == pair)
                            .OrderBy(row => row.SourceRecordId, StringComparer.Ordinal).Skip(1).Any(row => row.SourceRecordId == sourceLine.SourceRecordId))
                        { duplicateReferences++; Review("RepeatedOriginalSaleLineReference", sourceLine.SourceTable, sourceLine.SourceRecordId, lineReview); }
                    }
                }
                var line = target.Lines.FirstOrDefault(item => item.SourceTable == sourceLine.SourceTable && item.SourceRecordId == sourceLine.SourceRecordId);
                if (line is null) { line = new LegacySalesLineEvidence { Id = Guid.NewGuid(), DocumentId = target.Id, SourceTable = sourceLine.SourceTable, SourceRecordId = sourceLine.SourceRecordId }; target.Lines.Add(line); }
                line.SourceFingerprint = sourceLine.RowFingerprint; line.CatalogProductId = product;
                line.OriginalSaleDocumentId = originalDocument; line.OriginalSaleLineId = originalLine;
                line.OriginalSalesSourceId = originalSales; line.OriginalDetailsSourceId = originalDetails;
                line.UnitStatus = "HistoricalEvidenceOnly"; line.MappingReviewJson = JsonSerializer.Serialize(lineReview); line.RawLineJson = sourceLine.RawDataJson;
                if (sourceLine.SourceTable == "Sales_details") originalLines[Pair(originalSales, originalDetails)] = (target, line);
            }
            target.SourceFingerprint = source.RowFingerprint;
            target.DocumentKind = source.SourceTable == "Sales_header" ? "Sale" : "SalesReturn";
            target.HistoricalStatus = "HistoricalUnposted"; target.SourceDocumentNumber = Read(raw, "bill_number");
            target.SourceDocumentDate = ParseDate(Read(raw, "bill_date")); target.SourceInsertedAt = ParseDate(Read(raw, "insert_date"));
            target.CustomerAttribution = isAnonymous ? "WalkInCashSale" : isAnonymousReturn ? "AnonymousSalesReturn" : customer.HasValue ? "RegisteredCustomer" : "Unresolved";
            target.CustomerId = customer; target.StoreLocationId = store;
            target.CashierSourceId = cashierSource; target.CashierEmployeeId = cashier;
            target.InsertActorSourceId = actorSource; target.InsertActorEmployeeId = actor;
            target.RawHeaderJson = raw; target.MappingReviewJson = JsonSerializer.Serialize(review); target.ImportedAtUtc = now;
        }
        foreach (var sourceLine in lines.Where(row => !processedLines.Contains(Key(row.SourceTable, row.SourceRecordId))))
        {
            var id = Guid.NewGuid(); var key = Key(sourceLine.SourceTable, sourceLine.SourceRecordId);
            var orphan = new LegacySalesEvidence { Id = id, SourceLineageId = lineage, SourceTable = sourceLine.SourceTable, SourceRecordId = sourceLine.SourceRecordId,
                SourceFingerprint = sourceLine.RowFingerprint, DocumentKind = "UnlinkedLine", HistoricalStatus = "ReviewRequired",
                MappingReviewJson = "[\"UnmappedParentDocument\"]", ImportedAtUtc = now };
            var productSource = Read(sourceLine.RawDataJson, "product_id");
            var product = productSource is not null && productMap.TryGetValue(productSource, out var pid) ? pid : (Guid?)null;
            orphan.Lines.Add(new LegacySalesLineEvidence { Id = Guid.NewGuid(), DocumentId = id, SourceTable = sourceLine.SourceTable,
                SourceRecordId = sourceLine.SourceRecordId, SourceFingerprint = sourceLine.RowFingerprint, CatalogProductId = product,
                OriginalSalesSourceId = Read(sourceLine.RawDataJson, "sales_id"), OriginalDetailsSourceId = Read(sourceLine.RawDataJson, "details_id"),
                UnitStatus = "HistoricalEvidenceOnly", MappingReviewJson = "[\"UnmappedParentDocument\"]", RawLineJson = sourceLine.RawDataJson });
            if (!byKey.ContainsKey(key)) { byKey[key] = orphan; created++; }
            if (apply) db.LegacySalesEvidence.Add(orphan);
            unlinkedReturns++; Review("UnmappedParentDocument", sourceLine.SourceTable, sourceLine.SourceRecordId, []);
            if (product.HasValue) mappedProducts++; else { unmappedProducts++; Review("UnmappedProduct", sourceLine.SourceTable, sourceLine.SourceRecordId, []); }
        }
        if (apply) await db.SaveChangesAsync(cancellationToken);
        return new(created, salesHeaders.Count, returnHeaders.Count, salesLines.Count + returnLines.Count, mappedCustomers, anonymous, unmappedCustomers,
            mappedStores, unmappedStores, mappedProducts, unmappedProducts, mappedCashiers, unmappedCashiers, mappedActors, unmappedActors,
            linkedReturns, unlinkedReturns, duplicateReferences, exceptionCount, updated, rows.Count(row => row.SourceTable == "Gedo_Financial"),
            rows.Count(row => row.SourceTable == "Sale_classes"), sourceEmployeeNames.Count, exceptionDetails.Take(100).ToList());

        void Review(string reason, string table, string sourceId, List<string> line) { exceptionCount++; line.Add(reason); exceptionDetails.Add(new(table, sourceId, reason)); }
    }

    public async Task<PagedResult<LegacySalesSummaryResponse>> QueryAsync(QueryLegacySalesRequest request, CancellationToken cancellationToken = default)
    {
        var page = request.ToPageRequest();
        var query = db.LegacySalesEvidence.AsNoTracking().Where(row => row.SourceTable == "Sales_header" || row.SourceTable == "Back_sales_header");
        if (request.Kind is "Sale" or "SalesReturn") query = query.Where(row => row.DocumentKind == request.Kind);
        if (request.CustomerId.HasValue) query = query.Where(row => row.CustomerId == request.CustomerId);
        if (!string.IsNullOrWhiteSpace(request.CustomerSearch))
        {
            var customerTerm = request.CustomerSearch.Trim();
            query = query.Where(row => (row.CustomerId.HasValue && db.Customers.Any(customer => customer.Id == row.CustomerId && customer.NameAr.Contains(customerTerm))) || (row.CustomerAttribution == "WalkInCashSale" || row.CustomerAttribution == "AnonymousSalesReturn") && customerTerm.Contains("نقد"));
        }
        if (DateTimeOffset.TryParse(request.From, CultureInfo.InvariantCulture, DateTimeStyles.AssumeUniversal, out var from)) query = query.Where(row => (row.SourceDocumentDate ?? row.SourceInsertedAt) >= from);
        if (DateTimeOffset.TryParse(request.To, CultureInfo.InvariantCulture, DateTimeStyles.AssumeUniversal, out var to)) query = query.Where(row => (row.SourceDocumentDate ?? row.SourceInsertedAt) < to.AddDays(1));
        if (!string.IsNullOrWhiteSpace(request.Search))
        {
            var term = request.Search.Trim();
            query = query.Where(row => row.SourceRecordId.Contains(term) || (row.SourceDocumentNumber != null && row.SourceDocumentNumber.Contains(term)));
        }
        var total = await query.CountAsync(cancellationToken);
        var records = await query.OrderByDescending(row => row.SourceDocumentDate ?? row.SourceInsertedAt).ThenBy(row => row.SourceRecordId).Skip(page.Skip).Take(page.PageSize)
            .Select(row => new { row.Id, row.SourceLineageId, row.DocumentKind, row.SourceTable, row.SourceRecordId, row.SourceDocumentNumber, row.SourceDocumentDate, row.SourceInsertedAt, row.CustomerAttribution, row.CustomerId, row.StoreLocationId, row.CashierSourceId, row.CashierEmployeeId, row.HistoricalStatus, row.RawHeaderJson, row.MappingReviewJson, Lines = row.Lines.Count, Exceptions = row.Lines.Count(line => line.MappingReviewJson != "[]") }).ToListAsync(cancellationToken);
        var customerIds = records.Where(row => row.CustomerId.HasValue).Select(row => row.CustomerId!.Value).Distinct().ToArray();
        var storeIds = records.Where(row => row.StoreLocationId.HasValue).Select(row => row.StoreLocationId!.Value).Distinct().ToArray();
        var customers = await db.Customers.AsNoTracking().Where(row => customerIds.Contains(row.Id)).ToDictionaryAsync(row => row.Id, row => row.NameAr, cancellationToken);
        var stores = await db.StoreLocations.AsNoTracking().Where(row => storeIds.Contains(row.Id)).ToDictionaryAsync(row => row.Id, row => row.NameAr, cancellationToken);
        var actorSourceIds = records.Select(row => row.CashierSourceId).Where(value => value is not null).Distinct().ToArray();
        var sourceActors = await db.LegacyBusinessObservations.AsNoTracking().Where(row => row.SourceTable == "Employee" && actorSourceIds.Contains(row.SourceRecordId) && row.SourceSnapshot.IsCurrentBaseline)
            .Select(row => new { row.SourceRecordId, row.RawDataJson }).ToListAsync(cancellationToken);
        var actorNames = sourceActors.ToDictionary(row => row.SourceRecordId, row => Read(row.RawDataJson, "emp_name_ar") ?? Read(row.RawDataJson, "emp_name_en"), StringComparer.Ordinal);
        var modernActorIds = records.Where(row => row.CashierEmployeeId.HasValue).Select(row => row.CashierEmployeeId!.Value).Distinct().ToArray();
        var modernActorNames = await db.Employees.AsNoTracking().Where(row => modernActorIds.Contains(row.Id)).ToDictionaryAsync(row => row.Id, row => row.NameAr, cancellationToken);
        var result = records.Select(row =>
        {
            var evidence = ReadMap(row.RawHeaderJson);
            var date = row.SourceDocumentDate ?? row.SourceInsertedAt;
            return new LegacySalesSummaryResponse(row.Id, row.DocumentKind, row.SourceTable, row.SourceRecordId, row.SourceDocumentNumber, date,
                row.SourceDocumentDate.HasValue ? "تاريخ الفاتورة بالمصدر" : row.SourceInsertedAt.HasValue ? "وقت الإدخال بالمصدر" : "التاريخ غير مسجل",
                row.CustomerAttribution, row.CustomerId.HasValue ? customers.GetValueOrDefault(row.CustomerId.Value) : row.CustomerAttribution == "WalkInCashSale" ? "بيع نقدي مباشر" : row.CustomerAttribution == "AnonymousSalesReturn" ? "عميل غير محدد بالمرتجع" : null,
                row.StoreLocationId.HasValue ? stores.GetValueOrDefault(row.StoreLocationId.Value) : null,
                row.CashierEmployeeId.HasValue ? modernActorNames.GetValueOrDefault(row.CashierEmployeeId.Value) : row.CashierSourceId is not null ? actorNames.GetValueOrDefault(row.CashierSourceId) : null,
                row.HistoricalStatus,
                First(evidence, "total_bill_net", "total_bill", "total_sell", "total") ?? "غير مسجل", row.Lines,
                row.Exceptions + ParseArray(row.MappingReviewJson).Count, null, (row.DocumentKind == "Sale" ? "فاتورة بيع " : "مرتجع بيع ") + row.SourceRecordId);
        }).ToList();
        return new PagedResult<LegacySalesSummaryResponse>(result, page.Page, page.PageSize, total);
    }

    public async Task<LegacySalesDetailResponse> GetAsync(Guid id, CancellationToken cancellationToken = default)
    {
        var row = await db.LegacySalesEvidence.AsNoTracking().Include(item => item.Lines)
            .SingleOrDefaultAsync(item => item.Id == id && (item.SourceTable == "Sales_header" || item.SourceTable == "Back_sales_header"), cancellationToken)
            ?? throw new ApplicationNotFoundException("الفاتورة التاريخية غير موجودة.");
        var header = ReadMap(row.RawHeaderJson);
        var customerName = row.CustomerId.HasValue ? await db.Customers.AsNoTracking().Where(item => item.Id == row.CustomerId).Select(item => item.NameAr).SingleOrDefaultAsync(cancellationToken) : row.CustomerAttribution == "WalkInCashSale" ? "بيع نقدي مباشر" : row.CustomerAttribution == "AnonymousSalesReturn" ? "عميل غير محدد بالمرتجع" : null;
        var storeName = row.StoreLocationId.HasValue ? await db.StoreLocations.AsNoTracking().Where(item => item.Id == row.StoreLocationId).Select(item => item.NameAr).SingleOrDefaultAsync(cancellationToken) : null;
        var actorIds = new[] { row.CashierEmployeeId, row.InsertActorEmployeeId }.Where(value => value.HasValue).Select(value => value!.Value).Distinct().ToArray();
        var actors = await db.Employees.AsNoTracking().Where(item => actorIds.Contains(item.Id)).ToDictionaryAsync(item => item.Id, item => item.NameAr, cancellationToken);
        var sourceEmployeeIds = new[] { row.CashierSourceId, row.InsertActorSourceId }.Where(value => value is not null).Distinct().ToArray();
        var sourceActors = await db.LegacyBusinessObservations.AsNoTracking().Where(item => item.SourceTable == "Employee" && item.SourceRecordId != null && sourceEmployeeIds.Contains(item.SourceRecordId) && item.SourceSnapshot.SourceLineageId == row.SourceLineageId && item.SourceSnapshot.IsCurrentBaseline)
            .Select(item => new { item.SourceRecordId, item.RawDataJson }).ToListAsync(cancellationToken);
        var sourceNames = sourceActors.ToDictionary(item => item.SourceRecordId, item => Read(item.RawDataJson, "emp_name_ar") ?? Read(item.RawDataJson, "emp_name_en"), StringComparer.Ordinal);
        var productIds = row.Lines.Where(item => item.CatalogProductId.HasValue).Select(item => item.CatalogProductId!.Value).Distinct().ToArray();
        var products = await db.CatalogProducts.AsNoTracking().Where(item => productIds.Contains(item.Id)).ToDictionaryAsync(item => item.Id, cancellationToken);
        var lineResponses = row.Lines.OrderBy(item => item.SourceRecordId, StringComparer.Ordinal).Select(line =>
        {
            var evidence = ReadMap(line.RawLineJson);
            var product = line.CatalogProductId.HasValue ? products.GetValueOrDefault(line.CatalogProductId.Value) : null;
            return new LegacySalesLineResponse(line.SourceRecordId, product?.NameAr, product?.LegacySourceId ?? Read(line.RawLineJson, "product_id"),
                First(evidence, "amount", "back_amount", "quantity"), First(evidence, "sale_unit", "back_unit", "unit_id"),
                First(evidence, "sale_unit_change", "back_unit_change"), First(evidence, "sell_price"),
                First(evidence, "total_sell", "back_total"), First(evidence, "disc_money", "product_disc1"), First(evidence, "exp_date"),
                line.OriginalSaleDocumentId, line.OriginalSalesSourceId, evidence, ParseArray(line.MappingReviewJson));
        }).ToList();
        var originalDocuments = lineResponses.Select(item => item.OriginalSaleDocumentId).Where(value => value.HasValue).Distinct().ToArray();
        var originalDocumentId = originalDocuments.Length == 1 ? originalDocuments[0] : null;
        return new LegacySalesDetailResponse(row.Id, row.DocumentKind, row.SourceTable, row.SourceRecordId, row.SourceDocumentNumber,
            row.SourceDocumentDate ?? row.SourceInsertedAt, row.SourceInsertedAt,
            row.SourceDocumentDate.HasValue ? "تاريخ الفاتورة بالمصدر" : row.SourceInsertedAt.HasValue ? "وقت الإدخال بالمصدر" : "التاريخ غير مسجل",
            row.CustomerAttribution, customerName, storeName, row.CashierEmployeeId.HasValue ? actors.GetValueOrDefault(row.CashierEmployeeId.Value) : row.CashierSourceId is not null ? sourceNames.GetValueOrDefault(row.CashierSourceId) : null,
            row.InsertActorEmployeeId.HasValue ? actors.GetValueOrDefault(row.InsertActorEmployeeId.Value) : row.InsertActorSourceId is not null ? sourceNames.GetValueOrDefault(row.InsertActorSourceId) : null, row.HistoricalStatus,
            First(header, "total_bill_net", "total_bill", "total_sell") ?? "غير مسجل", header, ParseArray(row.MappingReviewJson), originalDocumentId, lineResponses);
    }

    public async Task<LegacySalesArchiveCounts> CountsAsync(CancellationToken cancellationToken = default)
    {
        var docs = await db.LegacySalesEvidence.AsNoTracking().Where(row => row.SourceTable == "Sales_header" || row.SourceTable == "Back_sales_header")
            .Select(row => new { row.SourceTable, row.MappingReviewJson, Lines = row.Lines.Select(line => new { line.SourceTable, line.MappingReviewJson }).ToList() }).ToListAsync(cancellationToken);
        return new(docs.Count(row => row.SourceTable == "Sales_header"), docs.Sum(row => row.Lines.Count(line => line.SourceTable == "Sales_details")),
            docs.Count(row => row.SourceTable == "Back_sales_header"), docs.Sum(row => row.Lines.Count(line => line.SourceTable == "Back_Sales_details")),
            docs.Sum(row => ParseArray(row.MappingReviewJson).Count) + docs.Sum(row => row.Lines.Sum(line => ParseArray(line.MappingReviewJson).Count)));
    }

    private static string Key(string table, string id) => table + ":" + id;
    private static string ParentKey(string table, string json) => table + ":" + Read(json, table == "Sales_details" ? "sales_id" : "back_sales_id");
    private static string Pair(string? sales, string? details) => (sales ?? "<missing>") + ":" + (details ?? "<missing>");
    private static string? Read(string json, string name) { try { using var doc = JsonDocument.Parse(json); foreach (var property in doc.RootElement.EnumerateObject()) if (property.Name.Equals(name, StringComparison.OrdinalIgnoreCase)) return property.Value.ValueKind is JsonValueKind.Null or JsonValueKind.Undefined ? null : property.Value.ToString(); } catch (JsonException) { } return null; }
    private static Dictionary<string, string?> ReadMap(string json) { try { using var doc = JsonDocument.Parse(json); return doc.RootElement.EnumerateObject().ToDictionary(property => property.Name, property => property.Value.ValueKind is JsonValueKind.Null or JsonValueKind.Undefined ? null : property.Value.ToString(), StringComparer.OrdinalIgnoreCase); } catch (JsonException) { return new(StringComparer.OrdinalIgnoreCase); } }
    private static string? First(IReadOnlyDictionary<string, string?> map, params string[] names) => names.Select(name => map.GetValueOrDefault(name)).FirstOrDefault(value => !string.IsNullOrWhiteSpace(value));
    private static DateTimeOffset? ParseDate(string? value) => DateTimeOffset.TryParse(value, CultureInfo.InvariantCulture, DateTimeStyles.AssumeUniversal, out var parsed) ? parsed : null;
    private static IReadOnlyList<string> ParseArray(string? json) { try { return JsonSerializer.Deserialize<string[]>(json ?? "[]") ?? []; } catch (JsonException) { return []; } }
}
