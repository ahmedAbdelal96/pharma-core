using System.Data;
using Microsoft.EntityFrameworkCore;
using PharmaCore.Api.Common.Exceptions;
using PharmaCore.Api.Modules.DuplicateCleanup.Services;
using PharmaCore.Api.Modules.LegacyImport.Entities;
using PharmaCore.Api.Modules.Reports.DTOs;

namespace PharmaCore.Api.Modules.Reports.Services;

/// <summary>R16 duplicates / catalog quality / migration reconciliation.
/// Candidate signals mirror DuplicateCleanupService exactly (same
/// normalization, scores, 5,000-record seed bound and 25-record group cap);
/// catalog totals come from the R12 catalog-quality report itself; legacy
/// evidence stays separate evidence with unknown semantics, never an
/// operating total.</summary>
public sealed partial class ReportsService
{
    private sealed record R16Seed(Guid Id, string? Code, string NameAr, string? LegacySourceId,
        DateTimeOffset UpdatedAtUtc, List<(string Key, string SignalAr, int Score)> Keys);

    private static List<(string, string, int)> R16NameKeys(string? nameAr, string? nameEn)
    {
        var keys = new List<(string, string, int)>();
        var ar = DuplicateCleanupService.NormalizeName(nameAr);
        var en = DuplicateCleanupService.NormalizeName(nameEn);
        if (ar.Length >= 4) keys.Add(($"name:{ar}", "نفس الاسم", 50));
        if (en.Length >= 4 && en != ar) keys.Add(($"name:{en}", "نفس الاسم بالإنجليزية", 50));
        return keys;
    }

