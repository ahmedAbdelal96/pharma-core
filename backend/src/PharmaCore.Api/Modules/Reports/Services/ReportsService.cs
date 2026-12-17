using System.Globalization;
using System.Data;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using PharmaCore.Api.Common.Pagination;
using PharmaCore.Api.Common.Exceptions;
using PharmaCore.Api.Common.Time;
using PharmaCore.Api.Infrastructure.Database;
using PharmaCore.Api.Modules.CashFinancial.Entities;
using PharmaCore.Api.Modules.Inventory.Entities;
using PharmaCore.Api.Modules.Reports.DTOs;
using PharmaCore.Api.Modules.Reports.Interfaces;
using PharmaCore.Api.Modules.Reports.Entities;
using PharmaCore.Api.Modules.Sales.Entities;
using PharmaCore.Api.Modules.SuppliersPurchases.Entities;

namespace PharmaCore.Api.Modules.Reports.Services;

/// <summary>Read-only PostgreSQL projection over owning-module facts. Never posts or mutates business records.</summary>
public sealed class ReportsService(PharmaCoreDbContext db, IClock clock, IPharmacyCalendar pharmacyCalendar) : IReportsService
{
    private static readonly JsonSerializerOptions PreferenceJsonOptions = new(JsonSerializerDefaults.Web);

    private sealed record PersistedPreferences(string[] FavoriteReportIds, string[] RecentReportIds, SavedReportViewRequest[] SavedViews, Dictionary<string, string[]>? DefaultColumnsByReport = null);

    public async Task<ReportPreferencesResponse> GetUserPreferencesAsync(Guid userId, ISet<string> permissions, CancellationToken ct)
    {
        var entity = await db.UserReportPreferences.AsNoTracking().Where(item => item.UserId == userId)
            .Select(item => new { item.PreferencesJson, item.UpdatedAtUtc, Token = EF.Property<uint>(item, "xmin") }).SingleOrDefaultAsync(ct);
        if (entity is null) return new([], [], [], 0, clock.UtcNow, new Dictionary<string, IReadOnlyList<string>>());
        var saved = JsonSerializer.Deserialize<PersistedPreferences>(entity.PreferencesJson, PreferenceJsonOptions) ?? new([], [], []);
        bool Allowed(string id) => ReportRegistry.CanAccess(id, permissions);
        var favorites = saved.FavoriteReportIds.Where(Allowed).Distinct(StringComparer.Ordinal).Take(20).ToArray();
        var recent = saved.RecentReportIds.Where(Allowed).Distinct(StringComparer.Ordinal).Take(8).ToArray();
        var views = saved.SavedViews.Where(view => Allowed(view.ReportId) && ReportRegistry.CanAccess(view.ReportId, view.DefinitionVersion, permissions))
            .Where(view => view.Filters.Keys.All(key => ReportRegistry.CanUseFilter(view.ReportId, key, permissions)) && view.VisibleColumns.All(column => ReportRegistry.CanUseColumn(view.ReportId, column, permissions)))
            .Take(20).ToArray();
        var defaults = (saved.DefaultColumnsByReport ?? []).Where(pair => Allowed(pair.Key))
            .Select(pair => new KeyValuePair<string, IReadOnlyList<string>>(pair.Key, pair.Value.Where(column => ReportRegistry.CanUseColumn(pair.Key, column, permissions)).Distinct(StringComparer.Ordinal).ToArray()))
            .Where(pair => pair.Value.Count > 0).ToDictionary(pair => pair.Key, pair => pair.Value, StringComparer.Ordinal);
        return new(favorites, recent, views, entity.Token, entity.UpdatedAtUtc, defaults);
    }

    public async Task<ReportPreferencesResponse> UpdateUserPreferencesAsync(Guid userId, ISet<string> permissions, ReportPreferencesRequest request, CancellationToken ct)
    {
        if (request.FavoriteReportIds is null || request.RecentReportIds is null || request.SavedViews is null)
            throw InvalidField("preferences", "راجع إعدادات التقارير وحاول تاني.");
        if (request.FavoriteReportIds.Count > 20 || request.RecentReportIds.Count > 8 || request.SavedViews.Count > 20)
            throw InvalidField("preferences", "الحد الأقصى 20 مفضلة و8 تقارير حديثة و20 عرض محفوظ.");
        var favorites = NormalizeReportIds(request.FavoriteReportIds, permissions, "favoriteReportIds");
        var recent = NormalizeReportIds(request.RecentReportIds, permissions, "recentReportIds");
        var views = request.SavedViews.Select(view => NormalizeView(view, permissions)).ToArray();
        if (views.Select(view => view.Id).Distinct().Count() != views.Length) throw InvalidField("savedViews", "معرفات العروض المحفوظة لازم تكون مختلفة.");
        var defaults = NormalizeDefaultColumns(request.DefaultColumnsByReport, permissions);
        var json = JsonSerializer.Serialize(new PersistedPreferences(favorites, recent, views, defaults), PreferenceJsonOptions);
        if (json.Length > 24_000) throw InvalidField("preferences", "حجم إعدادات التقارير أكبر من الحد المسموح.");

        var entity = await db.UserReportPreferences.SingleOrDefaultAsync(item => item.UserId == userId, ct);
        if (entity is null)
        {
            if (request.ConcurrencyToken != 0) throw new ApplicationConflictException("تم حفظ إعدادات التقارير من جهاز آخر. حدّث الصفحة ثم حاول مرة أخرى.");
            entity = new UserReportPreferences { UserId = userId, PreferencesJson = json, UpdatedAtUtc = clock.UtcNow };
            db.UserReportPreferences.Add(entity);
        }
        else
        {
            var currentToken = db.Entry(entity).Property<uint>("xmin").CurrentValue;
            if (request.ConcurrencyToken == 0 || currentToken != request.ConcurrencyToken) throw new ApplicationConflictException("تم تعديل إعدادات التقارير من جهاز آخر. حدّثها ثم حاول مرة أخرى.");
            db.Entry(entity).Property<uint>("xmin").OriginalValue = request.ConcurrencyToken;
            entity.PreferencesJson = json;
            entity.UpdatedAtUtc = clock.UtcNow;
        }
        try { await db.SaveChangesAsync(ct); }
        catch (DbUpdateConcurrencyException) { throw new ApplicationConflictException("تم تعديل إعدادات التقارير من جهاز آخر. حدّثها ثم حاول مرة أخرى."); }
        var token = db.Entry(entity).Property<uint>("xmin").CurrentValue;
        return new(favorites, recent, views, token, entity.UpdatedAtUtc, defaults.ToDictionary(pair => pair.Key, pair => (IReadOnlyList<string>)pair.Value, StringComparer.Ordinal));
    }

    public async Task<HistoricalSalesCoverageResponse> HistoricalSalesCoverageAsync(CancellationToken ct)
    {
        var dates = await db.LegacySalesEvidence.AsNoTracking()
            .Where(item => (item.SourceTable == "Sales_header" || item.SourceTable == "Back_sales_header") && item.SourceInsertedAt.HasValue)
            .GroupBy(_ => 1)
            .Select(group => new { First = group.Min(item => item.SourceInsertedAt), Last = group.Max(item => item.SourceInsertedAt), Count = group.Count() })
            .SingleOrDefaultAsync(ct);
        if (dates is null) return new(null, null, 0);
        var first = dates.First.HasValue ? pharmacyCalendar.GetBusinessDate(dates.First.Value) : (DateOnly?)null;
        var last = dates.Last.HasValue ? pharmacyCalendar.GetBusinessDate(dates.Last.Value) : (DateOnly?)null;
        return new(first, last, dates.Count);
    }

    private static string[] NormalizeReportIds(IReadOnlyList<string> values, ISet<string> permissions, string field)
    {
        var ids = values.Select(value => value?.Trim() ?? "").Distinct(StringComparer.Ordinal).ToArray();
        if (ids.Any(id => !ReportRegistry.CanAccess(id, permissions))) throw InvalidField(field, "في تقارير غير متاحة للصلاحيات الحالية.");
        return ids;
    }

    private static Dictionary<string, string[]> NormalizeDefaultColumns(IReadOnlyDictionary<string, IReadOnlyList<string>>? values, ISet<string> permissions)
    {
        if (values is null) return new(StringComparer.Ordinal);
        if (values.Count > 10) throw InvalidField("defaultColumnsByReport", "عدد تقارير إعدادات الأعمدة أكبر من الحد المسموح.");
        var result = new Dictionary<string, string[]>(StringComparer.Ordinal);
        foreach (var (reportId, columns) in values)
        {
            if (!ReportRegistry.CanAccess(reportId, permissions) || columns is null || columns.Count is < 1 or > 20)
                throw InvalidField("defaultColumnsByReport", "إعداد الأعمدة يحتوي على تقرير غير متاح أو قائمة غير صالحة.");
            var normalized = columns.Distinct(StringComparer.Ordinal).ToArray();
            if (normalized.Length != columns.Count || normalized.Any(column => !ReportRegistry.CanUseColumn(reportId, column, permissions)))
                throw InvalidField("defaultColumnsByReport", "إعداد الأعمدة يحتوي على أعمدة غير متاحة.");
            result.Add(reportId, normalized);
        }
        return result;
    }

    private static SavedReportViewRequest NormalizeView(SavedReportViewRequest view, ISet<string> permissions)
    {
        var name = view.Name?.Trim() ?? "";
        if (view.Id == Guid.Empty || name.Length is < 1 or > 60 || !ReportRegistry.CanAccess(view.ReportId, view.DefinitionVersion, permissions))
            throw InvalidField("savedViews", "اسم التقرير أو نسخته أو صلاحيات الوصول غير صالحة.");
        if (view.Filters is null || view.Filters.Count > 20 || view.Filters.Any(item => !ReportRegistry.CanUseFilter(view.ReportId, item.Key, permissions) || item.Value is null || item.Value.Length > 120))
            throw InvalidField("savedViews", "الفلاتر المحفوظة غير صالحة أو تحتوي على بيانات زيادة.");
        if (view.VisibleColumns is null || view.VisibleColumns.Count > 20 || view.VisibleColumns.Distinct(StringComparer.Ordinal).Count() != view.VisibleColumns.Count || view.VisibleColumns.Any(column => !ReportRegistry.CanUseColumn(view.ReportId, column, permissions)))
            throw InvalidField("savedViews", "الأعمدة المحفوظة غير صالحة.");
        return view with { Name = name, Filters = new Dictionary<string, string>(view.Filters, StringComparer.Ordinal), VisibleColumns = view.VisibleColumns.ToArray() };
    }

    public Task<IReadOnlyList<ReportDefinitionResponse>> CatalogAsync(ISet<string> permissions, CancellationToken ct)
    {
        ct.ThrowIfCancellationRequested();
        return Task.FromResult(ReportRegistry.GetAuthorized(permissions));
    }

    public async Task<IReadOnlyList<ReportStoreOption>> StoreOptionsAsync(CancellationToken ct) =>
        await db.StoreLocations.AsNoTracking().Where(store => store.Lifecycle == StoreLocationLifecycle.Active)
            .OrderByDescending(store => store.IsPrimary).ThenBy(store => store.NameAr)
            .Select(store => new ReportStoreOption(store.Id, store.NameAr, store.IsPrimary)).ToListAsync(ct);

    public async Task<IReadOnlyList<ReportCustomerOption>> CustomerOptionsAsync(string? search, Guid? selectedId, int limit, CancellationToken ct)
    {
        var take = Math.Clamp(limit, 1, 30);
        var query = db.Customers.AsNoTracking().Where(customer => customer.IsActive);
        var normalized = NormalizeSearch(search);
        if (normalized is not null)
        {
            var pattern = $"%{EscapeLike(normalized)}%";
            query = query.Where(customer => EF.Functions.ILike(customer.NameAr, pattern, "\\") || EF.Functions.ILike(customer.Code, pattern, "\\"));
        }
        return await query.OrderByDescending(customer => selectedId.HasValue && customer.Id == selectedId.Value).ThenBy(customer => customer.NameAr).ThenBy(customer => customer.Id)
            .Take(take).Select(customer => new ReportCustomerOption(customer.Id, customer.NameAr, customer.Code)).ToListAsync(ct);
    }