    public async Task<DataQualityResponse> DataQualityAsync(
        DataQualityRequest request, ISet<string> permissions, CancellationToken ct)
    {
        R9PageSize(request.PageSize);
        if (request.Page < 1) throw InvalidField("page", "رقم الصفحة غير صحيح.");
        var includeProduct = permissions.Contains("products.catalog.view");
        var includeCustomer = permissions.Contains("customers.view");
        var includeSupplier = permissions.Contains("suppliers.view");
        var includeMigration = permissions.Contains("reports.migration.view");
        var includeEmployee = CanEmployee(permissions);
        var canDuplicates = permissions.Contains("duplicates.review");
        var section = string.IsNullOrWhiteSpace(request.Section) ? null
            : request.Section.Trim().ToLowerInvariant();
        if (section is not (null or "duplicates" or "catalog" or "migration"))
            throw InvalidField("section", "قسم جودة البيانات غير معروف.");
        var entityFilter = string.IsNullOrWhiteSpace(request.EntityType) ? null
            : request.EntityType.Trim();
        var statusFilter = string.IsNullOrWhiteSpace(request.Status) ? null
            : request.Status.Trim();
        var sort = (request.SortBy ?? "occurred").Trim();
        if (sort is not ("occurred" or "score" or "count" or "severity" or "title"))
            throw InvalidField("sortBy", "ترتيب جودة البيانات غير معروف.");
        var descending = !string.Equals(request.SortDirection, "asc", StringComparison.OrdinalIgnoreCase);
        var search = NormalizeSearch(request.Search);
        var (from, to) = R9Period(request.From, request.To);
        var fromUtc = pharmacyCalendar.GetStartOfBusinessDateUtc(from);
        var untilUtc = pharmacyCalendar.GetStartOfBusinessDateUtc(to.AddDays(1));

        await using var snapshot = db.Database.CurrentTransaction is null
            ? await db.Database.BeginTransactionAsync(IsolationLevel.RepeatableRead, ct) : null;

        var rows = new List<DataQualityRowDto>();
        var candidateCount = 0; var blockedCount = 0; var mergedCount = 0;

        // ---------- duplicates ----------
        if (section is null or "duplicates")
        {
            var mergedLosers = (await db.DuplicateMerges.AsNoTracking()
                    .Select(x => new { x.EntityType, x.LoserId }).ToListAsync(ct))
                .Select(x => (x.EntityType, x.LoserId)).ToHashSet();
            var types = new List<(string Type, string LabelAr, bool Include)>();
            if (canDuplicates && includeProduct) types.Add(("Product", "صنف", includeProduct));
            if (canDuplicates && includeCustomer) types.Add(("Customer", "عميل", includeCustomer));
            if (canDuplicates && includeSupplier) types.Add(("Supplier", "مورد", includeSupplier));
            foreach (var (type, labelAr, _) in types)
            {
                if (entityFilter is not null
                    && !string.Equals(entityFilter, type, StringComparison.OrdinalIgnoreCase)) continue;
                var seeds = type switch
                {
                    "Product" => await ProductSeedsR16Async(ct),
                    "Customer" => await CustomerSeedsR16Async(ct),
                    _ => await SupplierSeedsR16Async(ct),
                };
                var byKey = new Dictionary<string, List<R16Seed>>(StringComparer.Ordinal);
                foreach (var seed in seeds.Where(x => !mergedLosers.Contains((type, x.Id))))
                    foreach (var key in seed.Keys)
                    {
                        if (!byKey.TryGetValue(key.Key, out var seedList)) byKey[key.Key] = seedList = [];
                        seedList.Add(seed);
                    }
                var pairs = new Dictionary<(Guid, Guid),
                    (R16Seed Left, R16Seed Right, int Score, HashSet<string> Signals)>();
                foreach (var group in byKey.Values.Where(x => x.Count > 1))
                {
                    var distinct = group.DistinctBy(x => x.Id).Take(25).ToList();
                    for (var i = 0; i < distinct.Count; i++)
                    for (var j = i + 1; j < distinct.Count; j++)
                    {
                        var left = distinct[i]; var right = distinct[j];
                        if (string.CompareOrdinal(left.Id.ToString(), right.Id.ToString()) > 0)
                            (left, right) = (right, left);
                        var shared = left.Keys.Where(k => right.Keys.Any(r => r.Key == k.Key)).ToList();
                        if (shared.Count == 0) continue;
                        var pairKey = (left.Id, right.Id);
                        if (!pairs.TryGetValue(pairKey, out var acc))
                            pairs[pairKey] = acc = (left, right, 0, []);
                        foreach (var signal in shared)
                            if (acc.Signals.Add(signal.SignalAr))
                                pairs[pairKey] = (acc.Left, acc.Right, acc.Score + signal.Score, acc.Signals);
                    }
                }
                R16Bounded(pairs.Count, "مرشحي المكررات");
                // Product legacy-opening blockers, bounded to candidate ids.
                var legacyBlockedProducts = new HashSet<Guid>();
                if (type == "Product" && pairs.Count > 0)
                {
                    var ids = pairs.Keys.SelectMany(x => new[] { x.Item1, x.Item2 }).Distinct().ToArray();
                    legacyBlockedProducts = (await db.StockIdentities.AsNoTracking()
                        .Where(x => ids.Contains(x.CatalogProductId)
                            && (x.Provenance != "MODERN" || x.OpeningBaselines.Any()))
                        .Select(x => x.CatalogProductId).Distinct().ToListAsync(ct)).ToHashSet();
                }
                foreach (var pair in pairs.Values)
                {
                    var blocked = type == "Product"
                        ? legacyBlockedProducts.Contains(pair.Left.Id)
                            || legacyBlockedProducts.Contains(pair.Right.Id)
                        : pair.Left.LegacySourceId is not null || pair.Right.LegacySourceId is not null;
                    if (blocked) blockedCount++; else candidateCount++;
                    var score = Math.Min(100, pair.Score);
                    rows.Add(new DataQualityRowDto(
                        $"dup:{type}:{pair.Left.Id}:{pair.Right.Id}", "duplicates", "مكررات",
                        type, labelAr,
                        blocked ? "blocked-legacy" : "candidate",
                        blocked ? "موقوف بسبب بيانات قديمة" : "مرشح للدمج",
                        score >= 80 ? "critical" : score >= 50 ? "warning" : "info",
                        score >= 80 ? "عالية" : score >= 50 ? "متوسطة" : "منخفضة",
                        $"{labelAr} مكرر محتمل",
                        blocked
                            ? "الدمج موقوف لحد ما روابط النظام القديم تتراجع، عشان الرصيد/التاريخ ما يرجعش أو يتضاعف. باقي موانع المعاينة تُحسم في شاشة الدمج."
                            : "راجع المعاينة في شاشة دمج المكررات قبل أي دمج؛ التقرير لا يدمج.",
                        pair.Left.Id, pair.Left.NameAr, pair.Left.Code,
                        pair.Right.Id, pair.Right.NameAr, pair.Right.Code,
                        score, pair.Signals.OrderBy(x => x, StringComparer.Ordinal).ToArray(),
                        null, null, null,
                        pair.Left.UpdatedAtUtc > pair.Right.UpdatedAtUtc
                            ? pair.Left.UpdatedAtUtc : pair.Right.UpdatedAtUtc,
                        null,
                        [new R16ActionDto("duplicates", "شاشة دمج المكررات", "/duplicates")]));
                }
            }

            var merges = await db.DuplicateMerges.AsNoTracking()
                .Where(x => x.CreatedAtUtc >= fromUtc && x.CreatedAtUtc < untilUtc)
                .OrderByDescending(x => x.CreatedAtUtc).ThenByDescending(x => x.Id)
                .Take(50_001).ToListAsync(ct);
            R16Bounded(merges.Count, "عمليات الدمج");
            mergedCount = merges.Count;
            var mergeActorIds = merges.Select(x => x.CreatedByUserId).Distinct().ToArray();
            var mergeActors = includeEmployee && mergeActorIds.Length > 0
                ? await db.UserAccounts.AsNoTracking().Where(x => mergeActorIds.Contains(x.Id))
                    .ToDictionaryAsync(x => x.Id, x => x.DisplayName, ct)
                : new Dictionary<Guid, string>();
            foreach (var merge in merges)
            {
                if (entityFilter is not null
                    && !string.Equals(entityFilter, merge.EntityType, StringComparison.OrdinalIgnoreCase))
                    continue;
                var include = merge.EntityType switch
                {
                    "Product" => includeProduct,
                    "Customer" => includeCustomer,
                    _ => includeSupplier,
                };
                rows.Add(new DataQualityRowDto(
                    $"merged:{merge.Id}", "duplicates", "مكررات",
                    merge.EntityType,
                    merge.EntityType switch { "Product" => "صنف", "Customer" => "عميل", _ => "مورد" },
                    "merged", "اندمج في الفترة", "info", "معلومة",
                    "سجل اندمج في سجل آخر",
                    include ? merge.Reason : "التفاصيل محجوبة بالصلاحية.",
                    include ? merge.LoserId : null, include ? "السجل المندمج" : "محجوب بالصلاحية", null,
                    include ? merge.SurvivorId : null, include ? "السجل الباقي" : "محجوب بالصلاحية", null,
                    null, [], null, null, null, merge.CreatedAtUtc,
                    includeEmployee ? mergeActors.GetValueOrDefault(merge.CreatedByUserId) : null,
                    [new R16ActionDto("duplicates", "شاشة دمج المكررات", "/duplicates")]));
            }
        }

        // ---------- catalog (R12 totals, same source) ----------
        var catalog = await CatalogQualityAsync(
            new CatalogQualityRequest(null, null, null, null, "product", "asc", 1, 1),
            permissions, ct);
        if (section is null or "catalog")
        {
            foreach (var issue in catalog.Totals.ByIssue)
                rows.Add(new DataQualityRowDto(
                    $"catalog:{issue.Issue}", "catalog", "جودة الأصناف",
                    "Product", "صنف", issue.Issue, issue.IssueLabelAr,
                    issue.Severity, issue.SeverityLabelAr,
                    issue.IssueLabelAr,
                    "التفاصيل والأصناف في تقرير جودة الأصناف (R12) بنفس الرقم.",
                    null, null, null, null, null, null, null, [],
                    issue.Count, catalog.Totals.ProductCount,
                    catalog.Totals.ProductCount > 0
                        ? Fmt(Math.Round(100m * issue.Count / catalog.Totals.ProductCount, 2)) : null,
                    null, null,
                    [new R16ActionDto("catalog", "تقرير جودة الأصناف",
                        $"/reports/catalog-quality?issue={Uri.EscapeDataString(issue.Issue)}")]));
        }

        // ---------- migration reconciliation ----------
        long migrationEvidence = 0, migrationNeedsReview = 0, migrationUnknown = 0;
        var legacySales = 0; var legacyPurchases = 0; var legacyFinancial = 0;
        var snapshotInfo = await legacyImportReportingReader.ReadReportingSnapshotAsync(ct);
        if (includeMigration)
        {
            legacySales = await db.LegacySalesEvidence.AsNoTracking().CountAsync(ct);
            legacyPurchases = await db.LegacyPurchaseEvidence.AsNoTracking().CountAsync(ct);
            legacyFinancial = snapshotInfo.FinancialEvidenceCount;
            migrationNeedsReview = await db.LegacyImportChanges.AsNoTracking()
                .CountAsync(x => x.ChangeKind == LegacyImportChangeKind.NeedsReview, ct);
            migrationUnknown = await db.LegacyProductMappings.AsNoTracking()
                .CountAsync(x => x.Status != LegacyMappingStatus.Mapped, ct)
                + await db.LegacyCatalogReferenceCandidates.AsNoTracking()
                    .CountAsync(x => x.ReviewState == "UNREVIEWED", ct);
            migrationEvidence = legacySales + legacyPurchases + legacyFinancial
                + await db.LegacyArchiveRows.AsNoTracking().LongCountAsync(ct);
            if (section is null or "migration")
            {
                void MigrationRow(string key, string entity, string entityLabel, string status,
                    string statusLabel, string severity, string severityLabel, string title,
                    string detail, long count, long? denominator, DateTimeOffset? occurred = null) =>
                    rows.Add(new DataQualityRowDto(
                        $"migration:{key}", "migration", "مطابقة البيانات القديمة",
                        entity, entityLabel, status, statusLabel, severity, severityLabel,
                        title, detail, null, null, null, null, null, null, null, [],
                        count, denominator,
                        denominator is > 0 ? Fmt(Math.Round(100m * count / denominator.Value, 2)) : null,
                        occurred, null,
                        [new R16ActionDto("migration", "حالة الاستيراد", "/reports/migration")]));

                var runsByStatus = await db.LegacyImportRuns.AsNoTracking()
                    .GroupBy(x => x.Status).Select(g => new { g.Key, Count = g.Count() }).ToListAsync(ct);
                var runsTotal = runsByStatus.Sum(x => x.Count);
                foreach (var run in runsByStatus)
                    MigrationRow($"run:{run.Key}", "LegacyImportRun", "تشغيل استيراد",
                        run.Key.ToString(), run.Key switch
                        {
                            LegacyImportRunStatus.Completed => "اكتمل",
                            LegacyImportRunStatus.Failed => "فشل",
                            _ => "قيد المعالجة",
                        },
                        run.Key == LegacyImportRunStatus.Failed ? "critical" : "info",
                        run.Key == LegacyImportRunStatus.Failed ? "عالية" : "معلومة",
                        "تشغيلات الاستيراد حسب الحالة",
                        "عدد التشغيلات فقط؛ لا تُعرض أسماء ملفات أو بصمات.", run.Count, runsTotal);
                var refreshByStatus = await db.UnifiedLegacyRefreshExecutions.AsNoTracking()
                    .GroupBy(x => x.Status).Select(g => new { g.Key, Count = g.Count() }).ToListAsync(ct);
                var refreshTotal = refreshByStatus.Sum(x => x.Count);
                foreach (var refresh in refreshByStatus)
                    MigrationRow($"refresh:{refresh.Key}", "UnifiedLegacyRefresh", "تحديث موحد",
                        refresh.Key.ToString(), refresh.Key switch
                        {
                            UnifiedLegacyRefreshStatus.Completed => "اكتمل",
                            UnifiedLegacyRefreshStatus.Failed => "فشل",
                            UnifiedLegacyRefreshStatus.Rejected => "اترفض",
                            _ => "شغال",
                        },
                        refresh.Key is UnifiedLegacyRefreshStatus.Failed
                            or UnifiedLegacyRefreshStatus.Rejected ? "critical" : "info",
                        refresh.Key is UnifiedLegacyRefreshStatus.Failed
                            or UnifiedLegacyRefreshStatus.Rejected ? "عالية" : "معلومة",
                        "التحديث الموحد حسب الحالة", "آخر حالة وآخر نجاح في الإجماليات.",
                        refresh.Count, refreshTotal);
                MigrationRow("baseline", "Baseline", "خط الأساس الحالي",
                    snapshotInfo.HasCurrentBaseline ? "present" : "missing",
                    snapshotInfo.HasCurrentBaseline ? "موجود" : "غير موجود",
                    snapshotInfo.HasCurrentBaseline ? "info" : "warning",
                    snapshotInfo.HasCurrentBaseline ? "معلومة" : "متوسطة",
                    "خط الأساس الحالي للبيانات القديمة",
                    snapshotInfo.HasCurrentBaseline
                        ? $"للقراءة فقط ومتحقق: {(snapshotInfo.CurrentBaselineReadOnlyVerified ? "نعم" : "لا")}."
                        : "لا يوجد خط أساس حالي مسجل.",
                    snapshotInfo.HasCurrentBaseline ? 1 : 0, 1, snapshotInfo.CurrentBaselineCapturedAtUtc);
                var mappings = await db.LegacyProductMappings.AsNoTracking()
                    .GroupBy(x => x.Status).Select(g => new { g.Key, Count = g.Count() }).ToListAsync(ct);
                var mappingsTotal = mappings.Sum(x => x.Count);
                foreach (var mapping in mappings)
                    MigrationRow($"mapping:{mapping.Key}", "LegacyProductMapping", "ربط صنف قديم",
                        mapping.Key.ToString(), mapping.Key switch
                        {
                            LegacyMappingStatus.Mapped => "مربوط",
                            LegacyMappingStatus.PendingReview => "مستني مراجعة",
                            LegacyMappingStatus.Ambiguous => "ملتبس",
                            _ => "مؤجل",
                        },
                        mapping.Key == LegacyMappingStatus.Mapped ? "info" : "warning",
                        mapping.Key == LegacyMappingStatus.Mapped ? "معلومة" : "متوسطة",
                        "ربط الأصناف القديمة حسب الحالة",
                        "غير المربوط يفضل مجهول ولا يُخمّن.", mapping.Count, mappingsTotal);
                var changes = await db.LegacyImportChanges.AsNoTracking()
                    .GroupBy(x => new { x.Domain, x.ChangeKind })
                    .Select(g => new { g.Key.Domain, g.Key.ChangeKind, Count = g.Count() })
                    .ToListAsync(ct);
                var changesTotal = changes.Sum(x => x.Count);
                foreach (var change in changes.OrderBy(x => x.Domain).ThenBy(x => x.ChangeKind))
                    MigrationRow($"change:{change.Domain}:{change.ChangeKind}",
                        change.Domain, "مجال بيانات قديمة",
                        change.ChangeKind.ToString(), change.ChangeKind switch
                        {
                            LegacyImportChangeKind.NeedsReview => "محتاج مراجعة",
                            LegacyImportChangeKind.New => "جديد",
                            LegacyImportChangeKind.Changed => "اتغير",
                            LegacyImportChangeKind.Unchanged => "من غير تغيير",
                            _ => "مش موجود في آخر نسخة",
                        },
                        change.ChangeKind == LegacyImportChangeKind.NeedsReview ? "warning" : "info",
                        change.ChangeKind == LegacyImportChangeKind.NeedsReview ? "متوسطة" : "معلومة",
                        $"تغييرات الاستيراد: {change.Domain}",
                        "عدد سجلات التغيير فقط؛ التفاصيل الخام لا تُعرض.", change.Count, changesTotal);
                var references = await db.LegacyCatalogReferenceCandidates.AsNoTracking()
                    .GroupBy(x => x.ReviewState).Select(g => new { g.Key, Count = g.Count() }).ToListAsync(ct);
                var referencesTotal = references.Sum(x => x.Count);
                foreach (var reference in references)
                    MigrationRow($"reference:{reference.Key}", "LegacyCatalogReference", "مرجع كتالوج قديم",
                        reference.Key, reference.Key == "UNREVIEWED" ? "لسه ما اتراجعش" : reference.Key,
                        reference.Key == "UNREVIEWED" ? "warning" : "info",
                        reference.Key == "UNREVIEWED" ? "متوسطة" : "معلومة",
                        "مراجع الكتالوج القديمة حسب المراجعة", "المجهول يفضل مجهول.",
                        reference.Count, referencesTotal);
                MigrationRow("evidence:sales", "LegacySalesEvidence", "دليل مبيعات قديم",
                    "evidence", "دليل منفصل", "info", "معلومة",
                    "أدلة مبيعات النظام القديم",
                    "دليل تاريخي منفصل؛ لا يدخل مبيعات التشغيل ولا يُفسّر مبلغه/تاريخه من غير إثبات.",
                    legacySales, null);
                MigrationRow("evidence:purchases", "LegacyPurchaseEvidence", "دليل مشتريات قديم",
                    "evidence", "دليل منفصل", "info", "معلومة",
                    "أدلة مشتريات النظام القديم",
                    "دليل تاريخي منفصل؛ لا يدخل مشتريات التشغيل.", legacyPurchases, null);
                MigrationRow("evidence:financial", "LegacyFinancialEvidence", "دليل مالي قديم",
                    "evidence", "دليل منفصل",
                    snapshotInfo.FinancialItemsNeedingReview > 0 ? "warning" : "info",
                    snapshotInfo.FinancialItemsNeedingReview > 0 ? "متوسطة" : "معلومة",
                    "أدلة مالية قديمة",
                    $"محتاج مراجعة في النسخة الحالية: {snapshotInfo.FinancialItemsNeedingReview}. الاتجاه/المعنى غير المثبت يفضل مجهول.",
                    legacyFinancial, null);
                var archiveTables = await db.LegacyArchiveTables.AsNoTracking().CountAsync(ct);
                var archiveRows = await db.LegacyArchiveRows.AsNoTracking().LongCountAsync(ct);
                MigrationRow("archive", "LegacyArchive", "أرشيف قديم", "evidence", "دليل منفصل",
                    "info", "معلومة", "جداول وسطور الأرشيف القديم",
                    $"الجداول: {archiveTables}. المحتوى الخام لا يُعرض في التقرير.",
                    archiveRows, null);
                var identityStaging = await db.LegacyIdentityStaging.AsNoTracking()
                    .GroupBy(x => x.MigrationStatus)
                    .Select(g => new { g.Key, Count = g.Count() }).ToListAsync(ct);
                var identityTotal = identityStaging.Sum(x => x.Count);
                foreach (var staging in identityStaging)
                    MigrationRow($"identity:{staging.Key}", "LegacyIdentity", "هوية قديمة",
                        staging.Key, staging.Key, "info", "معلومة",
                        "هويات قديمة حسب حالة الترحيل",
                        "لا تُستنتج صلاحيات من النظام القديم.", staging.Count, identityTotal);
            }
        }

        // ---------- filter / sort / page ----------
        var filtered = rows.AsEnumerable();
        if (entityFilter is not null)
            filtered = filtered.Where(x => string.Equals(x.EntityType, entityFilter,
                StringComparison.OrdinalIgnoreCase));
        if (statusFilter is not null)
            filtered = filtered.Where(x => string.Equals(x.Status, statusFilter,
                StringComparison.OrdinalIgnoreCase));
        if (search is not null)
            filtered = filtered.Where(x =>
                x.TitleAr.Contains(search, StringComparison.OrdinalIgnoreCase)
                || x.DetailAr.Contains(search, StringComparison.OrdinalIgnoreCase)
                || x.StatusLabelAr.Contains(search, StringComparison.OrdinalIgnoreCase)
                || (x.LeftName?.Contains(search, StringComparison.OrdinalIgnoreCase) ?? false)
                || (x.RightName?.Contains(search, StringComparison.OrdinalIgnoreCase) ?? false)
                || (x.LeftCode?.Contains(search, StringComparison.OrdinalIgnoreCase) ?? false)
                || (x.RightCode?.Contains(search, StringComparison.OrdinalIgnoreCase) ?? false));
        var list = filtered.ToList();
        int SeverityRank(DataQualityRowDto x) => x.Severity switch
        { "critical" => 3, "warning" => 2, _ => 1 };
        var sorted = (sort switch
        {
            "score" => descending ? list.OrderByDescending(x => x.Score ?? -1)
                : list.OrderBy(x => x.Score ?? -1),
            "count" => descending ? list.OrderByDescending(x => x.Count ?? -1)
                : list.OrderBy(x => x.Count ?? -1),
            "severity" => descending ? list.OrderByDescending(SeverityRank)
                : list.OrderBy(SeverityRank),
            "title" => descending ? list.OrderByDescending(x => x.TitleAr, StringComparer.Ordinal)
                : list.OrderBy(x => x.TitleAr, StringComparer.Ordinal),
            _ => descending
                ? list.OrderByDescending(x => x.OccurredAtUtc ?? DateTimeOffset.MinValue)
                : list.OrderBy(x => x.OccurredAtUtc ?? DateTimeOffset.MinValue),
        }).ThenBy(x => x.RowKey, StringComparer.Ordinal).ToArray();

        var totals = new DataQualityTotalsDto(
            sorted.Length, candidateCount, blockedCount, mergedCount,
            catalog.Totals.IssueCount, catalog.Totals.CriticalCount, catalog.Totals.ProductCount,
            migrationEvidence, migrationNeedsReview, migrationUnknown,
            legacySales, legacyPurchases, legacyFinancial,
            includeMigration && snapshotInfo.HasCurrentBaseline,
            includeMigration ? snapshotInfo.LatestRefreshStatus : null,
            includeMigration ? snapshotInfo.LastSuccessfulRefreshUtc : null);
        var response = new DataQualityResponse(
            from, to, pharmacyCalendar.TimeZoneId,
            pharmacyCalendar.GetBusinessDate(clock.UtcNow),
            "المرشحون الحاليون بنفس إشارات شاشة الدمج، والمندمج في الفترة، وجودة الأصناف من R12 بنفس الرقم، "
            + "وأدلة النظام القديم منفصلة ومجهولها معلن ولا تدخل أرقام التشغيل.",
            sorted.Skip((request.Page - 1) * request.PageSize).Take(request.PageSize).ToArray(),
            request.Page, request.PageSize, sorted.Length, totals,
            includeProduct, includeCustomer, includeSupplier, includeMigration, includeEmployee,
            clock.UtcNow);
        if (snapshot is not null) await snapshot.CommitAsync(ct);
        return response;
    }