    public async Task<SalesAnalysisResponse> SalesAnalysisAsync(SalesAnalysisRequest request, CancellationToken ct, bool includeCustomerDetails = false)
    {
        await using var snapshot = db.Database.CurrentTransaction is null ? await db.Database.BeginTransactionAsync(IsolationLevel.RepeatableRead, ct) : null;
        var (fromDate, toDate, startUtc, endUtc) = ResolvePeriod(request.From, request.To);
        var page = new PageRequest(request.Page, request.PageSize);
        var query = from sale in db.SaleDocuments.AsNoTracking()
                    join store in db.StoreLocations.AsNoTracking() on sale.StoreLocationId equals store.Id
                    join customerRow in db.Customers.AsNoTracking() on sale.CustomerId equals customerRow.Id into customers
                    from customer in customers.DefaultIfEmpty()
                    where sale.Status == SaleDocumentStatus.Posted && sale.PostedAtUtc >= startUtc && sale.PostedAtUtc < endUtc
                    select new { Sale = sale, Store = store, Customer = customer };
        if (request.StoreId.HasValue) query = query.Where(x => x.Sale.StoreLocationId == request.StoreId.Value);
        if (request.CustomerId.HasValue) query = query.Where(x => x.Sale.CustomerId == request.CustomerId.Value);
        var search = NormalizeSearch(request.Search);
        if (search is not null)
        {
            var pattern = $"%{EscapeLike(search)}%";
            query = query.Where(x => EF.Functions.ILike(x.Sale.DocumentNumber.ToString(), pattern, "\\")
                || (includeCustomerDetails && x.Customer != null && EF.Functions.ILike(x.Customer.NameAr, pattern, "\\"))
                || db.SaleLines.Any(line => line.SaleDocumentId == x.Sale.Id && EF.Functions.ILike(line.ProductNameArSnapshot, pattern, "\\")));
        }
        var totalCount = await query.CountAsync(ct);
        var total = await query.Select(x => (decimal?)x.Sale.Total).SumAsync(ct) ?? 0m;
        var grouping = (request.GroupBy ?? "day").Trim().ToLowerInvariant();
        if (grouping is not ("day" or "week" or "month")) throw InvalidField("groupBy", "اختار تجميع يومي أو أسبوعي أو شهري.");
        var periodDays = toDate.DayNumber - fromDate.DayNumber + 1;
        var previousFrom = pharmacyCalendar.GetStartOfBusinessDateUtc(fromDate.AddDays(-periodDays));
        var previousQuery = from sale in db.SaleDocuments.AsNoTracking()
                            join customerRow in db.Customers.AsNoTracking() on sale.CustomerId equals customerRow.Id into customerRows
                            from customer in customerRows.DefaultIfEmpty()
                            where sale.Status == SaleDocumentStatus.Posted && sale.PostedAtUtc >= previousFrom && sale.PostedAtUtc < startUtc
                            select new { Sale = sale, Customer = customer };
        if (request.StoreId.HasValue) previousQuery = previousQuery.Where(x => x.Sale.StoreLocationId == request.StoreId.Value);
        if (request.CustomerId.HasValue) previousQuery = previousQuery.Where(x => x.Sale.CustomerId == request.CustomerId.Value);
        if (search is not null)
        {
            var previousPattern = $"%{EscapeLike(search)}%";
            previousQuery = previousQuery.Where(x => EF.Functions.ILike(x.Sale.DocumentNumber.ToString(), previousPattern, "\\")
                || (includeCustomerDetails && x.Customer != null && EF.Functions.ILike(x.Customer.NameAr, previousPattern, "\\"))
                || db.SaleLines.Any(line => line.SaleDocumentId == x.Sale.Id && EF.Functions.ILike(line.ProductNameArSnapshot, previousPattern, "\\")));
        }
        var previousSummary = await previousQuery.GroupBy(_ => 1).Select(group => new { Count = group.Count(), Value = group.Sum(x => x.Sale.Total) }).SingleOrDefaultAsync(ct);
        var previousCount = previousSummary?.Count ?? 0;
        var previousValue = previousSummary?.Value ?? 0m;
        var searchText = search ?? "";
        var storeText = request.StoreId?.ToString("D") ?? "";
        var customerText = request.CustomerId?.ToString("D") ?? "";
        var dailyRows = await db.Database.SqlQuery<ReportDailyAggregateProjection>($"""
            SELECT (s.posted_at_utc AT TIME ZONE {pharmacyCalendar.PostgreSqlTimeZoneId})::date AS "Day",
                   count(*)::int AS "Count", coalesce(sum(s.total), 0)::numeric AS "Value"
            FROM sale_documents s
            WHERE s.status = 'Posted' AND s.posted_at_utc >= {startUtc} AND s.posted_at_utc < {endUtc}
              AND (NULLIF({storeText}, '') IS NULL OR s.store_location_id = CAST(NULLIF({storeText}, '') AS uuid))
              AND (NULLIF({customerText}, '') IS NULL OR s.customer_id = CAST(NULLIF({customerText}, '') AS uuid))
              AND (NULLIF({searchText}, '') IS NULL
                   OR strpos(lower(s.document_number::text), lower({searchText})) > 0
                   OR ({includeCustomerDetails} AND EXISTS (SELECT 1 FROM customers c WHERE c.id = s.customer_id AND strpos(lower(c.name_ar), lower({searchText})) > 0))
                   OR EXISTS (SELECT 1 FROM sale_lines l WHERE l.sale_document_id = s.id AND strpos(lower(l.product_name_ar_snapshot), lower({searchText})) > 0))
            GROUP BY "Day" ORDER BY "Day"
            """).ToListAsync(ct);
        var groupedDays = dailyRows.GroupBy(row => grouping switch
            {
                "week" => row.Day.AddDays(-(((int)row.Day.DayOfWeek + 6) % 7)),
                "month" => new DateOnly(row.Day.Year, row.Day.Month, 1),
                _ => row.Day
            }).OrderBy(group => group.Key).Select(group => (Day: group.Key, Count: group.Sum(row => row.Count), Value: group.Sum(row => row.Value))).ToArray();
        var dailyPeak = groupedDays.Select(row => row.Value).DefaultIfEmpty(0m).Max();
        var dailyTotals = groupedDays.Select(row => new ReportDailySalesPoint(row.Day, row.Count, Fmt(row.Value), dailyPeak == 0 ? 0 : (int)Math.Round(row.Value * 100m / dailyPeak, MidpointRounding.AwayFromZero))).ToArray();
        var descending = string.Equals(request.SortDirection, "desc", StringComparison.OrdinalIgnoreCase);
        var sortBy = request.SortBy?.Trim().ToLowerInvariant();
        if (!includeCustomerDetails && sortBy == "customer") throw InvalidField("sortBy", "ترتيب العميل يحتاج صلاحية عرض العملاء.");
        var ordered = sortBy switch
        {
            "number" => descending ? query.OrderByDescending(x => x.Sale.DocumentNumber).ThenBy(x => x.Sale.Id) : query.OrderBy(x => x.Sale.DocumentNumber).ThenBy(x => x.Sale.Id),
            "total" => descending ? query.OrderByDescending(x => x.Sale.Total).ThenBy(x => x.Sale.Id) : query.OrderBy(x => x.Sale.Total).ThenBy(x => x.Sale.Id),
            "customer" => descending ? query.OrderByDescending(x => x.Customer == null ? "" : x.Customer.NameAr).ThenBy(x => x.Sale.Id) : query.OrderBy(x => x.Customer == null ? "" : x.Customer.NameAr).ThenBy(x => x.Sale.Id),
            _ => descending ? query.OrderByDescending(x => x.Sale.PostedAtUtc).ThenByDescending(x => x.Sale.Id) : query.OrderBy(x => x.Sale.PostedAtUtc).ThenBy(x => x.Sale.Id)
        };
        var rows = await ordered.Skip(page.Skip).Take(page.PageSize).Select(x => new { x.Sale.Id, x.Sale.DocumentNumber, x.Sale.PostedAtUtc, x.Sale.StoreLocationId, StoreName = x.Store.NameAr, CustomerId = includeCustomerDetails ? x.Sale.CustomerId : null, CustomerName = includeCustomerDetails ? (x.Customer == null ? "بيع نقدي" : x.Customer.NameAr) : (x.Sale.CustomerId == null ? "بيع نقدي" : "عميل مسجل"), x.Sale.TotalText, x.Sale.Currency, LineCount = db.SaleLines.Count(line => line.SaleDocumentId == x.Sale.Id) })
            .ToListAsync(ct);
        var items = rows.Select(x => new SalesAnalysisRow(x.Id, x.DocumentNumber, x.PostedAtUtc, x.StoreLocationId, x.StoreName, x.CustomerId, x.CustomerName, x.LineCount, x.TotalText, x.Currency)).ToArray();
        await (snapshot?.CommitAsync(ct) ?? Task.CompletedTask);
        return new(fromDate, toDate, items, page.Page, page.PageSize, totalCount, Fmt(total), previousCount, Fmt(previousValue),
            PercentChange(totalCount, previousCount), PercentChange(total, previousValue), grouping, dailyTotals,
            Fmt(dailyTotals.Select(point => decimal.TryParse(point.ValueText, NumberStyles.AllowDecimalPoint, CultureInfo.InvariantCulture, out var amount) ? amount : 0m).DefaultIfEmpty(0m).Max()), "OPERATIONAL_POSTED", clock.UtcNow);
    }

    public async Task<StockAvailabilityResponse> StockAvailabilityAsync(StockAvailabilityRequest request, CancellationToken ct)
    {
        await using var snapshot = db.Database.CurrentTransaction is null ? await db.Database.BeginTransactionAsync(IsolationLevel.RepeatableRead, ct) : null;
        var page = new PageRequest(request.Page, request.PageSize);
        var query = from balance in db.StockBalances.AsNoTracking()
                    join identity in db.StockIdentities.AsNoTracking() on balance.StockIdentityId equals identity.Id
                    join product in db.CatalogProducts.AsNoTracking() on identity.CatalogProductId equals product.Id
                    join store in db.StoreLocations.AsNoTracking() on identity.StoreLocationId equals store.Id
                    join unit in db.UnitDefinitions.AsNoTracking() on identity.UnitDefinitionId equals unit.Id
                    select new { Balance = balance, Identity = identity, Product = product, Store = store, Unit = unit };
        if (request.StoreId.HasValue) query = query.Where(x => x.Identity.StoreLocationId == request.StoreId.Value);
        var search = NormalizeSearch(request.Search);
        if (search is not null)
        {
            var pattern = $"%{EscapeLike(search)}%";
            query = query.Where(x => EF.Functions.ILike(x.Product.NameAr, pattern, "\\")
                || (x.Product.NameEn != null && EF.Functions.ILike(x.Product.NameEn, pattern, "\\"))
                || db.ProductIdentifiers.Any(identifier => identifier.CatalogProductId == x.Product.Id && EF.Functions.ILike(identifier.NormalizedValue, pattern, "\\")));
        }
        if (!string.IsNullOrWhiteSpace(request.Status))
        {
            if (!Enum.TryParse<InventoryStockStatus>(request.Status, true, out var status)) throw InvalidField("status", "حالة الرصيد غير معروفة.");
            query = query.Where(x => x.Balance.Status == status);
        }
        if (request.ExpiringAfter.HasValue && request.ExpiringBefore.HasValue && request.ExpiringAfter.Value > request.ExpiringBefore.Value) throw InvalidField("expiry", "فترة الصلاحية لازم تكون صحيحة.");
        if (request.ExpiringAfter.HasValue) query = query.Where(x => x.Identity.ExpiryDate != null && x.Identity.ExpiryDate >= request.ExpiringAfter.Value);
        if (request.ExpiringBefore.HasValue) query = query.Where(x => x.Identity.ExpiryDate != null && x.Identity.ExpiryDate <= request.ExpiringBefore.Value);
        var totalCount = await query.CountAsync(ct);
        var available = await query.CountAsync(x => x.Balance.Status == InventoryStockStatus.Available, ct);
        var zero = await query.CountAsync(x => x.Balance.Status == InventoryStockStatus.EstablishedZero, ct);
        var notEstablished = await query.CountAsync(x => x.Balance.Status == InventoryStockStatus.NotEstablished, ct);
        var descending = string.Equals(request.SortDirection, "desc", StringComparison.OrdinalIgnoreCase);
        var ordered = request.SortBy?.Trim().ToLowerInvariant() switch
        {
            "quantity" => descending ? query.OrderByDescending(x => x.Balance.Quantity).ThenBy(x => x.Identity.Id) : query.OrderBy(x => x.Balance.Quantity).ThenBy(x => x.Identity.Id),
            "expiry" => descending ? query.OrderByDescending(x => x.Identity.ExpiryDate).ThenBy(x => x.Identity.Id) : query.OrderBy(x => x.Identity.ExpiryDate).ThenBy(x => x.Identity.Id),
            _ => descending ? query.OrderByDescending(x => x.Product.NameAr).ThenBy(x => x.Identity.Id) : query.OrderBy(x => x.Product.NameAr).ThenBy(x => x.Identity.Id)
        };
        var items = await ordered.Skip(page.Skip).Take(page.PageSize).Select(x => new StockAvailabilityRow(x.Product.Id, x.Product.NameAr, x.Store.Id, x.Store.NameAr, x.Unit.Id, x.Unit.NameAr,
            x.Balance.Quantity == null ? null : x.Balance.Quantity.Value.ToString(), x.Balance.ExactQuantityNumerator, x.Balance.ExactQuantityDenominator,
            x.Identity.ExpiryDate, x.Identity.BatchIdentityStatus.ToString(), x.Balance.Status.ToString(), x.Balance.EvidenceSource)).ToListAsync(ct);
        await (snapshot?.CommitAsync(ct) ?? Task.CompletedTask);
        return new(items, page.Page, page.PageSize, totalCount, available, zero, notEstablished, clock.UtcNow);
    }

    public async Task<HistoricalSalesResponse> HistoricalSalesAsync(HistoricalSalesRequest request, CancellationToken ct)
    {
        await using var snapshot = db.Database.CurrentTransaction is null ? await db.Database.BeginTransactionAsync(IsolationLevel.RepeatableRead, ct) : null;
        var page = new PageRequest(request.Page, request.PageSize);
        var query = db.LegacySalesEvidence.AsNoTracking().Where(x => x.SourceTable == "Sales_header" || x.SourceTable == "Back_sales_header");
        if (!string.IsNullOrWhiteSpace(request.SourceTable))
        {
            if (request.SourceTable is not ("Sales_header" or "Back_sales_header")) throw InvalidField("sourceTable", "اختر فواتير البيع أو مرتجعات البيع القديمة.");
            query = query.Where(x => x.SourceTable == request.SourceTable);
        }
        if (request.InsertedFrom.HasValue) query = query.Where(x => x.SourceInsertedAt >= pharmacyCalendar.GetStartOfBusinessDateUtc(request.InsertedFrom.Value));
        if (request.InsertedTo.HasValue) query = query.Where(x => x.SourceInsertedAt < pharmacyCalendar.GetStartOfBusinessDateUtc(request.InsertedTo.Value.AddDays(1)));
        if (request.InsertedFrom.HasValue && request.InsertedTo.HasValue && request.InsertedTo.Value < request.InsertedFrom.Value) throw InvalidField("period", "الفترة لازم تكون صحيحة.");
        if (request.CustomerId.HasValue) query = query.Where(x => x.CustomerId == request.CustomerId.Value);
        if (request.StoreId.HasValue) query = query.Where(x => x.StoreLocationId == request.StoreId.Value);
        if (request.ProductId.HasValue) query = query.Where(x => x.Lines.Any(line => line.CatalogProductId == request.ProductId.Value));
        var search = NormalizeSearch(request.Search);
        if (search is not null) query = query.Where(x => x.SourceRecordId.Contains(search) || (x.SourceDocumentNumber != null && x.SourceDocumentNumber.Contains(search)) || (x.CashierSourceId != null && x.CashierSourceId.Contains(search)) || (x.InsertActorSourceId != null && x.InsertActorSourceId.Contains(search)) || x.Lines.Any(line => line.CatalogProductId.HasValue && db.CatalogProducts.Any(p => p.Id == line.CatalogProductId && p.NameAr.Contains(search))));
        var totalCount = await query.CountAsync(ct);
        var matchedHeaderIds = query.Select(x => x.Id);
        var lineSummary = await db.LegacySalesLineEvidence.AsNoTracking()
            .Where(line => matchedHeaderIds.Contains(line.DocumentId))
            .GroupBy(_ => 1)
            .Select(group => new { Total = group.Count(), Mapped = group.Count(line => line.CatalogProductId.HasValue) })
            .SingleOrDefaultAsync(ct);
        var totalLines = lineSummary?.Total ?? 0;
        var mappedLines = lineSummary?.Mapped ?? 0;
        var descending = string.Equals(request.SortDirection, "desc", StringComparison.OrdinalIgnoreCase);
        var ordered = request.SortBy?.Trim().ToLowerInvariant() switch
        {
            "source" => descending ? query.OrderByDescending(x => x.SourceRecordId).ThenBy(x => x.Id) : query.OrderBy(x => x.SourceRecordId).ThenBy(x => x.Id),
            _ => descending ? query.OrderByDescending(x => x.SourceInsertedAt).ThenByDescending(x => x.Id) : query.OrderBy(x => x.SourceInsertedAt).ThenBy(x => x.Id)
        };
        var raw = await ordered.Skip(page.Skip).Take(page.PageSize).Select(x => new { x.Id, x.SourceTable, x.SourceRecordId, x.SourceDocumentNumber, x.SourceDocumentDate, x.SourceInsertedAt, x.CustomerAttribution, x.CustomerId, CustomerName = db.Customers.Where(c => c.Id == x.CustomerId).Select(c => c.NameAr).FirstOrDefault(), x.StoreLocationId, StoreName = db.StoreLocations.Where(s => s.Id == x.StoreLocationId).Select(s => s.NameAr).FirstOrDefault(), LineCount = x.Lines.Count(), Mapped = x.Lines.Count(l => l.CatalogProductId.HasValue), x.CashierSourceId, CashierEmployeeLinked = x.CashierEmployeeId.HasValue, x.InsertActorSourceId, InsertActorEmployeeLinked = x.InsertActorEmployeeId.HasValue }).ToListAsync(ct);
        var items = raw.Select(x => new HistoricalSalesRow(x.Id, x.SourceTable, x.SourceRecordId, x.SourceDocumentNumber, x.SourceDocumentDate, x.SourceInsertedAt, x.CustomerAttribution, x.CustomerId, x.CustomerName, x.StoreLocationId, x.StoreName, x.LineCount, x.Mapped, "HISTORICAL_EVIDENCE_ONLY", x.SourceDocumentDate.HasValue ? "SOURCE_DOCUMENT_DATE" : "SOURCE_INSERTION_TIME_NOT_SALE_DATE", x.CashierSourceId, x.CashierEmployeeLinked, x.InsertActorSourceId, x.InsertActorEmployeeLinked)).ToArray();
        await (snapshot?.CommitAsync(ct) ?? Task.CompletedTask);
        return new(items, page.Page, page.PageSize, totalCount, totalLines, mappedLines, totalLines - mappedLines, clock.UtcNow);
    }