    private async Task<List<R16Seed>> ProductSeedsR16Async(CancellationToken ct)
    {
        var products = await db.CatalogProducts.AsNoTracking()
            .OrderByDescending(x => x.UpdatedAtUtc).Take(5000).ToListAsync(ct);
        var ids = products.Select(x => x.Id).ToArray();
        var identifiers = ids.Length == 0 ? [] : await db.ProductIdentifiers.AsNoTracking()
            .Where(x => ids.Contains(x.CatalogProductId)
                && x.ReviewState != "REJECTED" && x.ReviewState != "COLLISION")
            .ToListAsync(ct);
        return products.Select(product =>
        {
            var own = identifiers.Where(x => x.CatalogProductId == product.Id).ToList();
            var code = own.FirstOrDefault(x => x.Kind == "ProductCode" || x.Kind == "InternalCode")?.RawValue;
            var keys = R16NameKeys(product.NameAr, product.NameEn);
            if (!string.IsNullOrWhiteSpace(product.ScientificNameCandidate))
                keys.Add(($"scientific:{DuplicateCleanupService.NormalizeName(product.ScientificNameCandidate)}",
                    "نفس الاسم العلمي المرشح", 40));
            keys.AddRange(own.Select(x => ($"identifier:{x.Kind}:{x.NormalizedValue}",
                "نفس الباركود/الكود", 100)));
            return new R16Seed(product.Id, code, product.NameAr, product.LegacySourceId,
                product.UpdatedAtUtc, keys);
        }).ToList();
    }