    public async Task<string> ExportSalesAnalysisCsvAsync(SalesAnalysisRequest request, CancellationToken ct, bool includeCustomerDetails = false)
    {
        await using var snapshot = db.Database.CurrentTransaction is null ? await db.Database.BeginTransactionAsync(IsolationLevel.RepeatableRead, ct) : null;
        var (_, _, startUtc, endUtc) = ResolvePeriod(request.From, request.To);
        var query = from sale in db.SaleDocuments.AsNoTracking()
                    join store in db.StoreLocations.AsNoTracking() on sale.StoreLocationId equals store.Id
                    join customerRow in db.Customers.AsNoTracking() on sale.CustomerId equals customerRow.Id into customers
                    from customer in customers.DefaultIfEmpty()
                    where sale.Status == SaleDocumentStatus.Posted && sale.PostedAtUtc >= startUtc && sale.PostedAtUtc < endUtc
                    select new { Sale = sale, Store = store, Customer = customer };
        if (request.StoreId.HasValue) query = query.Where(x => x.Sale.StoreLocationId == request.StoreId.Value);
        if (request.CustomerId.HasValue) query = query.Where(x => x.Sale.CustomerId == request.CustomerId.Value);
        var search = NormalizeSearch(request.Search);
        if (search is not null)
        {
            var pattern = $"%{EscapeLike(search)}%";
            query = query.Where(x => EF.Functions.ILike(x.Sale.DocumentNumber.ToString(), pattern, "\\") || (includeCustomerDetails && x.Customer != null && EF.Functions.ILike(x.Customer.NameAr, pattern, "\\")) || db.SaleLines.Any(line => line.SaleDocumentId == x.Sale.Id && EF.Functions.ILike(line.ProductNameArSnapshot, pattern, "\\")));
        }
        var totalCount = await query.CountAsync(ct);
        if (totalCount > 10000) throw new ApplicationBlockedException("التقرير أكبر من الحد الآمن للتصدير (10,000 فاتورة). ضيّق الفلاتر.", ["REPORT_EXPORT_RANGE_TOO_LARGE"]);
        var rows = await query.OrderBy(x => x.Sale.PostedAtUtc).ThenBy(x => x.Sale.Id).Select(x => new { x.Sale.DocumentNumber, x.Sale.PostedAtUtc, Store = x.Store.NameAr, Customer = includeCustomerDetails ? (x.Customer == null ? "بيع نقدي" : x.Customer.NameAr) : (x.Sale.CustomerId == null ? "بيع نقدي" : "عميل مسجل"), Lines = db.SaleLines.Count(line => line.SaleDocumentId == x.Sale.Id), x.Sale.TotalText, x.Sale.Currency }).ToListAsync(ct);
        await (snapshot?.CommitAsync(ct) ?? Task.CompletedTask);
        return Csv("رقم الفاتورة,تاريخ الترحيل,المخزن,العميل,عدد السطور,الإجمالي,العملة", rows.Select(x => string.Join(',', CsvText(x.DocumentNumber.ToString(CultureInfo.InvariantCulture)), CsvText(x.PostedAtUtc?.ToString("O", CultureInfo.InvariantCulture) ?? ""), CsvText(x.Store), CsvText(x.Customer), x.Lines.ToString(CultureInfo.InvariantCulture), x.TotalText, CsvText(x.Currency))));
    }

    public async Task<string> ExportStockCsvAsync(StockAvailabilityRequest request, CancellationToken ct)
    {
        await using var snapshot = db.Database.CurrentTransaction is null ? await db.Database.BeginTransactionAsync(IsolationLevel.RepeatableRead, ct) : null;
        var query = from balance in db.StockBalances.AsNoTracking()
                    join identity in db.StockIdentities.AsNoTracking() on balance.StockIdentityId equals identity.Id
                    join product in db.CatalogProducts.AsNoTracking() on identity.CatalogProductId equals product.Id
                    join store in db.StoreLocations.AsNoTracking() on identity.StoreLocationId equals store.Id
                    join unit in db.UnitDefinitions.AsNoTracking() on identity.UnitDefinitionId equals unit.Id
                    select new { Balance = balance, Identity = identity, Product = product, Store = store, Unit = unit };
        if (request.StoreId.HasValue) query = query.Where(x => x.Identity.StoreLocationId == request.StoreId.Value);
        var search = NormalizeSearch(request.Search);
        if (search is not null) { var pattern = $"%{EscapeLike(search)}%"; query = query.Where(x => EF.Functions.ILike(x.Product.NameAr, pattern, "\\") || (x.Product.NameEn != null && EF.Functions.ILike(x.Product.NameEn, pattern, "\\")) || db.ProductIdentifiers.Any(id => id.CatalogProductId == x.Product.Id && EF.Functions.ILike(id.NormalizedValue, pattern, "\\"))); }
        if (!string.IsNullOrWhiteSpace(request.Status)) { if (!Enum.TryParse<InventoryStockStatus>(request.Status, true, out var status)) throw InvalidField("status", "حالة الرصيد غير معروفة."); query = query.Where(x => x.Balance.Status == status); }
        if (request.ExpiringAfter.HasValue && request.ExpiringBefore.HasValue && request.ExpiringAfter.Value > request.ExpiringBefore.Value) throw InvalidField("expiry", "فترة الصلاحية لازم تكون صحيحة.");
        if (request.ExpiringAfter.HasValue) query = query.Where(x => x.Identity.ExpiryDate != null && x.Identity.ExpiryDate >= request.ExpiringAfter.Value);
        if (request.ExpiringBefore.HasValue) query = query.Where(x => x.Identity.ExpiryDate != null && x.Identity.ExpiryDate <= request.ExpiringBefore.Value);
        var totalCount = await query.CountAsync(ct);
        if (totalCount > 10000) throw new ApplicationBlockedException("نتائج المخزون أكبر من الحد الآمن للتصدير (10,000 سجل). ضيّق البحث.", ["REPORT_EXPORT_RANGE_TOO_LARGE"]);
        var rows = await query.OrderBy(x => x.Product.NameAr).ThenBy(x => x.Identity.Id).Select(x => new { x.Product.NameAr, Store = x.Store.NameAr, Unit = x.Unit.NameAr, Quantity = x.Balance.Quantity == null ? (x.Balance.ExactQuantityNumerator != null && x.Balance.ExactQuantityDenominator != null ? x.Balance.ExactQuantityNumerator + "/" + x.Balance.ExactQuantityDenominator : "غير معتمد") : x.Balance.Quantity.Value.ToString(), Expiry = x.Identity.ExpiryDate, Batch = x.Identity.BatchIdentityStatus.ToString(), Status = x.Balance.Status.ToString(), x.Balance.EvidenceSource }).ToListAsync(ct);
        await (snapshot?.CommitAsync(ct) ?? Task.CompletedTask);
        return Csv("الصنف,المخزن,الوحدة,الكمية,تاريخ الصلاحية,حالة العبوة,حالة الرصيد,مصدر الإثبات", rows.Select(x => string.Join(',', CsvText(x.NameAr), CsvText(x.Store), CsvText(x.Unit), CsvText(x.Quantity), CsvText(x.Expiry?.ToString("yyyy-MM-dd") ?? "غير محددة"), CsvText(x.Batch), CsvText(x.Status), CsvText(x.EvidenceSource))));
    }

    public async Task<string> ExportHistoricalSalesCsvAsync(HistoricalSalesRequest request, CancellationToken ct)
    {
        await using var snapshot = db.Database.CurrentTransaction is null ? await db.Database.BeginTransactionAsync(IsolationLevel.RepeatableRead, ct) : null;
        var query = db.LegacySalesEvidence.AsNoTracking().Where(x => x.SourceTable == "Sales_header" || x.SourceTable == "Back_sales_header");
        if (!string.IsNullOrWhiteSpace(request.SourceTable)) { if (request.SourceTable is not ("Sales_header" or "Back_sales_header")) throw InvalidField("sourceTable", "اختر فواتير البيع أو مرتجعات البيع القديمة."); query = query.Where(x => x.SourceTable == request.SourceTable); }
        if (request.InsertedFrom.HasValue) query = query.Where(x => x.SourceInsertedAt >= pharmacyCalendar.GetStartOfBusinessDateUtc(request.InsertedFrom.Value));
        if (request.InsertedTo.HasValue) query = query.Where(x => x.SourceInsertedAt < pharmacyCalendar.GetStartOfBusinessDateUtc(request.InsertedTo.Value.AddDays(1)));
        if (request.InsertedFrom.HasValue && request.InsertedTo.HasValue && request.InsertedTo.Value < request.InsertedFrom.Value) throw InvalidField("period", "الفترة لازم تكون صحيحة.");
        if (request.CustomerId.HasValue) query = query.Where(x => x.CustomerId == request.CustomerId.Value);
        if (request.StoreId.HasValue) query = query.Where(x => x.StoreLocationId == request.StoreId.Value);
        if (request.ProductId.HasValue) query = query.Where(x => x.Lines.Any(line => line.CatalogProductId == request.ProductId.Value));
        var search = NormalizeSearch(request.Search);
        if (search is not null) query = query.Where(x => x.SourceRecordId.Contains(search) || (x.SourceDocumentNumber != null && x.SourceDocumentNumber.Contains(search)) || (x.CashierSourceId != null && x.CashierSourceId.Contains(search)) || (x.InsertActorSourceId != null && x.InsertActorSourceId.Contains(search)) || x.Lines.Any(line => line.CatalogProductId.HasValue && db.CatalogProducts.Any(p => p.Id == line.CatalogProductId && p.NameAr.Contains(search))));
        var totalCount = await query.CountAsync(ct);
        if (totalCount > 10000) throw new ApplicationBlockedException("سجل المصدر أكبر من الحد الآمن للتصدير (10,000 مستند). ضيّق البحث.", ["REPORT_EXPORT_RANGE_TOO_LARGE"]);
        var rows = await query.OrderByDescending(x => x.SourceInsertedAt).ThenBy(x => x.Id).Select(x => new { x.SourceTable, x.SourceRecordId, x.SourceInsertedAt, x.CustomerAttribution, Customer = db.Customers.Where(c => c.Id == x.CustomerId).Select(c => c.NameAr).FirstOrDefault(), Store = db.StoreLocations.Where(s => s.Id == x.StoreLocationId).Select(s => s.NameAr).FirstOrDefault(), Lines = x.Lines.Count(), Mapped = x.Lines.Count(line => line.CatalogProductId.HasValue), x.CashierSourceId, CashierEmployeeLinked = x.CashierEmployeeId.HasValue, x.InsertActorSourceId, InsertActorEmployeeLinked = x.InsertActorEmployeeId.HasValue }).ToListAsync(ct);
        await (snapshot?.CommitAsync(ct) ?? Task.CompletedTask);
        return Csv("نوع المستند,مرجع المصدر,وقت إدخال المصدر,العميل المرتبط,المخزن المرتبط,معرف الكاشير بالمصدر,ربط الكاشير بموظف,معرف مدخل السجل بالمصدر,ربط المدخل بموظف,عدد السطور,سطور مرتبطة بصنف,أساس التاريخ", rows.Select(x => string.Join(',', CsvText(x.SourceTable), CsvText(x.SourceRecordId), CsvText(x.SourceInsertedAt?.ToString("O", CultureInfo.InvariantCulture) ?? ""), CsvText(x.Customer ?? x.CustomerAttribution), CsvText(x.Store ?? "غير مربوط"), CsvText(x.CashierSourceId ?? "غير مسجل"), CsvText(x.CashierEmployeeLinked ? "مربوط" : "غير مربوط"), CsvText(x.InsertActorSourceId ?? "غير مسجل"), CsvText(x.InsertActorEmployeeLinked ? "مربوط" : "غير مربوط"), x.Lines.ToString(CultureInfo.InvariantCulture), x.Mapped.ToString(CultureInfo.InvariantCulture), CsvText("وقت إدخال المصدر وليس تاريخ البيع"))));
    }