    private async Task<List<R16Seed>> CustomerSeedsR16Async(CancellationToken ct)
    {
        var rows = await db.Customers.AsNoTracking()
            .OrderByDescending(x => x.UpdatedAtUtc).Take(5000).ToListAsync(ct);
        return rows.Select(row =>
        {
            var keys = R16NameKeys(row.NameAr, row.NameEn);
            foreach (var phone in new[] { row.Phone, row.Mobile, row.Telephone })
            {
                var normalized = DuplicateCleanupService.NormalizePhone(phone);
                if (normalized.Length >= 7) keys.Add(($"phone:{normalized}", "نفس رقم التليفون", 70));
            }
            return new R16Seed(row.Id, row.Code, row.NameAr, row.LegacySourceId, row.UpdatedAtUtc, keys);
        }).ToList();
    }

    private async Task<List<R16Seed>> SupplierSeedsR16Async(CancellationToken ct)
    {
        var rows = await db.Suppliers.AsNoTracking()
            .OrderByDescending(x => x.UpdatedAtUtc).Take(5000).ToListAsync(ct);
        return rows.Select(row =>
        {
            var keys = R16NameKeys(row.NameAr, row.NameEn);
            foreach (var phone in new[] { row.Phone, row.Mobile, row.Telephone })
            {
                var normalized = DuplicateCleanupService.NormalizePhone(phone);
                if (normalized.Length >= 7) keys.Add(($"phone:{normalized}", "نفس رقم التليفون", 70));
            }
            if (!string.IsNullOrWhiteSpace(row.CompanyCode))
                keys.Add(($"company:{row.CompanyCode.Trim().ToUpperInvariant()}",
                    "نفس كود الشركة", 80));
            return new R16Seed(row.Id, row.Code, row.NameAr, row.LegacySourceId, row.UpdatedAtUtc, keys);
        }).ToList();
    }
}