    public async Task<ReportDashboardResponse> DashboardAsync(DateOnly? from, DateOnly? to, string? bucket, CancellationToken ct)
    {
        var today = pharmacyCalendar.GetBusinessDate(clock.UtcNow);
        var end = to ?? today;
        var start = from ?? end.AddDays(-29);
        if (end < start || end.DayNumber - start.DayNumber > 366) throw new ApplicationValidationException(new Dictionary<string, string[]> { ["period"] = ["الفترة لازم تكون صحيحة وبحد أقصى سنة."] });
        var grouping = (bucket ?? "day").Trim().ToLowerInvariant();
        if (grouping is not ("day" or "week" or "month")) throw new ApplicationValidationException(new Dictionary<string, string[]> { ["bucket"] = ["التجميع اليومي أو الأسبوعي أو الشهري فقط."] });
        var fromUtc = pharmacyCalendar.GetStartOfBusinessDateUtc(start);
        var untilUtc = pharmacyCalendar.GetStartOfBusinessDateUtc(end.AddDays(1));

        var sales = db.SaleDocuments.AsNoTracking().Where(x => x.Status == SaleDocumentStatus.Posted && x.PostedAtUtc >= fromUtc && x.PostedAtUtc < untilUtc);
        var salesSummary = await sales.GroupBy(_ => 1).Select(g => new { Count = g.Count(), Value = g.Sum(x => x.Total) }).SingleOrDefaultAsync(ct);
        var previousStart = start.AddDays(-(end.DayNumber - start.DayNumber + 1));
        var previousFromUtc = pharmacyCalendar.GetStartOfBusinessDateUtc(previousStart);
        var previous = await db.SaleDocuments.AsNoTracking().Where(x => x.Status == SaleDocumentStatus.Posted && x.PostedAtUtc >= previousFromUtc && x.PostedAtUtc < fromUtc)
            .GroupBy(_ => 1).Select(g => new { Count = g.Count(), Value = g.Sum(x => x.Total) }).SingleOrDefaultAsync(ct);
        var lines = await db.SaleLines.AsNoTracking().Where(x => sales.Select(s => s.Id).Contains(x.SaleDocumentId)).CountAsync(ct);
        var dailyRows = await db.Database.SqlQuery<ReportDailyAggregateProjection>($"""
            SELECT "Day", count(*)::int AS "Count", coalesce(sum(total), 0)::numeric AS "Value"
            FROM (
                SELECT (posted_at_utc AT TIME ZONE {pharmacyCalendar.PostgreSqlTimeZoneId})::date AS "Day", total
                FROM sale_documents
                WHERE status = 'Posted' AND posted_at_utc >= {fromUtc} AND posted_at_utc < {untilUtc}
            ) AS business_day_sales
            GROUP BY "Day"
            ORDER BY "Day"
            """).ToListAsync(ct);
        var grouped = dailyRows.Select(x => (Day: x.Day, x.Count, x.Value)).GroupBy(x => grouping switch { "week" => x.Day.AddDays(-(((int)x.Day.DayOfWeek + 6) % 7)), "month" => new DateOnly(x.Day.Year, x.Day.Month, 1), _ => x.Day })
            .OrderBy(x => x.Key).Select(g => (Day: g.Key, Count: g.Sum(x => x.Count), Value: g.Sum(x => x.Value))).ToList();
        var peak = grouped.Select(x => x.Value).DefaultIfEmpty(0m).Max();
        var daily = grouped.Select(x => new ReportDailySalesPoint(x.Day, x.Count, Fmt(x.Value), peak == 0 ? 0 : (int)Math.Round(x.Value * 100m / peak, MidpointRounding.AwayFromZero))).ToList();
        var top = await db.SaleLines.AsNoTracking().Where(x => sales.Select(s => s.Id).Contains(x.SaleDocumentId))
            .GroupBy(x => new { x.CatalogProductId, x.ProductNameArSnapshot })
            .Select(g => new { g.Key.CatalogProductId, g.Key.ProductNameArSnapshot, Count = g.Count(), Value = g.Sum(x => x.LineTotal) })
            .OrderByDescending(x => x.Count).ThenBy(x => x.ProductNameArSnapshot).Take(10)
            .Select(x => new ReportTopProduct(x.CatalogProductId, x.ProductNameArSnapshot, x.Count, x.Value.ToString("0.####", CultureInfo.InvariantCulture))).ToListAsync(ct);

        var stock = db.StockBalances.AsNoTracking().Where(x => x.Status == InventoryStockStatus.Available && x.Quantity != null);
        var inventoryCounts = await stock.GroupBy(_ => 1).Select(g => new { Available = g.Count(), Expired = g.Count(x => x.StockIdentity.ExpiryDate < today), Near = g.Count(x => x.StockIdentity.ExpiryDate >= today && x.StockIdentity.ExpiryDate <= today.AddDays(90)) }).SingleOrDefaultAsync(ct);
        var zeroCount = await db.StockBalances.AsNoTracking().CountAsync(x => x.Status == InventoryStockStatus.EstablishedZero, ct);
        var returns = await db.SaleReturns.AsNoTracking().CountAsync(x => x.Status == SaleReturnStatus.Posted && x.CreatedAtUtc >= fromUtc && x.CreatedAtUtc < untilUtc, ct);
        var receipts = await db.GoodsReceipts.AsNoTracking().CountAsync(x => x.Status == GoodsReceiptStatus.Posted && x.PostedAtUtc >= fromUtc && x.PostedAtUtc < untilUtc, ct);
        return new(start, end, grouping, clock.UtcNow, salesSummary?.Count ?? 0, Fmt(salesSummary?.Value ?? 0), lines, previous?.Count ?? 0, Fmt(previous?.Value ?? 0), returns, receipts,
            inventoryCounts?.Available ?? 0, zeroCount, inventoryCounts?.Expired ?? 0, inventoryCounts?.Near ?? 0,
            daily, top, ["صافي الربح وهامش الربح وتكلفة البضاعة: غير متاحة لعدم وجود قاعدة تقييم معتمدة.", "حد النواقص: غير متاح لعدم وجود حد إعادة طلب معتمد.", "تاريخ المبيعات التاريخية: وقت إدخال المصدر فقط ولا يمثل تاريخ البيع."]);
    }

    public async Task<IReadOnlyList<ReportEmployeePerformance>> EmployeePerformanceAsync(DateOnly? from, DateOnly? to, CancellationToken ct)
    {
        var end = to ?? pharmacyCalendar.GetBusinessDate(clock.UtcNow); var start = from ?? end.AddDays(-29);
        if (end < start || end.DayNumber - start.DayNumber > 366) throw new ApplicationValidationException(new Dictionary<string, string[]> { ["period"] = ["الفترة لازم تكون صحيحة وبحد أقصى سنة."] });
        var fromUtc = pharmacyCalendar.GetStartOfBusinessDateUtc(start); var untilUtc = pharmacyCalendar.GetStartOfBusinessDateUtc(end.AddDays(1));
        var sales = await db.SaleDocuments.AsNoTracking().Where(x => x.Status == SaleDocumentStatus.Posted && x.PostedAtUtc >= fromUtc && x.PostedAtUtc < untilUtc)
            .GroupBy(x => x.ActorUserId).Select(g => new { UserId = g.Key, Count = g.Count(), Value = g.Sum(x => x.Total) }).ToListAsync(ct);
        var returnGroups = await db.SaleReturns.AsNoTracking().Where(x => x.Status == SaleReturnStatus.Posted && x.CreatedAtUtc >= fromUtc && x.CreatedAtUtc < untilUtc)
            .GroupBy(x => x.ActorUserId).Select(g => new { UserId = g.Key, Count = g.Count() }).ToListAsync(ct);
        var returns = returnGroups.Where(x => x.UserId.HasValue).ToDictionary(x => x.UserId!.Value, x => x.Count);
        var unassignedReturns = returnGroups.Where(x => !x.UserId.HasValue).Select(x => x.Count).SingleOrDefault();
        var names = await db.UserAccounts.AsNoTracking().ToDictionaryAsync(x => x.Id, x => x.DisplayName, ct);
        return sales.Select(x => new ReportEmployeePerformance(x.UserId, x.UserId.HasValue ? names.GetValueOrDefault(x.UserId.Value, "حساب غير متاح") : "بدون تسجيل موظف", x.Count, Fmt(x.Value), x.UserId.HasValue ? returns.GetValueOrDefault(x.UserId.Value) : unassignedReturns)).OrderByDescending(x => x.SalesCount).ToList();
    }

    public async Task<ReportFinancialSummary> FinancialSummaryAsync(CancellationToken ct)
    {
        var cash = await db.FinancialAccounts.AsNoTracking().Where(x => x.IsActive).Select(a => (decimal?)db.AccountMovements.Where(m => m.AccountId == a.Id).Sum(m => (decimal?)m.Amount)).SumAsync(ct) ?? 0m;
        var accountCount = await db.FinancialAccounts.AsNoTracking().CountAsync(x => x.IsActive, ct);
        var receivable = await db.CustomerReceivables.AsNoTracking().SumAsync(x => (decimal?)x.OutstandingAmount, ct) ?? 0m;
        var payable = await db.SupplierPayables.AsNoTracking().SumAsync(x => (decimal?)x.OutstandingAmount, ct) ?? 0m;
        var openings = await db.FinancialOpeningBalances.AsNoTracking().CountAsync(x => x.Status == FinancialOpeningBalanceStatus.PendingApproval, ct);
        var variances = await db.CashBalanceReconciliations.AsNoTracking().CountAsync(x => x.Variance != 0, ct);
        return new(accountCount, Fmt(cash), Fmt(receivable), Fmt(payable), openings, variances);
    }

    public async Task<ReportMigrationSummary> MigrationSummaryAsync(CancellationToken ct)
    {
        var evidence = db.LegacyFinancialEvidence.AsNoTracking();
        var count = await evidence.CountAsync(ct);
        var review = await evidence.CountAsync(x => x.ReviewStatus == "NeedsReview" && x.IsCurrentSnapshot, ct);
        var sales = await db.LegacySalesEvidence.AsNoTracking().CountAsync(ct);
        var purchases = await db.LegacyPurchaseEvidence.AsNoTracking().CountAsync(ct);
        var latest = await db.UnifiedLegacyRefreshExecutions.AsNoTracking().Where(x => x.Status == PharmaCore.Api.Modules.LegacyImport.Entities.UnifiedLegacyRefreshStatus.Completed).MaxAsync(x => (DateTimeOffset?)x.CompletedAtUtc, ct);
        return new(count, review, sales, purchases, latest);
    }

    public async Task<IReadOnlyList<ReportStockRow>> StockAsync(Guid? storeId, string? search, int limit, CancellationToken ct)
    {
        var rows = from balance in db.StockBalances.AsNoTracking()
                   join identity in db.StockIdentities.AsNoTracking() on balance.StockIdentityId equals identity.Id
                   join product in db.CatalogProducts.AsNoTracking() on identity.CatalogProductId equals product.Id
                   join store in db.StoreLocations.AsNoTracking() on identity.StoreLocationId equals store.Id
                   join unit in db.UnitDefinitions.AsNoTracking() on identity.UnitDefinitionId equals unit.Id
                   where balance.Status == InventoryStockStatus.Available || balance.Status == InventoryStockStatus.EstablishedZero
                   select new { balance, identity, product, store, unit };
        if (storeId.HasValue) rows = rows.Where(x => x.identity.StoreLocationId == storeId.Value);
        if (!string.IsNullOrWhiteSpace(search)) rows = rows.Where(x => x.product.NameAr.Contains(search) || (x.product.NameEn != null && x.product.NameEn.Contains(search)));
        var projected = rows.OrderBy(x => x.product.NameAr).ThenBy(x => x.store.NameAr).ThenBy(x => x.identity.ExpiryDate)
            .Select(x => new ReportStockRow(x.product.Id, x.product.NameAr, x.store.Id, x.store.NameAr, x.unit.Id, x.unit.NameAr,
                x.balance.Quantity == null ? "" : x.balance.Quantity.Value.ToString(), x.identity.ExpiryDate, x.balance.Status.ToString(), x.identity.Provenance));
        return await projected.Take(Math.Clamp(limit, 1, 250)).ToListAsync(ct);
    }

    public async Task<IReadOnlyList<ReportAccountRow>> AccountsAsync(CancellationToken ct) => await db.FinancialAccounts.AsNoTracking().Where(x => x.IsActive).OrderBy(x => x.Name)
        .Select(a => new ReportAccountRow(a.Id, a.Name, a.Type.ToString(), a.Currency, (db.AccountMovements.Where(m => m.AccountId == a.Id).Sum(m => (decimal?)m.Amount) ?? 0m).ToString()))
        .ToListAsync(ct);

    public async Task<IReadOnlyList<ReportSupplierPayableRow>> SupplierBalancesAsync(int limit, CancellationToken ct) => await db.SupplierPayables.AsNoTracking().Where(x => x.OutstandingAmount != 0)
        .GroupBy(x => x.SupplierId).Select(g => new { Id = g.Key, Value = g.Sum(x => x.OutstandingAmount) }).OrderByDescending(x => x.Value).Take(Math.Clamp(limit, 1, 250))
        .Join(db.Suppliers.AsNoTracking(), x => x.Id, s => s.Id, (x, s) => new ReportSupplierPayableRow(s.Id, s.NameAr, x.Value.ToString())).ToListAsync(ct);

    public async Task<IReadOnlyList<ReportCustomerReceivableRow>> CustomerBalancesAsync(int limit, CancellationToken ct) => await db.CustomerReceivables.AsNoTracking().Where(x => x.OutstandingAmount != 0)
        .GroupBy(x => x.CustomerId).Select(g => new { Id = g.Key, Value = g.Sum(x => x.OutstandingAmount) }).OrderByDescending(x => x.Value).Take(Math.Clamp(limit, 1, 250))
        .Join(db.Customers.AsNoTracking(), x => x.Id, c => c.Id, (x, c) => new ReportCustomerReceivableRow(c.Id, c.NameAr, x.Value.ToString())).ToListAsync(ct);

    public async Task<string> ExportSalesCsvAsync(DateOnly from, DateOnly to, CancellationToken ct)
    {
        if (to < from || to.DayNumber - from.DayNumber > 366) throw new ApplicationValidationException(new Dictionary<string, string[]> { ["period"] = ["الفترة لازم تكون صحيحة وبحد أقصى سنة."] });
        var start = pharmacyCalendar.GetStartOfBusinessDateUtc(from); var end = pharmacyCalendar.GetStartOfBusinessDateUtc(to.AddDays(1));
        var query = db.SaleDocuments.AsNoTracking().Where(x => x.Status == SaleDocumentStatus.Posted && x.PostedAtUtc >= start && x.PostedAtUtc < end);
        if (await query.CountAsync(ct) > 10000) throw new ApplicationBlockedException("عدد الفواتير أكبر من الحد الآمن للتصدير (10,000). ضيّق الفترة الزمنية.", ["REPORT_EXPORT_RANGE_TOO_LARGE"]);
        var rows = await query.OrderBy(x => x.PostedAtUtc).ThenBy(x => x.DocumentNumber).Select(x => new { x.DocumentNumber, x.PostedAtUtc, x.TotalText, x.Status }).ToListAsync(ct);
        static string Csv(string s) { var safe = s.StartsWith('=') || s.StartsWith('+') || s.StartsWith('-') || s.StartsWith('@') ? "'" + s : s; return "\"" + safe.Replace("\"", "\"\"") + "\""; }
        return "\uFEFFرقم الفاتورة,وقت الترحيل UTC,الإجمالي,الحالة\r\n" + string.Join("\r\n", rows.Select(x => string.Join(',', Csv(x.DocumentNumber.ToString(CultureInfo.InvariantCulture)), Csv(x.PostedAtUtc?.ToString("O", CultureInfo.InvariantCulture) ?? ""), Csv(x.TotalText), Csv(x.Status.ToString()))));
    }

    private (DateOnly From, DateOnly To, DateTimeOffset StartUtc, DateTimeOffset EndUtc) ResolvePeriod(DateOnly? from, DateOnly? to)
    {
        var end = to ?? pharmacyCalendar.GetBusinessDate(clock.UtcNow);
        var start = from ?? end.AddDays(-29);
        if (end < start || end.DayNumber - start.DayNumber > 366) throw InvalidField("period", "الفترة لازم تكون صحيحة وبحد أقصى سنة.");
        return (start, end, pharmacyCalendar.GetStartOfBusinessDateUtc(start), pharmacyCalendar.GetStartOfBusinessDateUtc(end.AddDays(1)));
    }

    private static string? NormalizeSearch(string? value)
    {
        var normalized = value?.Trim();
        if (string.IsNullOrEmpty(normalized)) return null;
        if (normalized.Length > 120) throw InvalidField("search", "البحث لا يزيد عن 120 حرفًا.");
        return normalized;
    }

    private static string EscapeLike(string value) => value.Replace("\\", "\\\\", StringComparison.Ordinal).Replace("%", "\\%", StringComparison.Ordinal).Replace("_", "\\_", StringComparison.Ordinal);
    private static string CsvText(string value)
    {
        var safe = value.StartsWith('=') || value.StartsWith('+') || value.StartsWith('-') || value.StartsWith('@') || value.StartsWith('\t') || value.StartsWith('\r') ? "'" + value : value;
        return "\"" + safe.Replace("\"", "\"\"", StringComparison.Ordinal) + "\"";
    }
    private static string Csv(string header, IEnumerable<string> rows) => "\uFEFF" + header + "\r\n" + string.Join("\r\n", rows);
    private static ApplicationValidationException InvalidField(string field, string message) => new(new Dictionary<string, string[]> { [field] = [message] });
    private static string Fmt(decimal value) => value.ToString("0.####", CultureInfo.InvariantCulture);
    private static string? PercentChange(decimal current, decimal previous) => previous == 0m ? null : Fmt((current - previous) * 100m / previous);
}
