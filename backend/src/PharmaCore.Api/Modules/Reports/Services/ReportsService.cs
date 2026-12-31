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
using PharmaCore.Api.Modules.Employees.Interfaces;

namespace PharmaCore.Api.Modules.Reports.Services;

/// <summary>Read-only PostgreSQL projection over owning-module facts. Never posts or mutates business records.</summary>
public sealed partial class ReportsService(PharmaCoreDbContext db, IClock clock, IPharmacyCalendar pharmacyCalendar, PharmaCore.Api.Modules.Sales.Interfaces.ISalesReportingReader salesReportingReader, PharmaCore.Api.Modules.Inventory.Interfaces.IInventoryReportingReader inventoryReportingReader, PharmaCore.Api.Modules.LegacyImport.Interfaces.ILegacyImportReportingReader legacyImportReportingReader, PharmaCore.Api.Modules.CashFinancial.Interfaces.ICashFinancialReportingReader cashFinancialReportingReader, IEmployeeReportingReader employeeReportingReader, PharmaCore.Api.Modules.SuppliersPurchases.Interfaces.IPurchasesReportingReader? purchasesReportingReader = null,
    PharmaCore.Api.Modules.Inventory.Interfaces.IInventoryShortageService? shortageService = null,
    PharmaCore.Api.Modules.Reports.Interfaces.IOwnerAlertsService? ownerAlertsService = null,
    PharmaCore.Api.Modules.CashFinancial.Interfaces.ICustomerReportingReader? customerReportingReader = null) : IReportsService
{
    private PharmaCore.Api.Modules.CashFinancial.Interfaces.ICustomerReportingReader CustomerReader =>
        customerReportingReader ?? new PharmaCore.Api.Modules.CashFinancial.Services.CashFinancialReportingReader(db, pharmacyCalendar);

    private PharmaCore.Api.Modules.SuppliersPurchases.Interfaces.IPurchasesReportingReader PurchasesReader =>
        purchasesReportingReader ?? new PharmaCore.Api.Modules.SuppliersPurchases.Services.PurchasesReportingReader(db, pharmacyCalendar, clock);

    private PharmaCore.Api.Modules.SuppliersPurchases.Interfaces.ISupplierPurchasesReportingReader R11Reader =>
        purchasesReportingReader as PharmaCore.Api.Modules.SuppliersPurchases.Interfaces.ISupplierPurchasesReportingReader
        ?? new PharmaCore.Api.Modules.SuppliersPurchases.Services.PurchasesReportingReader(db, pharmacyCalendar, clock);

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
            .Take(100).ToArray();
        var defaults = (saved.DefaultColumnsByReport ?? []).Where(pair => Allowed(pair.Key))
            .Select(pair => new KeyValuePair<string, IReadOnlyList<string>>(pair.Key, pair.Value.Where(column => ReportRegistry.CanUseColumn(pair.Key, column, permissions)).Distinct(StringComparer.Ordinal).ToArray()))
            .Where(pair => pair.Value.Count > 0).ToDictionary(pair => pair.Key, pair => pair.Value, StringComparer.Ordinal);
        return new(favorites, recent, views, entity.Token, entity.UpdatedAtUtc, defaults);
    }

    public async Task<ReportPreferencesResponse> UpdateUserPreferencesAsync(Guid userId, ISet<string> permissions, ReportPreferencesRequest request, CancellationToken ct)
    {
        if (request.FavoriteReportIds is null || request.RecentReportIds is null || request.SavedViews is null)
            throw InvalidField("preferences", "راجع إعدادات التقارير وحاول تاني.");
        if (request.FavoriteReportIds.Count > 20 || request.RecentReportIds.Count > 8 || request.SavedViews.Count > 100)
            throw InvalidField("preferences", "الحد الأقصى 20 مفضلة و8 تقارير حديثة و100 عرض محفوظ.");
        var favorites = NormalizeReportIds(request.FavoriteReportIds, permissions, "favoriteReportIds");
        var recent = NormalizeReportIds(request.RecentReportIds, permissions, "recentReportIds");
        var views = request.SavedViews.Select(view => NormalizeView(view, permissions)).ToArray();
        if (views.Select(view => view.Id).Distinct().Count() != views.Length) throw InvalidField("savedViews", "معرفات العروض المحفوظة لازم تكون مختلفة.");
        var defaults = NormalizeDefaultColumns(request.DefaultColumnsByReport, permissions);
        var json = JsonSerializer.Serialize(new PersistedPreferences(favorites, recent, views, defaults), PreferenceJsonOptions);
        if (json.Length > 96_000) throw InvalidField("preferences", "حجم إعدادات التقارير أكبر من الحد المسموح.");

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
        var coverage = await salesReportingReader.ReadHistoricalCoverageAsync(ct);
        var first = coverage.FirstInsertionUtc.HasValue ? pharmacyCalendar.GetBusinessDate(coverage.FirstInsertionUtc.Value) : (DateOnly?)null;
        var last = coverage.LastInsertionUtc.HasValue ? pharmacyCalendar.GetBusinessDate(coverage.LastInsertionUtc.Value) : (DateOnly?)null;
        return new(first, last, coverage.HeaderCount);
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
        if (values.Count > 47) throw InvalidField("defaultColumnsByReport", "عدد تقارير إعدادات الأعمدة أكبر من الحد المسموح.");
        var result = new Dictionary<string, string[]>(StringComparer.Ordinal);
        foreach (var (reportId, columns) in values)
        {
            if (!ReportRegistry.CanAccess(reportId, permissions) || columns is null || columns.Count is < 1 or > 32)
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
        if (view.Filters is null || view.Filters.Count > 24 || view.Filters.Any(item => !ReportRegistry.CanUseFilter(view.ReportId, item.Key, permissions) || item.Value is null || item.Value.Length > 120))
            throw InvalidField("savedViews", "الفلاتر المحفوظة غير صالحة أو تحتوي على بيانات زيادة.");
        if (view.VisibleColumns is null || view.VisibleColumns.Count > 32 || view.VisibleColumns.Distinct(StringComparer.Ordinal).Count() != view.VisibleColumns.Count || view.VisibleColumns.Any(column => !ReportRegistry.CanUseColumn(view.ReportId, column, permissions)))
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

    public async Task<IReadOnlyList<ReportEmployeeOption>> EmployeeOptionsAsync(string? search, Guid? selectedId, int limit, CancellationToken ct)
    {
        var take = Math.Clamp(limit, 1, 30);
        var query = db.UserAccounts.AsNoTracking();
        var normalized = NormalizeSearch(search);
        if (normalized is not null)
        {
            var pattern = $"%{EscapeLike(normalized)}%";
            query = query.Where(user => EF.Functions.ILike(user.DisplayName, pattern, "\\") || EF.Functions.ILike(user.Username, pattern, "\\"));
        }
        var rows = await query
            .OrderByDescending(user => selectedId.HasValue && user.Id == selectedId.Value)
            .ThenByDescending(user => user.Status == PharmaCore.Api.Modules.Identity.Entities.AccountStatus.Active)
            .ThenBy(user => user.DisplayName).ThenBy(user => user.Id)
            .Take(take)
            .Select(user => new { user.Id, user.DisplayName, user.Username, user.Status })
            .ToListAsync(ct);
        return rows.Select(user => new ReportEmployeeOption(user.Id, user.DisplayName, user.Username, user.Status.ToString())).ToArray();
    }

    public async Task<SalesAnalysisResponse> SalesAnalysisAsync(SalesAnalysisRequest request, CancellationToken ct, bool includeCustomerDetails = false)
    {
        var result = await salesReportingReader.ReadAnalysisAsync(new(
            request.From ?? pharmacyCalendar.GetBusinessDate(clock.UtcNow),
            request.To ?? pharmacyCalendar.GetBusinessDate(clock.UtcNow),
            request.StoreId, request.CustomerId, request.Search, request.SortBy, request.SortDirection,
            request.Page, request.PageSize, request.GroupBy ?? "day", includeCustomerDetails), ct);
        return new(result.From, result.To,
            result.Items.Select(item => new SalesAnalysisRow(item.Id, item.DocumentNumber, item.PostedAtUtc,
                item.StoreId, item.StoreNameAr, item.CustomerId, item.CustomerNameAr, item.LineCount,
                item.TotalText, item.Currency)).ToArray(),
            result.Page, result.PageSize, result.TotalCount, result.TotalValueText,
            result.PreviousTotalCount, result.PreviousTotalValueText, result.CountChangePercentText,
            result.ValueChangePercentText, result.GroupBy,
            result.DailyTotals.Select(item => new ReportDailySalesPoint(item.Day, item.InvoiceCount, item.ValueText, item.HeightPercent)).ToArray(),
            result.PeakValueText, "OPERATIONAL_POSTED", clock.UtcNow);
    }

    public async Task<SalesGroupedResponse> SalesGroupsAsync(SalesGroupedRequest request, CancellationToken ct, bool includeCustomerIdentity, bool includeEmployeeIdentity)
    {
        if (!Enum.TryParse<PharmaCore.Api.Modules.Sales.Interfaces.SalesReportGroupDimension>(request.Dimension, true, out var dimension))
            throw InvalidField("dimension", "نوع التجميع غير مدعوم.");
        var scope = new PharmaCore.Api.Modules.Sales.Interfaces.SalesReportReadQuery(request.From, request.To, request.StoreId,
            request.CustomerId, request.Search, null, null, 1, 1, "day", includeCustomerIdentity);
        var result = await salesReportingReader.ReadGroupsAsync(new(scope, dimension, request.Page, request.PageSize, includeEmployeeIdentity), ct);
        return new(result.Dimension.ToString(), result.Items.Select(item => new SalesGroupedItem(item.Key, item.Label,
            item.InvoiceCount, item.SaleLineCount, item.PaymentAllocationCount, item.InvoiceValueText, item.LineValueText,
            item.PaymentValueText)).ToArray(), result.Page, result.PageSize, result.TotalGroupCount, result.FilteredInvoiceCount,
            result.FilteredLineCount, result.FilteredPaymentAllocationCount, result.FilteredInvoiceValueText,
            result.FilteredLineValueText, result.FilteredPaymentValueText, result.PreviousInvoiceCount, result.PreviousInvoiceValueText,
            result.PreviousLineCount, result.PreviousLineValueText, result.PreviousPaymentAllocationCount, result.PreviousPaymentValueText,
            result.InvoiceCountChangePercentText, result.InvoiceValueChangePercentText, result.LineCountChangePercentText,
            result.LineValueChangePercentText, result.PaymentCountChangePercentText, result.PaymentValueChangePercentText);
    }

    public async Task<SalesGroupDetailsResponse> SalesGroupDetailsAsync(SalesGroupDetailsRequest request, CancellationToken ct, bool includeCustomerIdentity, bool includeEmployeeIdentity)
    {
        if (string.IsNullOrWhiteSpace(request.GroupKey)) throw InvalidField("groupKey", "اختار مجموعة لعرض تفاصيلها.");
        if (!Enum.TryParse<PharmaCore.Api.Modules.Sales.Interfaces.SalesReportGroupDimension>(request.Dimension, true, out var dimension))
            throw InvalidField("dimension", "نوع التجميع غير مدعوم.");
        var scope = new PharmaCore.Api.Modules.Sales.Interfaces.SalesReportReadQuery(request.From, request.To, request.StoreId,
            request.CustomerId, request.Search, null, null, 1, 1, "day", includeCustomerIdentity);
        var group = new PharmaCore.Api.Modules.Sales.Interfaces.SalesGroupedReadQuery(scope, dimension, 1, 1, includeEmployeeIdentity);
        var result = await salesReportingReader.ReadGroupDetailsAsync(new(group, request.GroupKey, request.Page, request.PageSize), ct);
        return new(result.Grain.ToString(), result.Items.Select(item => new SalesGroupDetailItem(item.Grain.ToString(), item.SaleId,
            item.InvoiceNumber, item.PostedAtUtc, item.CustomerId, item.CustomerNameAr, item.StoreId, item.StoreNameAr,
            item.EmployeeUserId, item.EmployeeName, item.ProductId, item.ProductNameAr, item.UnitId, item.UnitNameArSnapshot,
            item.QuantityText, item.LineValueText, item.PaymentMethod, item.PaymentValueText, item.InvoiceValueText, item.Currency)).ToArray(), result.Page, result.PageSize,
            result.TotalCount, result.GrainValueText);
    }
    public async Task<StockAvailabilityResponse> StockAvailabilityAsync(StockAvailabilityRequest request, CancellationToken ct)
    {
        var result = await inventoryReportingReader.ReadAvailabilityAsync(new(request.Search, request.StoreId, request.Status,
            request.ExpiringBefore, request.ExpiringAfter, request.SortBy, request.SortDirection, request.Page, request.PageSize), ct);
        return new(result.Items.Select(item => new StockAvailabilityRow(item.ProductId, item.ProductNameAr, item.StoreId, item.StoreNameAr,
                item.UnitId, item.UnitNameAr, item.QuantityText, item.ExactNumerator, item.ExactDenominator, item.ExpiryDate,
                item.BatchStatus, item.StockStatus, item.EvidenceSource, item.Sellable, item.NonSellableReason)).ToArray(), result.Page, result.PageSize,
            result.TotalCount, result.AvailableCount, result.SellableCount, result.EstablishedZeroCount, result.NotEstablishedCount, clock.UtcNow);
    }

    public async Task<ExpiryReportResponse> ExpiryReportAsync(ExpiryReportRequest request, bool includeCost, bool includeSupplier, CancellationToken ct)
    {
        var bucket = ParseExpiryBucket(request.Bucket);
        var result = await inventoryReportingReader.ReadExpiryAsync(new(
            NormalizeSearch(request.Search), request.StoreId, bucket, request.HorizonDays,
            request.ExpiryFrom, request.ExpiryTo, request.IncludeZero, includeCost,
            request.SortBy, request.SortDirection, request.Page, request.PageSize), ct);
        var suppliers = includeSupplier
            ? await PurchasesReader.ReadSuppliersByStockIdentityAsync(result.Items.Select(item => item.StockIdentityId).ToArray(), ct)
            : null;
        var items = result.Items.Select(item =>
        {
            PharmaCore.Api.Modules.SuppliersPurchases.Interfaces.StockIdentitySupplier? supplier = null;
            suppliers?.TryGetValue(item.StockIdentityId, out supplier);
            var row = new ExpiryReportRow(item.StockIdentityId, item.ProductId, item.ProductNameAr, item.ProductNameEn,
                item.StoreId, item.StoreNameAr, item.UnitId, item.UnitNameAr, item.QuantityText,
                item.ExactNumerator, item.ExactDenominator, item.ExpiryDate, item.DaysRemaining, item.Bucket,
                item.BatchReference, item.BatchStatus, item.StockStatus, item.Sellable, item.NonSellableReason,
                includeCost ? item.CostStatus : null, includeCost ? item.KnownCostValueText : null,
                supplier?.SupplierId, supplier?.SupplierNameAr, supplier?.SupplierCount);
            return row with { Actions = ExpiryActions(row) };
        }).ToArray();
        return new(items, result.Page, result.PageSize, result.BusinessDate, result.HorizonEndDate,
            pharmacyCalendar.TimeZoneId, includeCost, includeSupplier,
            new(result.Summary.TotalCount, result.Summary.ExpiredCount, result.Summary.NearExpiryCount,
                result.Summary.UnknownExpiryCount, result.Summary.ValidCount,
                includeCost ? result.Summary.KnownCostValueText : null,
                includeCost ? result.Summary.KnownCostCount : null,
                includeCost ? result.Summary.PartialCostCount : null,
                includeCost ? result.Summary.UnknownCostCount : null),
            clock.UtcNow);
    }

    public async Task<string> ExportExpiryCsvAsync(ExpiryReportRequest request, bool includeCost, bool includeSupplier, CancellationToken ct)
    {
        var rows = await ReadAllExpiryRowsAsync(request, includeCost, includeSupplier, ct);
        var headers = ExpiryExportHeaders(includeCost, includeSupplier);
        return Csv(string.Join(',', headers), rows.Select(row => string.Join(',', ExpiryExportCells(row, includeCost, includeSupplier).Select(CsvText))));
    }

    public async Task<byte[]> ExportExpiryPdfAsync(ExpiryReportRequest request, bool includeCost, bool includeSupplier, CancellationToken ct)
    {
        var first = await ExpiryReportAsync(request with { Page = 1, PageSize = 100 }, includeCost, includeSupplier, ct);
        if (first.Summary.TotalCount > 10000) throw ExportLimit("نتائج تقرير الصلاحية أكبر من الحد الآمن للتصدير (10,000 سجل). ضيّق البحث أو الفترة.");
        var rows = new List<ExpiryReportRow>(first.Items);
        for (var page = 2; rows.Count < first.Summary.TotalCount; page++)
            rows.AddRange((await ExpiryReportAsync(request with { Page = page, PageSize = 100 }, includeCost, includeSupplier, ct)).Items);
        var filters = ExpiryFilterSummary(request, first);
        var summary = $"منتهية: {first.Summary.ExpiredCount} · قربت تنتهي حتى {first.HorizonEndDate:yyyy-MM-dd}: {first.Summary.NearExpiryCount} · بدون تاريخ مثبت: {first.Summary.UnknownExpiryCount} · سارية بعد الفترة: {first.Summary.ValidCount}"
            + (includeCost ? $" · قيمة التكلفة المعروفة: {first.Summary.KnownCostValueText ?? "غير محسومة"} ج.م (معروفة {first.Summary.KnownCostCount}، جزئية {first.Summary.PartialCostCount}، غير محسومة {first.Summary.UnknownCostCount})" : "");
        return ExpiryReportPdfBuilder.Build("تقرير الصلاحية والتشغيلات", filters, summary,
            ExpiryExportHeaders(includeCost, includeSupplier),
            rows.Select(row => ExpiryExportCells(row, includeCost, includeSupplier)).ToArray(),
            clock.UtcNow, first.Summary.TotalCount, "الكميات بوحدة كل رصيد ولا تُجمع وحدات مختلفة");
    }

    private async Task<IReadOnlyList<ExpiryReportRow>> ReadAllExpiryRowsAsync(ExpiryReportRequest request, bool includeCost, bool includeSupplier, CancellationToken ct)
    {
        await using var snapshot = db.Database.CurrentTransaction is null
            ? await db.Database.BeginTransactionAsync(IsolationLevel.RepeatableRead, ct) : null;
        var first = await ExpiryReportAsync(request with { Page = 1, PageSize = 100 }, includeCost, includeSupplier, ct);
        if (first.Summary.TotalCount > 10000) throw ExportLimit("نتائج تقرير الصلاحية أكبر من الحد الآمن للتصدير (10,000 سجل). ضيّق البحث أو الفترة.");
        var rows = new List<ExpiryReportRow>(first.Items);
        for (var page = 2; rows.Count < first.Summary.TotalCount; page++)
            rows.AddRange((await ExpiryReportAsync(request with { Page = page, PageSize = 100 }, includeCost, includeSupplier, ct)).Items);
        if (snapshot is not null) await snapshot.CommitAsync(ct);
        return rows;
    }

    private static PharmaCore.Api.Modules.Inventory.Interfaces.InventoryExpiryBucket ParseExpiryBucket(string? bucket) =>
        string.IsNullOrWhiteSpace(bucket) || string.Equals(bucket, "All", StringComparison.OrdinalIgnoreCase)
            ? PharmaCore.Api.Modules.Inventory.Interfaces.InventoryExpiryBucket.All
            : Enum.TryParse<PharmaCore.Api.Modules.Inventory.Interfaces.InventoryExpiryBucket>(bucket, true, out var parsed)
                ? parsed
                : throw InvalidField("bucket", "حالة الصلاحية غير معروفة.");

    private static string ExpiryFilterSummary(ExpiryReportRequest request, ExpiryReportResponse report)
    {
        var bucket = request.Bucket switch
        {
            "Expired" => "منتهية الصلاحية",
            "NearExpiry" => "قربت تنتهي",
            "UnknownExpiry" => "بدون تاريخ صلاحية مثبت",
            "Valid" => "سارية بعد الفترة",
            _ => "كل الحالات"
        };
        var parts = new List<string> { $"الحالة: {bucket}", $"تاريخ العمل: {report.BusinessDate:yyyy-MM-dd} ({report.TimeZoneId})", $"نهاية فترة قرب الانتهاء: {report.HorizonEndDate:yyyy-MM-dd}" };
        if (request.ExpiryFrom.HasValue) parts.Add($"الصلاحية من: {request.ExpiryFrom:yyyy-MM-dd}");
        if (request.ExpiryTo.HasValue) parts.Add($"الصلاحية إلى: {request.ExpiryTo:yyyy-MM-dd}");
        if (request.StoreId.HasValue) parts.Add("مخزن محدد");
        if (!string.IsNullOrWhiteSpace(request.Search)) parts.Add($"بحث: {request.Search.Trim()}");
        if (request.IncludeZero) parts.Add("شامل الأرصدة المثبتة بصفر");
        return string.Join(" · ", parts);
    }

    private static string[] ExpiryExportHeaders(bool includeCost, bool includeSupplier)
    {
        var headers = new List<string> { "الصنف", "المخزن", "الكمية", "الوحدة", "تاريخ الصلاحية", "المتبقي (يوم)", "حالة الصلاحية", "رقم التشغيلة", "حالة البيع" };
        if (includeSupplier) headers.Add("المورد (آخر استلام مرحّل)");
        if (includeCost) { headers.Add("حالة التكلفة"); headers.Add("قيمة التكلفة المعروفة (ج.م)"); }
        return headers.ToArray();
    }

    private static string[] ExpiryExportCells(ExpiryReportRow row, bool includeCost, bool includeSupplier)
    {
        var quantity = row.ExactNumerator is not null && row.ExactDenominator is not null && row.ExactDenominator != "1"
            ? $"{row.ExactNumerator}/{row.ExactDenominator}"
            : row.QuantityText ?? "غير معتمد";
        var cells = new List<string>
        {
            row.ProductNameAr, row.StoreNameAr, quantity, row.UnitNameAr,
            row.ExpiryDate?.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture) ?? "غير مثبت",
            row.DaysRemaining?.ToString(CultureInfo.InvariantCulture) ?? "غير معروف",
            row.Bucket switch { "Expired" => "منتهية", "NearExpiry" => "قربت تنتهي", "UnknownExpiry" => "بدون تاريخ مثبت", _ => "سارية" },
            row.BatchReference ?? "غير مسجلة",
            row.Sellable ? "قابل للبيع" : "غير قابل للبيع"
        };
        if (includeSupplier)
            cells.Add(row.SupplierNameAr is null ? "غير مثبت من استلام مرحّل"
                : row.SupplierCount is > 1 ? $"{row.SupplierNameAr} (و{row.SupplierCount - 1} مورد آخر)" : row.SupplierNameAr);
        if (includeCost)
        {
            cells.Add(row.CostStatus switch { "Known" => "معروفة", "Partial" => "جزئية", _ => "غير محسومة" });
            cells.Add(row.KnownCostValueText ?? "غير محسومة");
        }
        return cells.ToArray();
    }

    public async Task<InventoryGroupedResponse> InventoryGroupsAsync(InventoryGroupedRequest request, CancellationToken ct)
    {
        if (!Enum.TryParse<PharmaCore.Api.Modules.Inventory.Interfaces.InventoryReportGroupDimension>(request.Dimension, true, out var dimension))
            throw InvalidField("dimension", "نوع تجميع المخزون غير مدعوم.");
        var scope = new PharmaCore.Api.Modules.Inventory.Interfaces.InventoryReportingQuery(request.Search, request.StoreId,
            request.Status, request.ExpiringBefore, request.ExpiringAfter, null, null, 1, 1);
        var result = await inventoryReportingReader.ReadGroupsAsync(new(scope, dimension, request.Page, request.PageSize), ct);
        return new(result.Dimension.ToString(), result.Items.Select(item => new InventoryGroupedItem(item.Key, item.Label,
            item.PositionCount, item.AvailablePositionCount, item.SellablePositionCount, item.EstablishedZeroCount, item.UnestablishedCount,
            item.PhysicalQuantityText, item.SellableQuantityText, item.QuantityIsExact, item.SellableQuantityIsExact, item.HasMixedUnits, item.UnitNameAr)).ToArray(), result.Page, result.PageSize,
            result.TotalGroupCount, result.FilteredPositionCount, result.AvailablePositionCount, result.SellablePositionCount,
            result.EstablishedZeroCount, result.UnestablishedCount);
    }

    public async Task<StockAvailabilityResponse> InventoryGroupDetailsAsync(InventoryGroupDetailsRequest request, CancellationToken ct)
    {
        if (!Enum.TryParse<PharmaCore.Api.Modules.Inventory.Interfaces.InventoryReportGroupDimension>(request.Dimension, true, out var dimension))
            throw InvalidField("dimension", "نوع تجميع المخزون غير مدعوم.");
        var scope = new PharmaCore.Api.Modules.Inventory.Interfaces.InventoryReportingQuery(request.Search, request.StoreId,
            request.Status, request.ExpiringBefore, request.ExpiringAfter, null, null, 1, 1);
        var group = new PharmaCore.Api.Modules.Inventory.Interfaces.InventoryGroupedQuery(scope, dimension, 1, 1);
        var result = await inventoryReportingReader.ReadGroupDetailsAsync(new(group, request.GroupKey, request.Page, request.PageSize), ct);
        return new(result.Items.Select(item => new StockAvailabilityRow(item.ProductId, item.ProductNameAr, item.StoreId,
            item.StoreNameAr, item.UnitId, item.UnitNameAr, item.QuantityText, item.ExactNumerator, item.ExactDenominator,
            item.ExpiryDate, item.BatchStatus, item.StockStatus, item.EvidenceSource, item.Sellable, item.NonSellableReason)).ToArray(), result.Page, result.PageSize,
            result.TotalCount, result.AvailableCount, result.SellableCount, result.EstablishedZeroCount, result.NotEstablishedCount, clock.UtcNow);
    }
    public async Task<HistoricalSalesResponse> HistoricalSalesAsync(HistoricalSalesRequest request, CancellationToken ct)
    {
        var result = await salesReportingReader.ReadHistoricalAsync(new(request.SourceTable, request.InsertedFrom, request.InsertedTo,
            request.CustomerId, request.StoreId, request.ProductId, request.Search, request.SortBy, request.SortDirection,
            request.Page, request.PageSize, IncludeCustomerIdentity: true, IncludeStoreIdentity: true, IncludeActorIdentity: true), ct);
        var items = result.Items.Select(item => new HistoricalSalesRow(item.Id, item.SourceTable, item.SourceRecordId,
            item.SourceDocumentNumber, item.SourceDocumentDate, item.SourceInsertedAt, item.CustomerAttribution, item.CustomerId,
            item.CustomerNameAr, item.StoreId, item.StoreNameAr, item.LineCount, item.MappedProductLineCount,
            "HISTORICAL_EVIDENCE_ONLY", item.SourceDocumentDate.HasValue ? "SOURCE_DOCUMENT_DATE" : "SOURCE_INSERTION_TIME_NOT_SALE_DATE",
            item.CashierSourceId, item.CashierEmployeeLinked, item.InsertActorSourceId, item.InsertActorEmployeeLinked)).ToArray();
        return new(items, result.Page, result.PageSize, result.TotalCount, result.TotalLineCount,
            result.MappedProductLineCount, result.UnmappedProductLineCount, clock.UtcNow);
    }

    public async Task<HistoricalSalesGroupedResponse> HistoricalSalesGroupsAsync(HistoricalSalesGroupedRequest request, CancellationToken ct)
    {
        if (!Enum.TryParse<PharmaCore.Api.Modules.Sales.Interfaces.HistoricalSalesGroupDimension>(request.Dimension, true, out var dimension))
            throw InvalidField("dimension", "نوع تجميع السجلات القديمة غير مدعوم.");
        var scope = new PharmaCore.Api.Modules.Sales.Interfaces.HistoricalSalesReadQuery(request.SourceTable, request.InsertedFrom,
            request.InsertedTo, request.CustomerId, request.StoreId, request.ProductId, request.Search, null, null,
            1, 1, true, true, true);
        var result = await salesReportingReader.ReadHistoricalGroupsAsync(new(scope, dimension, request.ActorRole, request.Page, request.PageSize), ct);
        return new(result.Dimension.ToString(), result.Items.Select(item => new HistoricalSalesGroupedItem(item.Key, item.Label,
            item.HeaderCount, item.LineCount, item.MappedLineCount)).ToArray(), result.Page, result.PageSize,
            result.TotalGroupCount, result.FilteredHeaderCount, result.FilteredLineCount, result.MappedLineCount, result.UnmappedLineCount);
    }

    public async Task<HistoricalSalesResponse> HistoricalSalesGroupDetailsAsync(HistoricalSalesGroupDetailsRequest request, CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(request.GroupKey)) throw InvalidField("groupKey", "اختار مجموعة لعرض تفاصيلها.");
        if (!Enum.TryParse<PharmaCore.Api.Modules.Sales.Interfaces.HistoricalSalesGroupDimension>(request.Dimension, true, out var dimension))
            throw InvalidField("dimension", "نوع تجميع السجلات القديمة غير مدعوم.");
        var scope = new PharmaCore.Api.Modules.Sales.Interfaces.HistoricalSalesReadQuery(request.SourceTable, request.InsertedFrom,
            request.InsertedTo, request.CustomerId, request.StoreId, request.ProductId, request.Search, "insertedAt", "asc",
            request.Page, request.PageSize, true, true, true, dimension, request.GroupKey, request.ActorRole);
        var result = await salesReportingReader.ReadHistoricalAsync(scope, ct);
        var rows = result.Items.Select(item => new HistoricalSalesRow(item.Id, item.SourceTable, item.SourceRecordId,
            item.SourceDocumentNumber, item.SourceDocumentDate, item.SourceInsertedAt, item.CustomerAttribution, item.CustomerId,
            item.CustomerNameAr, item.StoreId, item.StoreNameAr, item.LineCount, item.MappedProductLineCount,
            "HISTORICAL_EVIDENCE_ONLY", item.SourceDocumentDate.HasValue ? "SOURCE_DOCUMENT_DATE" : "SOURCE_INSERTION_TIME_NOT_SALE_DATE",
            item.CashierSourceId, item.CashierEmployeeLinked, item.InsertActorSourceId, item.InsertActorEmployeeLinked)).ToArray();
        return new(rows, result.Page, result.PageSize, result.TotalCount, result.TotalLineCount,
            result.MappedProductLineCount, result.UnmappedProductLineCount, clock.UtcNow);
    }

    public async Task<string> ExportSalesGroupsCsvAsync(SalesGroupedRequest request, CancellationToken ct, bool includeCustomerIdentity, bool includeEmployeeIdentity)
    {
        if (!Enum.TryParse<PharmaCore.Api.Modules.Sales.Interfaces.SalesReportGroupDimension>(request.Dimension, true, out var dimension)) throw InvalidField("dimension", "نوع التجميع غير مدعوم.");
        await using var snapshot = db.Database.CurrentTransaction is null ? await db.Database.BeginTransactionAsync(IsolationLevel.RepeatableRead, ct) : null;
        var scope = new PharmaCore.Api.Modules.Sales.Interfaces.SalesReportReadQuery(request.From, request.To, request.StoreId,
            request.CustomerId, request.Search, null, null, 1, 1, "day", includeCustomerIdentity);
        var all = new List<PharmaCore.Api.Modules.Sales.Interfaces.SalesGroupedReadRow>();
        PharmaCore.Api.Modules.Sales.Interfaces.SalesGroupedReadResult? first = null;
        for (var page = 1; ; page++)
        {
            var result = await salesReportingReader.ReadGroupsAsync(new(scope, dimension, page, 100, includeEmployeeIdentity), ct);
            first ??= result;
            if (result.TotalGroupCount > 10_000) throw ExportLimit("المجموعات أكبر من الحد الآمن للتصدير (10,000 مجموعة). ضيّق الفلاتر.");
            all.AddRange(result.Items);
            if (all.Count >= result.TotalGroupCount || result.Items.Count == 0) break;
        }
        if (first is null) throw ExportLimit("تعذر إنشاء التقرير.");
        await (snapshot?.CommitAsync(ct) ?? Task.CompletedTask);
        var rows = all.Select(item => string.Join(',', CsvText(item.Label), item.InvoiceCount.ToString(CultureInfo.InvariantCulture), item.SaleLineCount.ToString(CultureInfo.InvariantCulture), item.PaymentAllocationCount.ToString(CultureInfo.InvariantCulture), CsvText(item.InvoiceValueText ?? "غير متاح"), CsvText(item.LineValueText ?? "غير متاح"), CsvText(item.PaymentValueText ?? "غير متاح")));
        var totals = string.Join(',', CsvText("إجمالي النتائج المطابقة"), first.FilteredInvoiceCount.ToString(CultureInfo.InvariantCulture), first.FilteredLineCount.ToString(CultureInfo.InvariantCulture), first.FilteredPaymentAllocationCount.ToString(CultureInfo.InvariantCulture), CsvText(first.FilteredInvoiceValueText), CsvText(first.FilteredLineValueText), CsvText(first.FilteredPaymentValueText));
        return Csv("المجموعة,عدد الفواتير,سطور البيع,توزيعات الدفع,قيمة الفواتير,قيمة السطور,قيمة توزيعات الدفع", rows.Append(totals));
    }

    public async Task<string> ExportInventoryGroupsCsvAsync(InventoryGroupedRequest request, CancellationToken ct)
    {
        if (!Enum.TryParse<PharmaCore.Api.Modules.Inventory.Interfaces.InventoryReportGroupDimension>(request.Dimension, true, out var dimension)) throw InvalidField("dimension", "نوع تجميع المخزون غير مدعوم.");
        await using var snapshot = db.Database.CurrentTransaction is null ? await db.Database.BeginTransactionAsync(IsolationLevel.RepeatableRead, ct) : null;
        var scope = new PharmaCore.Api.Modules.Inventory.Interfaces.InventoryReportingQuery(request.Search, request.StoreId, request.Status,
            request.ExpiringBefore, request.ExpiringAfter, null, null, 1, 1);
        var all = new List<PharmaCore.Api.Modules.Inventory.Interfaces.InventoryGroupedRow>();
        PharmaCore.Api.Modules.Inventory.Interfaces.InventoryGroupedResult? first = null;
        for (var page = 1; ; page++)
        {
            var result = await inventoryReportingReader.ReadGroupsAsync(new(scope, dimension, page, 100), ct);
            first ??= result;
            if (result.TotalGroupCount > 10_000) throw ExportLimit("مجموعات المخزون أكبر من الحد الآمن للتصدير (10,000 مجموعة). ضيّق الفلاتر.");
            all.AddRange(result.Items);
            if (all.Count >= result.TotalGroupCount || result.Items.Count == 0) break;
        }
        if (first is null) throw ExportLimit("تعذر إنشاء التقرير.");
        await (snapshot?.CommitAsync(ct) ?? Task.CompletedTask);
        var rows = all.Select(item => string.Join(',', CsvText(item.Label), item.PositionCount.ToString(CultureInfo.InvariantCulture), item.AvailablePositionCount.ToString(CultureInfo.InvariantCulture), item.SellablePositionCount.ToString(CultureInfo.InvariantCulture), item.EstablishedZeroCount.ToString(CultureInfo.InvariantCulture), item.UnestablishedCount.ToString(CultureInfo.InvariantCulture), CsvText(item.PhysicalQuantityText ?? (item.HasMixedUnits ? "وحدات مختلفة" : "غير متاح")), CsvText(item.SellableQuantityText ?? "غير متاح")));
        var totals = string.Join(',', CsvText("إجمالي النتائج المطابقة"), first.FilteredPositionCount.ToString(CultureInfo.InvariantCulture), first.AvailablePositionCount.ToString(CultureInfo.InvariantCulture), first.SellablePositionCount.ToString(CultureInfo.InvariantCulture), first.EstablishedZeroCount.ToString(CultureInfo.InvariantCulture), first.UnestablishedCount.ToString(CultureInfo.InvariantCulture), CsvText("لا يُجمع الرصيد بين الوحدات"), CsvText("لا يُجمع الرصيد بين الوحدات"));
        return Csv("المجموعة,سجلات المخزون,متاح,قابل للبيع,مثبت بصفر,غير محسوم,الرصيد الفعلي,الرصيد القابل للبيع", rows.Append(totals));
    }

    public async Task<string> ExportHistoricalGroupsCsvAsync(HistoricalSalesGroupedRequest request, CancellationToken ct)
    {
        if (!Enum.TryParse<PharmaCore.Api.Modules.Sales.Interfaces.HistoricalSalesGroupDimension>(request.Dimension, true, out var dimension)) throw InvalidField("dimension", "نوع تجميع السجلات القديمة غير مدعوم.");
        await using var snapshot = db.Database.CurrentTransaction is null ? await db.Database.BeginTransactionAsync(IsolationLevel.RepeatableRead, ct) : null;
        var scope = new PharmaCore.Api.Modules.Sales.Interfaces.HistoricalSalesReadQuery(request.SourceTable, request.InsertedFrom, request.InsertedTo,
            request.CustomerId, request.StoreId, request.ProductId, request.Search, null, null, 1, 1, true, true, true);
        var all = new List<PharmaCore.Api.Modules.Sales.Interfaces.HistoricalSalesGroupedRow>();
        PharmaCore.Api.Modules.Sales.Interfaces.HistoricalSalesGroupedResult? first = null;
        for (var page = 1; ; page++)
        {
            var result = await salesReportingReader.ReadHistoricalGroupsAsync(new(scope, dimension, request.ActorRole, page, 100), ct);
            first ??= result;
            if (result.TotalGroupCount > 10_000) throw ExportLimit("المجموعات أكبر من الحد الآمن للتصدير (10,000 مجموعة). ضيّق الفلاتر.");
            all.AddRange(result.Items);
            if (all.Count >= result.TotalGroupCount || result.Items.Count == 0) break;
        }
        if (first is null) throw ExportLimit("تعذر إنشاء التقرير.");
        await (snapshot?.CommitAsync(ct) ?? Task.CompletedTask);
        var rows = all.Select(item => string.Join(',', CsvText(item.Label), item.HeaderCount.ToString(CultureInfo.InvariantCulture), item.LineCount.ToString(CultureInfo.InvariantCulture), item.MappedLineCount.ToString(CultureInfo.InvariantCulture), (item.LineCount - item.MappedLineCount).ToString(CultureInfo.InvariantCulture)));
        var totals = string.Join(',', CsvText("إجمالي الدليل المطابق"), first.FilteredHeaderCount.ToString(CultureInfo.InvariantCulture), first.FilteredLineCount.ToString(CultureInfo.InvariantCulture), first.MappedLineCount.ToString(CultureInfo.InvariantCulture), first.UnmappedLineCount.ToString(CultureInfo.InvariantCulture));
        return Csv("المجموعة,مستندات المصدر,سطور المصدر,مرتبطة بصنف,غير مرتبطة بصنف", rows.Append(totals));
    }

    private async Task<(DateOnly From, DateOnly To, List<PharmaCore.Api.Modules.Sales.Interfaces.SalesReportReadRow> Rows, PharmaCore.Api.Modules.Sales.Interfaces.SalesReportReadResult First)>
        ReadFullSalesAnalysisAsync(SalesAnalysisRequest request, CancellationToken ct, bool includeCustomerDetails)
    {
        // Same reader, filters and sort as the screen; page through the FULL
        // filtered result (never the visible page) under the 10,000-row cap.
        await using var snapshot = db.Database.CurrentTransaction is null
            ? await db.Database.BeginTransactionAsync(IsolationLevel.RepeatableRead, ct) : null;
        var from = request.From ?? pharmacyCalendar.GetBusinessDate(clock.UtcNow);
        var to = request.To ?? pharmacyCalendar.GetBusinessDate(clock.UtcNow);
        var rows = new List<PharmaCore.Api.Modules.Sales.Interfaces.SalesReportReadRow>();
        PharmaCore.Api.Modules.Sales.Interfaces.SalesReportReadResult? first = null;
        for (var page = 1; ; page++)
        {
            var result = await salesReportingReader.ReadAnalysisAsync(new(from, to, request.StoreId, request.CustomerId,
                request.Search, request.SortBy, request.SortDirection, page, 100, request.GroupBy ?? "day", includeCustomerDetails), ct);
            first ??= result;
            if (result.TotalCount > 10_000)
                throw new ApplicationBlockedException("التقرير أكبر من الحد الآمن للتصدير (10,000 فاتورة). ضيّق الفلاتر.", ["REPORT_EXPORT_RANGE_TOO_LARGE"]);
            rows.AddRange(result.Items);
            if (rows.Count >= result.TotalCount || result.Items.Count == 0) break;
        }
        if (snapshot is not null) await snapshot.CommitAsync(ct);
        return (from, to, rows, first!);
    }

    public async Task<byte[]> ExportSalesAnalysisPdfAsync(SalesAnalysisRequest request, CancellationToken ct, bool includeCustomerDetails = false)
    {
        var (from, to, rows, first) = await ReadFullSalesAnalysisAsync(request, ct, includeCustomerDetails);
        var pdfRows = rows.Select(row => new[]
        {
            row.DocumentNumber.ToString(CultureInfo.InvariantCulture),
            row.PostedAtUtc?.ToString("yyyy-MM-dd HH:mm", CultureInfo.InvariantCulture) ?? "",
            row.StoreNameAr, row.CustomerNameAr,
            row.LineCount.ToString(CultureInfo.InvariantCulture), row.TotalText,
        }).Append(["إجمالي النتائج المطابقة", "", "", "", "", first.TotalValueText]).ToArray();
        return ExpiryReportPdfBuilder.Build("تحليل المبيعات",
            $"الفترة: من {from:yyyy-MM-dd} إلى {to:yyyy-MM-dd} · وقت الإخراج: {clock.UtcNow:yyyy-MM-dd HH:mm} UTC",
            $"عدد السجلات: {first.TotalCount} · إجمالي فواتير البيع المرحلة شامل الخدمات: {first.TotalValueText} ج.م · الترتيب والفلاتر كما في الشاشة",
            ["رقم الفاتورة", "وقت الترحيل UTC", "المخزن", "العميل", "عدد السطور", "إجمالي الفاتورة شامل الخدمات"],
            pdfRows, clock.UtcNow, first.TotalCount);
    }

    public async Task<string> ExportSalesAnalysisCsvAsync(SalesAnalysisRequest request, CancellationToken ct, bool includeCustomerDetails = false)
    {
        var (from, to, rows, first) = await ReadFullSalesAnalysisAsync(request, ct, includeCustomerDetails);
        var generated = clock.UtcNow.ToString("O", CultureInfo.InvariantCulture);
        var body = rows.Select(row => string.Join(',',
            CsvText(row.DocumentNumber.ToString(CultureInfo.InvariantCulture)),
            CsvText(row.PostedAtUtc?.ToString("O", CultureInfo.InvariantCulture) ?? ""),
            CsvText(row.StoreNameAr), CsvText(row.CustomerNameAr),
            row.LineCount.ToString(CultureInfo.InvariantCulture), CsvText(row.TotalText), CsvText(row.Currency),
            CsvText(from.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture)),
            CsvText(to.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture)),
            CsvText(generated), first.TotalCount.ToString(CultureInfo.InvariantCulture)));
        var totals = string.Join(',', CsvText("إجمالي النتائج المطابقة"), CsvText(""), CsvText(""), CsvText(""),
            CsvText(""), CsvText(first.TotalValueText), CsvText("EGP"),
            CsvText(from.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture)),
            CsvText(to.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture)),
            CsvText(generated), first.TotalCount.ToString(CultureInfo.InvariantCulture));
        return Csv("رقم الفاتورة,وقت الترحيل,المخزن,العميل,عدد السطور,إجمالي الفاتورة شامل الخدمات,العملة,من تاريخ,إلى تاريخ,وقت الإخراج UTC,عدد السجلات",
            body.Append(totals));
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


    private static readonly (string Type, string LabelAr)[] CashTypeOrder =
    [
        ("CashDrawer", "درج النقدية"), ("Safe", "الخزنة"), ("InstaPay", "إنستاباي"),
        ("VodafoneCash", "فودافون كاش"), ("Wallet", "محفظة إلكترونية"),
        ("BankAccount", "حساب بنكي"), ("CardSettlement", "تسوية بطاقات"), ("Other", "أخرى"),
    ];

    private (string Period, string LabelAr, DateOnly From, DateOnly To) ResolveOwnerPeriod(OwnerDashboardRequest request, DateOnly today)
    {
        if (request.From.HasValue || request.To.HasValue)
        {
            var from = request.From ?? request.To!.Value;
            var to = request.To ?? request.From!.Value;
            if (to < from || to.DayNumber - from.DayNumber > 366)
                throw InvalidField("period", "الفترة لازم تكون صحيحة وبحد أقصى سنة.");
            return ("custom", "فترة محددة", from, to);
        }
        return (request.Period ?? "today").Trim().ToLowerInvariant() switch
        {
            "today" => ("today", "النهارده", today, today),
            "yesterday" => ("yesterday", "امبارح", today.AddDays(-1), today.AddDays(-1)),
            "last7days" or "7days" or "week" => ("last7days", "آخر 7 أيام", today.AddDays(-6), today),
            "thismonth" or "month" => ("thisMonth", "الشهر الحالي", new DateOnly(today.Year, today.Month, 1), today),
            "lastmonth" => ("lastMonth", "الشهر اللي فات",
                new DateOnly(today.Year, today.Month, 1).AddMonths(-1),
                new DateOnly(today.Year, today.Month, 1).AddDays(-1)),
            _ => throw InvalidField("period", "اختار النهارده أو امبارح أو آخر 7 أيام أو الشهر الحالي أو الشهر اللي فات."),
        };
    }

    public async Task<OwnerDashboardResponse> OwnerDashboardAsync(OwnerDashboardRequest request, ISet<string> permissions, CancellationToken ct)
    {
        bool Has(string permission) => permissions.Contains(permission);
        var now = clock.UtcNow;
        var today = pharmacyCalendar.GetBusinessDate(now);
        var (period, periodLabel, from, to) = ResolveOwnerPeriod(request, today);
        var fromUtc = pharmacyCalendar.GetStartOfBusinessDateUtc(from);
        var untilUtc = pharmacyCalendar.GetStartOfBusinessDateUtc(to.AddDays(1));

        await using var snapshot = db.Database.CurrentTransaction is null
            ? await db.Database.BeginTransactionAsync(IsolationLevel.RepeatableRead, ct) : null;

        OwnerDashboardSales? sales = null;
        OwnerDashboardProducts? products = null;
        PharmaCore.Api.Modules.Sales.Interfaces.SalesOwnerDashboardActivity? salesActivity = null;
        if (Has("sales.receipt.reprint"))
        {
            salesActivity = await salesReportingReader.ReadOwnerDashboardActivityAsync(fromUtc, untilUtc, ct);
            var netKnown = salesActivity.UnresolvedReturnCount == 0;
            sales = new(salesActivity.InvoiceCount, Fmt(salesActivity.InvoiceValue),
                Fmt(salesActivity.ProductLineValue), Fmt(salesActivity.ServiceIncome),
                Fmt(salesActivity.Discounts), salesActivity.ReturnsCount,
                Fmt(salesActivity.CommercialReturns), salesActivity.UnresolvedReturnCount,
                netKnown ? Fmt(salesActivity.InvoiceValue - salesActivity.CommercialReturns) : "",
                netKnown ? null : $"في {salesActivity.UnresolvedReturnCount} سطر مرتجع من غير رابط بسطر البيع الأصلي، فالصافي النهائي غير محسوم ومش هنعرضه كرقم مؤكد.");
            var page = await salesReportingReader.ReadOwnerProductPerformanceAsync(fromUtc, untilUtc,
                request.ProductSearch, request.ProductSortBy, request.ProductSortDirection,
                request.ProductPage, request.ProductPageSize, ct);
            products = new(page.Items.Select(row => new OwnerDashboardProductRow(row.ProductId, row.ProductNameAr,
                    row.UnitId, row.UnitNameAr, row.QuantityText, Fmt(row.LineValue), row.InvoiceCount, row.SaleLineCount)).ToArray(),
                page.Page, page.PageSize, page.TotalCount, Fmt(page.FilteredLineValue), page.FilteredInvoiceCount,
                (request.ProductSortBy ?? "value").Trim().ToLowerInvariant(),
                string.Equals(request.ProductSortDirection, "asc", StringComparison.OrdinalIgnoreCase) ? "asc" : "desc");
        }

        var canFinance = Has("reports.financial.view") && Has("cash.balances.view");
        var finance = canFinance || (Has("customers.financial.view") || Has("purchases.financial.view"))
            ? await cashFinancialReportingReader.ReadOwnerDashboardFinanceAsync(from, to, ct) : null;
        OwnerDashboardCollections? collections = canFinance && finance is not null
            ? new(Fmt(finance.Collections), finance.CollectionCount, finance.UndatedCollectionCount, Fmt(finance.UndatedCollections))
            : null;
        OwnerDashboardCash? cash = null;
        if (canFinance && finance is not null)
        {
            var byType = CashTypeOrder.Select(type =>
            {
                var slice = finance.CashByType.FirstOrDefault(x => x.Type == type.Type && x.Currency == "EGP" && x.IsActive);
                return new OwnerDashboardCashSlice(type.Type, type.LabelAr, "EGP", true,
                    slice?.AccountCount ?? 0, Fmt(slice?.Balance ?? 0m));
            }).ToArray();
            cash = new(Fmt(byType.Sum(x => decimal.Parse(x.BalanceText, CultureInfo.InvariantCulture))),
                byType,
                finance.InactiveEgpAccountsWithBalance,
                Fmt(finance.InactiveEgpBalance),
                finance.CashByType.Where(x => x.Currency != "EGP")
                    .Select(x => new OwnerDashboardCashSlice(x.Type, x.TypeLabelAr, x.Currency, x.IsActive, x.AccountCount, Fmt(x.Balance))).ToArray(),
                finance.PendingOpeningBalances, finance.ReconciliationExceptions);
        }
        OwnerDashboardPartyBalances? customers = Has("customers.financial.view") && finance is not null
            ? new(Fmt(finance.Customers.PositiveDirection), finance.Customers.PositiveCount,
                Fmt(finance.Customers.NegativeDirection), finance.Customers.NegativeCount, Fmt(finance.Customers.Net))
            : null;
        OwnerDashboardPartyBalances? suppliers = Has("purchases.financial.view") && finance is not null
            ? new(Fmt(finance.Suppliers.PositiveDirection), finance.Suppliers.PositiveCount,
                Fmt(finance.Suppliers.NegativeDirection), finance.Suppliers.NegativeCount, Fmt(finance.Suppliers.Net))
            : null;

        OwnerDashboardPurchases? purchases = null;
        OwnerDashboardHeld? held = null;
        PharmaCore.Api.Modules.SuppliersPurchases.Interfaces.PurchasesOwnerDashboardActivity? purchaseActivity = null;
        if (Has("purchases.view"))
        {
            purchaseActivity = await PurchasesReader.ReadOwnerDashboardActivityAsync(from, to, fromUtc, untilUtc, ct);
            purchases = new(purchaseActivity.PostedInvoiceCount, Fmt(purchaseActivity.PostedInvoiceValue), purchaseActivity.PostedReceiptCount);
        }
        if (salesActivity is not null || purchaseActivity is not null)
        {
            held = new(salesActivity?.HeldCount,
                salesActivity is null ? null : Fmt(salesActivity.HeldKnownValue),
                salesActivity?.HeldUnknownValueCount, salesActivity?.OldestHeldAtUtc,
                salesActivity?.OldestHeldAtUtc is { } oldestSale
                    ? Math.Max(0, today.DayNumber - pharmacyCalendar.GetBusinessDate(oldestSale).DayNumber) : null,
                purchaseActivity?.HeldCount,
                purchaseActivity is null ? null : Fmt(purchaseActivity.HeldValue),
                purchaseActivity?.OldestHeldAtUtc,
                purchaseActivity?.OldestHeldAtUtc is { } oldestPurchase
                    ? Math.Max(0, today.DayNumber - pharmacyCalendar.GetBusinessDate(oldestPurchase).DayNumber) : null,
                purchaseActivity?.PostingFailedCount);
        }

        OwnerDashboardInventory? inventory = null;
        if (Has("inventory.stock.view") && Has("inventory.stores.view"))
        {
            var expiry = await inventoryReportingReader.ReadExpiryAsync(new(
                null, null, PharmaCore.Api.Modules.Inventory.Interfaces.InventoryExpiryBucket.All,
                180, null, null, false, false, "expiry", "asc", 1, 1), ct);
            int? automatic = null, manual = null;
            if (Has("inventory.shortage.view") && shortageService is not null)
            {
                var shortagePage = await shortageService.QueryShortagesAsync(
                    new PharmaCore.Api.Modules.Inventory.DTOs.QueryInventoryShortagesRequest { Page = 1, PageSize = 1, Status = "Pending" }, ct);
                automatic = shortagePage.AutomaticCount;
                manual = shortagePage.ManualCount;
            }
            inventory = new(automatic is null ? null : automatic + manual, automatic, manual,
                expiry.Summary.ExpiredCount, expiry.Summary.NearExpiryCount, expiry.Summary.UnknownExpiryCount,
                180, expiry.HorizonEndDate);
        }

        OwnerDashboardAlertsSummary? alerts = null;
        if (Has("reports.owner-alerts.view") && ownerAlertsService is not null)
        {
            var alertResult = await ownerAlertsService.GetAsync(ct);
            alerts = new(alertResult.TotalCount, alertResult.CriticalCount, alertResult.WarningCount);
        }

        if (snapshot is not null) await snapshot.CommitAsync(ct);
        return new(period, periodLabel, from, to, today, pharmacyCalendar.TimeZoneId, now,
            sales, collections, purchases, held, cash, customers, suppliers, inventory, products, alerts);
    }

    private static IReadOnlyList<(string Section, string Metric, string Value, string Basis)> OwnerDashboardExportRows(OwnerDashboardResponse d)
    {
        var rows = new List<(string, string, string, string)>();
        void Add(string section, string metric, string value, string basis) => rows.Add((section, metric, value, basis));
        if (d.Sales is { } s)
        {
            Add("المبيعات", "إجمالي فواتير البيع المرحلة قبل المرتجعات (شامل الخدمات)", s.GrossInvoiceValueText, $"{s.InvoiceCount} فاتورة مرحلة في الفترة");
            Add("المبيعات", "مبيعات الأصناف بعد الخصم قبل المرتجعات", s.ProductLineValueText, "سطور الأصناف فقط");
            Add("المبيعات", "إيراد الخدمات الإضافية", s.ServiceIncomeText, "منفصل عن مبيعات الأصناف");
            Add("المبيعات", "خصومات مسجلة", s.DiscountsText, "خصم سطر وفاتورة محفوظ");
            Add("المبيعات", "مرتجعات تجارية مرحلة في الفترة", s.ReturnsValueText, $"{s.ReturnsCount} مستند مرتجع بتاريخ حدوث المرتجع");
            Add("المبيعات", "صافي المبيعات شامل الخدمات بعد مرتجعات الفترة", s.NetSalesUnavailableReasonAr is null ? s.NetSalesText : "غير محسوم", s.NetSalesUnavailableReasonAr ?? "إجمالي الفواتير ناقص مرتجعات الفترة");
        }
        if (d.Collections is { } c)
        {
            Add("التحصيلات", "تحصيلات عملاء مستلمة في الفترة", c.AmountText, $"{c.CollectionCount} عملية تحصيل، شامل زيادة بقت للعميل، وصافي عكس التحصيل");
            if (c.UndatedCollectionCount > 0)
                Add("التحصيلات", "تحصيلات من غير تاريخ عمل موثق (خارج الفترة)", c.UndatedAmountText, $"{c.UndatedCollectionCount} عملية لا تُنسب لأي فترة");
        }
        if (d.Purchases is { } p)
            Add("المشتريات", "قيمة فواتير الشراء المرحلة بتاريخ الفاتورة", p.PostedInvoiceValueText, $"{p.PostedInvoiceCount} فاتورة، {p.PostedReceiptCount} استلام مرحل في الفترة");
        if (d.Held is { } h)
        {
            if (h.HeldSalesCount is not null)
                Add("المعلق", "فواتير بيع معلقة الآن (قيمة معروفة)", h.HeldSalesKnownValueText ?? "غير محسومة", $"{h.HeldSalesCount} فاتورة، منها {h.HeldSalesUnknownValueCount} قيمتها غير محسومة، أقدمها من {h.OldestHeldSaleAgeDays} يوم، لا تدخل المبيعات");
            if (h.HeldPurchasesCount is not null)
                Add("المعلق", "فواتير شراء معلقة الآن", h.HeldPurchasesValueText ?? "غير محسومة", $"{h.HeldPurchasesCount} فاتورة، أقدمها من {h.OldestHeldPurchaseAgeDays} يوم، {h.PostingFailedPurchasesCount} فشل ترحيلها، لا تدخل المشتريات أو حساب المورد");
        }
        if (d.Cash is { } cash)
        {
            Add("النقدية", "إجمالي حسابات التشغيل النشطة بالجنيه", cash.OperatingEgpBalanceText, "مجموع الأنواع النشطة بالجنيه فقط");
            foreach (var slice in cash.ByType)
                Add("النقدية", slice.TypeLabelAr, slice.BalanceText, $"{slice.AccountCount} حساب نشط بالجنيه");
            Add("النقدية", "حسابات غير نشطة بالجنيه (استثناء)", cash.InactiveBalanceText, $"{cash.InactiveAccountsWithBalance} حساب غير نشط له رصيد، خارج إجمالي التشغيل");
            foreach (var slice in cash.NonEgp)
                Add("النقدية", $"{slice.TypeLabelAr} ({slice.Currency})", slice.BalanceText, "عملة غير الجنيه، لا تُجمع مع الجنيه");
            if (cash.PendingOpeningBalances > 0)
                Add("النقدية", "أرصدة افتتاحية مستنية اعتماد", cash.PendingOpeningBalances.ToString(CultureInfo.InvariantCulture), "لا تدخل الأرصدة قبل الاعتماد");
            if (cash.ReconciliationExceptions > 0)
                Add("النقدية", "استثناءات تسوية نقدية", cash.ReconciliationExceptions.ToString(CultureInfo.InvariantCulture), "فروق جرد محتاجة مراجعة");
        }
        if (d.Customers is { } customers)
        {
            Add("العملاء", "إجمالي عليه بعد خصم رصيد له لكل عميل", customers.PositiveDirectionText, $"{customers.PositiveCount} عميل عليه");
            Add("العملاء", "إجمالي له عند الصيدلية", customers.NegativeDirectionText, $"{customers.NegativeCount} عميل له");
            Add("العملاء", "صافي العملاء (عليه ناقص له)", customers.NetText, "الموجب يعني الصيدلية لها عند العملاء");
        }
        if (d.Suppliers is { } suppliers)
        {
            Add("الموردون", "إجمالي علينا للموردين", suppliers.PositiveDirectionText, $"{suppliers.PositiveCount} مورد علينا له");
            Add("الموردون", "إجمالي لنا عند الموردين", suppliers.NegativeDirectionText, $"{suppliers.NegativeCount} مورد لنا عنده رصيد");
            Add("الموردون", "صافي الموردين (علينا ناقص لنا)", suppliers.NetText, "الموجب يعني علينا للموردين");
        }
        if (d.Inventory is { } inventory)
        {
            Add("المخزون", "النواقص المفتوحة", inventory.ShortagesCount?.ToString(CultureInfo.InvariantCulture) ?? "غير متاح بالصلاحية الحالية", inventory.ShortagesCount is null ? "محتاجة صلاحية النواقص" : $"تلقائية {inventory.AutomaticShortagesCount}، مسجلة {inventory.ManualShortagesCount}");
            Add("المخزون", "أصناف منتهية الصلاحية", inventory.ExpiredCount.ToString(CultureInfo.InvariantCulture), "مراكز مخزون لها رصيد");
            Add("المخزون", $"أصناف قربت تنتهي خلال {inventory.ExpiryHorizonDays} يوم", inventory.NearExpiryCount.ToString(CultureInfo.InvariantCulture), $"حتى {inventory.ExpiryHorizonEndDate:yyyy-MM-dd}، نفس أفق تقرير الصلاحية");
            Add("المخزون", "أصناف من غير تاريخ صلاحية موثق", inventory.UnknownExpiryCount.ToString(CultureInfo.InvariantCulture), "مجهول لا يعني سليم");
        }
        if (d.Alerts is { } alerts)
            Add("التنبيهات", "تنبيهات محتاجة متابعة الآن", alerts.TotalCount.ToString(CultureInfo.InvariantCulture), $"حرجة {alerts.CriticalCount}، تحذير {alerts.WarningCount}");
        if (d.Products is { } products)
        {
            Add("أداء الأصناف (كل النتائج المطابقة)", "إجمالي قيمة سطور الأصناف المطابقة بعد الخصم", products.FilteredLineValueText, $"{products.TotalCount} صنف/وحدة في {products.FilteredInvoiceCount} فاتورة");
            foreach (var row in products.Items)
                Add("أداء الأصناف (كل النتائج المطابقة)", row.ProductNameAr, row.LineValueText,
                    $"الكمية {row.QuantityText} {row.UnitNameAr}، {row.InvoiceCount} فاتورة، الترتيب {products.SortBy} {products.SortDirection}");
        }
        return rows;
    }


    private async Task<OwnerDashboardResponse> ExpandOwnerDashboardProductsAsync(OwnerDashboardResponse dashboard, OwnerDashboardRequest request, CancellationToken ct)
    {
        if (dashboard.Products is null) return dashboard;
        if (dashboard.Products.TotalCount > 10_000)
            throw ExportLimit("أداء الأصناف أكبر من الحد الآمن للتصدير (10,000 صنف/وحدة). ضيّق البحث.");
        var fromUtc = pharmacyCalendar.GetStartOfBusinessDateUtc(dashboard.From);
        var untilUtc = pharmacyCalendar.GetStartOfBusinessDateUtc(dashboard.To.AddDays(1));
        var items = new List<OwnerDashboardProductRow>();
        for (var page = 1; ; page++)
        {
            var result = await salesReportingReader.ReadOwnerProductPerformanceAsync(fromUtc, untilUtc,
                request.ProductSearch, request.ProductSortBy, request.ProductSortDirection, page, 100, ct);
            items.AddRange(result.Items.Select(row => new OwnerDashboardProductRow(row.ProductId, row.ProductNameAr,
                row.UnitId, row.UnitNameAr, row.QuantityText, Fmt(row.LineValue), row.InvoiceCount, row.SaleLineCount)));
            if (items.Count >= result.TotalCount || result.Items.Count == 0) break;
        }
        return dashboard with { Products = dashboard.Products with { Items = items, Page = 1, PageSize = items.Count } };
    }

    public async Task<string> ExportOwnerDashboardCsvAsync(OwnerDashboardRequest request, ISet<string> permissions, CancellationToken ct)
    {
        // One repeatable-read snapshot for KPIs and the full product list alike.
        await using var snapshot = db.Database.CurrentTransaction is null
            ? await db.Database.BeginTransactionAsync(IsolationLevel.RepeatableRead, ct) : null;
        var dashboard = await ExpandOwnerDashboardProductsAsync(await OwnerDashboardAsync(request, permissions, ct), request, ct);
        if (snapshot is not null) await snapshot.CommitAsync(ct);
        var rows = OwnerDashboardExportRows(dashboard);
        if (rows.Count > 10_000) throw ExportLimit("لوحة المالك أكبر من الحد الآمن للتصدير (10,000 سجل).");
        var header = "القسم,المقياس,القيمة,الأساس والتوضيح,من تاريخ,إلى تاريخ,وقت الإخراج UTC,عدد السجلات";
        return Csv(header, rows.Select(row => string.Join(',',
            CsvText(row.Section), CsvText(row.Metric), CsvText(row.Value), CsvText(row.Basis),
            CsvText(dashboard.From.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture)),
            CsvText(dashboard.To.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture)),
            CsvText(dashboard.GeneratedAtUtc.ToString("O", CultureInfo.InvariantCulture)),
            rows.Count.ToString(CultureInfo.InvariantCulture))));
    }

    public async Task<byte[]> ExportOwnerDashboardPdfAsync(OwnerDashboardRequest request, ISet<string> permissions, CancellationToken ct)
    {
        await using var snapshot = db.Database.CurrentTransaction is null
            ? await db.Database.BeginTransactionAsync(IsolationLevel.RepeatableRead, ct) : null;
        var dashboard = await ExpandOwnerDashboardProductsAsync(await OwnerDashboardAsync(request, permissions, ct), request, ct);
        if (snapshot is not null) await snapshot.CommitAsync(ct);
        var rows = OwnerDashboardExportRows(dashboard);
        if (rows.Count > 10_000) throw ExportLimit("لوحة المالك أكبر من الحد الآمن للتصدير (10,000 سجل).");
        return ExpiryReportPdfBuilder.Build("لوحة متابعة الصيدلية",
            $"الفترة: {dashboard.PeriodLabelAr} من {dashboard.From:yyyy-MM-dd} إلى {dashboard.To:yyyy-MM-dd} ({dashboard.TimeZoneId}) · وقت الإخراج: {dashboard.GeneratedAtUtc:yyyy-MM-dd HH:mm} UTC",
            $"عدد السجلات: {rows.Count} · الأقسام الظاهرة حسب صلاحياتك فقط",
            ["القسم", "المقياس", "القيمة", "الأساس والتوضيح"],
            rows.Select(row => new[] { row.Section, row.Metric, row.Value, row.Basis }).ToArray(),
            dashboard.GeneratedAtUtc, rows.Count);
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
            .OrderByDescending(x => x.Value).ThenBy(x => x.ProductNameArSnapshot).Take(10)
            .Select(x => new ReportTopProduct(x.CatalogProductId, x.ProductNameArSnapshot, x.Count, x.Value.ToString("0.####", CultureInfo.InvariantCulture))).ToListAsync(ct);

        var inventoryCounts = await inventoryReportingReader.ReadAvailabilityAsync(new(null, null, null, null, null, "product", "asc", 1, 1), ct);
        var expiry = await inventoryReportingReader.ReadExpiryAsync(new(null, null,
            PharmaCore.Api.Modules.Inventory.Interfaces.InventoryExpiryBucket.All, 180, null, null, false, false, "expiry", "asc", 1, 1), ct);
        var expiredCount = expiry.Summary.ExpiredCount;
        var nearExpiryCount = expiry.Summary.NearExpiryCount;
        var returns = await db.SaleReturns.AsNoTracking().CountAsync(x => x.Status == SaleReturnStatus.Posted && x.CreatedAtUtc >= fromUtc && x.CreatedAtUtc < untilUtc, ct);
        var receipts = await db.GoodsReceipts.AsNoTracking().CountAsync(x => x.Status == GoodsReceiptStatus.Posted && x.PostedAtUtc >= fromUtc && x.PostedAtUtc < untilUtc, ct);
        return new(start, end, grouping, clock.UtcNow, salesSummary?.Count ?? 0, Fmt(salesSummary?.Value ?? 0), lines, previous?.Count ?? 0, Fmt(previous?.Value ?? 0), returns, receipts,
            inventoryCounts.AvailableCount, inventoryCounts.SellableCount, inventoryCounts.EstablishedZeroCount, expiredCount, nearExpiryCount,
            daily, top, ["الأصناف مرتبة بقيمة سطور البيع، وعدد السطور ليس كمية.", "قرب انتهاء الصلاحية خلال 180 يومًا، نفس أفق تقرير الصلاحية.", "تاريخ المبيعات التاريخية: وقت إدخال المصدر فقط ولا يمثل تاريخ البيع."], Fmt(peak));
    }

    public async Task<CostingSummaryResponse> CostingSummaryAsync(DateOnly? from, DateOnly? to, Guid? storeId, CancellationToken ct)
    {
        var end = to ?? pharmacyCalendar.GetBusinessDate(clock.UtcNow);
        var start = from ?? end.AddDays(-29);
        if (end < start || end.DayNumber - start.DayNumber > 366)
            throw new ApplicationValidationException(new Dictionary<string, string[]> { ["period"] = ["الفترة لازم تكون صحيحة وبحد أقصى سنة."] });
        var startUtc = pharmacyCalendar.GetStartOfBusinessDateUtc(start);
        var untilUtc = pharmacyCalendar.GetStartOfBusinessDateUtc(end.AddDays(1));
        var coverage = await salesReportingReader.ReadCostCoverageAsync(startUtc, untilUtc, storeId, ct);
        var activity = await inventoryReportingReader.ReadCostPeriodActivityAsync(startUtc, untilUtc, storeId, ct);
        var valuation = await inventoryReportingReader.ReadCostValuationAsync(storeId, ct);
        var movementReconcilesToSales = coverage.KnownCostSnapshotAmount == activity.ReleasedCost;
        var complete = coverage.SaleLineCount > 0 && coverage.PartialCostLineCount == 0 && coverage.UnknownCostLineCount == 0
            && activity.UnresolvedCostMovements == 0 && movementReconcilesToSales;
        return new CostingSummaryResponse(start, end, storeId, coverage.SaleLineCount, coverage.VerifiedCostLineCount,
            coverage.VerifiedZeroCostLineCount, coverage.PartialCostLineCount, coverage.UnknownCostLineCount,
            Fmt(coverage.CommercialLineValue), Fmt(coverage.KnownCostSnapshotAmount), Fmt(activity.ReleasedCost),
            Fmt(activity.SalesReturnReversal), activity.UnresolvedCostMovements, Fmt(valuation.KnownPhysicalValue),
            Fmt(valuation.KnownSellableValue), valuation.PositionCount, valuation.FullyKnownCostPositions,
            valuation.PartialCostPositions, valuation.UnknownCostPositions, complete,
            Fmt(activity.ReleasedCost - activity.SalesReturnReversal), movementReconcilesToSales);
    }

    public async Task<string> ExportCostingSummaryCsvAsync(DateOnly? from, DateOnly? to, Guid? storeId, CancellationToken ct)
    {
        var report = await CostingSummaryAsync(from, to, storeId, ct);
        static string Cell(string value) => "\"" + value.Replace("\"", "\"\"") + "\"";
        var rows = new (string Metric, string Value, string Meaning)[]
        {
            ("إجمالي قيمة سطور البيع", report.CommercialLineValueText, "إجمالي سطور الفواتير المرحلة ضمن الفترة"),
            ("تكلفة البيع المعروفة", report.ReleasedCostText, "قيمة التكلفة المعروفة حسب طبقات المخزون"),
            ("عكس تكلفة المرتجعات", report.SalesReturnCostReversalText, "التكلفة المعادة حسب رابط سطر البيع الأصلي"),
            (!report.HasSaleLines ? "لا توجد سطور بيع" : report.SaleCostCoverageComplete ? "صافي تكلفة البضاعة المباعة" : "صافي تكلفة البضاعة المعروفة جزئيًا",
                report.HasSaleLines ? report.NetCogsText : "—",
                !report.HasSaleLines ? "لا توجد فواتير بيع تشغيلية مرحلة في الفترة" : report.SaleCostCoverageComplete ? "التكلفة مكتملة للسجلات المطابقة" : "مجموع معروف فقط، التغطية غير مكتملة"),
            ("سطور البيع", report.SaleLineCount.ToString(CultureInfo.InvariantCulture), ""),
            ("تكلفة معروفة", report.VerifiedCostLineCount.ToString(CultureInfo.InvariantCulture), ""),
            ("صفر تكلفة مؤكد", report.VerifiedZeroCostLineCount.ToString(CultureInfo.InvariantCulture), ""),
            ("تكلفة جزئية", report.PartialCostLineCount.ToString(CultureInfo.InvariantCulture), ""),
            ("تكلفة غير محسومة", report.UnknownCostLineCount.ToString(CultureInfo.InvariantCulture), ""),
            ("حركات تكلفة غير محسومة", report.UnresolvedCostMovementCount.ToString(CultureInfo.InvariantCulture), ""),
            ("تطابق تكلفة سطور البيع مع حركات المخزون", report.SaleCostMovementReconciliationComplete ? "نعم" : "لا", "تطابق إجمالي تكلفة سطور البيع المعروفة مع تكلفة المخزون المسجلة")
        };
        var output = new System.Text.StringBuilder("المقياس,القيمة,التوضيح,من تاريخ,إلى تاريخ,المخزن\r\n");
        foreach (var row in rows)
            output.AppendJoin(',', Cell(row.Metric), Cell(row.Value), Cell(row.Meaning), Cell(report.From.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture)),
                Cell(report.To.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture)), Cell(report.StoreId?.ToString("D") ?? "كل المخازن")).Append("\r\n");
        return output.ToString();
    }

    public async Task<CostOfSalesResponse> CostOfSalesAsync(CostOfSalesRequest request, CancellationToken ct)
    {
        var (start, end, query) = ResolveCostOfSalesQuery(request.From, request.To, request.StoreId,
            request.Search, request.Dimension, request.Page, request.PageSize);
        var result = await salesReportingReader.ReadCostGroupsAsync(query, ct);
        var complete = result.SaleLineCount > 0 && result.PartialLineCount == 0
            && result.UnknownLineCount == 0 && result.UnresolvedReturnCostCount == 0;
        var groups = result.Items.Select(row =>
        {
            var netSales = row.CommercialLineValue - row.ReturnedCommercialValue;
            var completeProfit = row.PartialLineCount == 0 && row.UnknownLineCount == 0
                && row.UnresolvedReturnCostCount == 0 && row.UnresolvedReturnCommercialCount == 0 && netSales >= 0m;
            var netCogs = row.KnownCogs - row.ReturnedCogs;
            var grossProfit = completeProfit ? netSales - netCogs : (decimal?)null;
            var grossMargin = grossProfit.HasValue && netSales > 0m ? Fmt(grossProfit.Value * 100m / netSales) : null;
            return new CostOfSalesGroupItem(row.Key, row.Label, row.InvoiceCount, row.SaleLineCount,
                Fmt(row.CommercialLineValue), Fmt(row.RecordedDiscount), row.PriceOverrideCount, Fmt(row.PriceOverrideDelta), Fmt(row.ReturnedCommercialValue), Fmt(netSales),
                Fmt(row.KnownCogs), Fmt(row.ReturnedCogs), Fmt(netCogs), row.UnresolvedReturnCommercialCount,
                grossProfit.HasValue ? Fmt(grossProfit.Value) : null, grossMargin, completeProfit,
                row.VerifiedLineCount, row.VerifiedZeroLineCount, row.PartialLineCount, row.UnknownLineCount,
                row.UnresolvedReturnCostCount);
        }).ToArray();
        var netSalesTotal = result.CommercialLineValue - result.ReturnedCommercialValue;
        var profitabilityComplete = complete && result.UnresolvedReturnCommercialCount == 0 && netSalesTotal >= 0m;
        var netCogsTotal = result.KnownCogs - result.ReturnedCogs;
        var grossProfitTotal = profitabilityComplete ? netSalesTotal - netCogsTotal : (decimal?)null;
        var grossMarginTotal = grossProfitTotal.HasValue && netSalesTotal > 0m
            ? Fmt(grossProfitTotal.Value * 100m / netSalesTotal) : null;
        return new(start, end, request.StoreId, query.Grouping.ToString(), groups, result.Page, result.PageSize, result.TotalGroupCount,
            result.InvoiceCount, result.SaleLineCount, Fmt(result.CommercialLineValue), Fmt(result.RecordedDiscount), result.PriceOverrideCount, Fmt(result.PriceOverrideDelta),
            Fmt(result.ReturnedCommercialValue), Fmt(netSalesTotal), Fmt(result.KnownCogs), Fmt(result.ReturnedCogs), Fmt(netCogsTotal),
            result.UnresolvedReturnCommercialCount, "VERIFIED_MODERN_SALE_LINE_SNAPSHOTS",
            grossProfitTotal.HasValue ? Fmt(grossProfitTotal.Value) : null, grossMarginTotal, profitabilityComplete, result.VerifiedLineCount,
            result.VerifiedZeroLineCount, result.PartialLineCount, result.UnknownLineCount,
            result.UnresolvedReturnCostCount, complete);
    }

    public async Task<CostOfSalesGroupDetailsResponse> CostOfSalesGroupDetailsAsync(CostOfSalesGroupDetailsRequest request, CancellationToken ct)
    {
        var (start, end, query) = ResolveCostOfSalesQuery(request.From, request.To, request.StoreId,
            request.Search, request.Dimension, request.Page, request.PageSize);
        var result = await salesReportingReader.ReadCostGroupDetailsAsync(query, request.GroupKey, query.Page, query.PageSize, ct);
        return new(start, end, request.StoreId, result.Items.Select(row => new CostOfSalesLineItem(row.SaleId,
                row.InvoiceNumber, row.PostedAtUtc, row.ProductId, row.ProductNameAr, row.UnitId, row.UnitNameAr,
                row.QuantityNumerator, row.QuantityDenominator, row.QuantityText, Fmt(row.CommercialLineValue), Fmt(row.RecordedDiscount), row.IsPriceOverride, row.PriceOverrideReason, Fmt(row.PriceOverrideDelta),
                Fmt(row.ReturnedCommercialValue), row.UnresolvedReturnCommercialCount, row.CostStatus,
                row.KnownCogs.HasValue ? Fmt(row.KnownCogs.Value) : null, Fmt(row.ReturnedCogs),
                row.ReturnLineCount, row.UnresolvedReturnCostCount)).ToArray(), result.Page, result.PageSize,
            result.TotalCount, Fmt(result.CommercialLineValue), Fmt(result.ReturnedCommercialValue),
            result.UnresolvedReturnCommercialCount, Fmt(result.KnownCogs), Fmt(result.ReturnedCogs),
            result.VerifiedLineCount, result.VerifiedZeroLineCount, result.PartialLineCount,
            result.UnknownLineCount, result.UnresolvedReturnCostCount);
    }

    public async Task<string> ExportCostOfSalesCsvAsync(CostOfSalesRequest request, CancellationToken ct)
    {
        await using var snapshot = db.Database.CurrentTransaction is null
            ? await db.Database.BeginTransactionAsync(IsolationLevel.RepeatableRead, ct)
            : null;
        var first = await CostOfSalesAsync(request with { Page = 1, PageSize = 100 }, ct);
        if (first.TotalGroupCount > 10_000)
            throw new ApplicationValidationException(new Dictionary<string, string[]> { ["export"] = ["النتائج أكبر من حد التصدير 10,000 مجموعة. ضيّق البحث أو اختر مخزنًا."] });
        static string Cell(string value) => "\"" + value.Replace("\"", "\"\"") + "\"";
        var output = new System.Text.StringBuilder("نوع المجموعة,المجموعة,الفواتير,سطور البيع,قيمة البيع التجاري,الخصومات المسجلة,تجاوزات السعر,فرق سعر التجاوز عن السعر الأصلي,قيمة المرتجعات التجارية,صافي قيمة البيع,تكلفة البيع المعروفة,عكس تكلفة المرتجعات,صافي التكلفة المعروف,مساهمة الربح المعروفة,هامش الربح %,سطور غير محسومة,عكس تجاري غير محسوم\r\n");
        var pages = new List<CostOfSalesResponse> { first };
        for (var page = 2; (page - 1) * 100 < first.TotalGroupCount; page++)
            pages.Add(await CostOfSalesAsync(request with { Page = page, PageSize = 100 }, ct));
        foreach (var row in pages.SelectMany(page => page.Items))
            output.AppendJoin(',', Cell(first.Dimension == "Product" ? "الصنف" : "الفاتورة"), Cell(row.Label),
                Cell(row.InvoiceCount.ToString(CultureInfo.InvariantCulture)), Cell(row.SaleLineCount.ToString(CultureInfo.InvariantCulture)),
                Cell(row.CommercialLineValueText), Cell(row.RecordedDiscountText ?? "غير متاح"), Cell(row.PriceOverrideCount.ToString(CultureInfo.InvariantCulture)), Cell(row.PriceOverrideDeltaText), Cell(row.ReturnedCommercialValueText), Cell(row.NetCommercialSalesText),
                Cell(row.KnownCogsText), Cell(row.ReturnedCogsText), Cell(row.KnownNetCogsText),
                Cell(row.GrossProfitText ?? "غير مكتمل"), Cell(row.GrossMarginPercentText ?? "غير مكتمل"),
                Cell((row.PartialLineCount + row.UnknownLineCount).ToString(CultureInfo.InvariantCulture)),
                Cell(row.UnresolvedReturnCommercialCount.ToString(CultureInfo.InvariantCulture))).Append("\r\n");
        if (snapshot is not null) await snapshot.CommitAsync(ct);
        return output.ToString();
    }

    private (DateOnly Start, DateOnly End, PharmaCore.Api.Modules.Sales.Interfaces.SalesCostReportReadQuery Query)
        ResolveCostOfSalesQuery(DateOnly? from, DateOnly? to, Guid? storeId, string? search, string? dimension, int page, int pageSize)
    {
        var end = to ?? pharmacyCalendar.GetBusinessDate(clock.UtcNow);
        var start = from ?? end.AddDays(-29);
        if (end < start || end.DayNumber - start.DayNumber > 366)
            throw new ApplicationValidationException(new Dictionary<string, string[]> { ["period"] = ["الفترة لازم تكون صحيحة وبحد أقصى سنة."] });
        if (!Enum.TryParse<PharmaCore.Api.Modules.Sales.Interfaces.SalesCostReportGrouping>(dimension, true, out var grouping))
            grouping = PharmaCore.Api.Modules.Sales.Interfaces.SalesCostReportGrouping.Invoice;
        var normalizedSearch = NormalizeSearch(search);
        if (normalizedSearch?.Length > 120)
            throw new ApplicationValidationException(new Dictionary<string, string[]> { ["search"] = ["البحث لازم يكون 120 حرفًا أو أقل."] });
        var boundedPage = Math.Clamp(page, 1, 100_000);
        var boundedSize = Math.Clamp(pageSize, 1, 100);
        return (start, end, new(pharmacyCalendar.GetStartOfBusinessDateUtc(start),
            pharmacyCalendar.GetStartOfBusinessDateUtc(end.AddDays(1)), storeId, grouping,
            normalizedSearch, boundedPage, boundedSize));
    }

    private static InventoryCostStatus? ParseCostStatus(string? value)
    {
        if (string.IsNullOrWhiteSpace(value)) return null;
        if (Enum.TryParse<InventoryCostStatus>(value, true, out var status) && Enum.IsDefined(status)) return status;
        throw new ApplicationValidationException(new Dictionary<string, string[]> { ["costStatus"] = ["حالة التكلفة غير صالحة."] });
    }

    private static PharmaCore.Api.Modules.Inventory.Entities.InventoryLossReason? ParseLossReason(string? value)
    {
        if (string.IsNullOrWhiteSpace(value)) return null;
        if (Enum.GetNames<PharmaCore.Api.Modules.Inventory.Entities.InventoryLossReason>().Contains(value, StringComparer.OrdinalIgnoreCase)
            && Enum.TryParse<PharmaCore.Api.Modules.Inventory.Entities.InventoryLossReason>(value, true, out var reason)
            && reason != PharmaCore.Api.Modules.Inventory.Entities.InventoryLossReason.CountCorrection) return reason;
        throw new ApplicationValidationException(new Dictionary<string, string[]> { ["reason"] = ["سبب الهالك غير صالح."] });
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
        // Union of sale and return actors: an employee who only processed returns still appears.
        var saleByUser = sales.ToDictionary(x => x.UserId ?? Guid.Empty);
        var actorIds = sales.Select(x => x.UserId).Concat(returnGroups.Select(x => x.UserId)).Distinct().ToArray();
        return actorIds.Select(userId =>
        {
            var sale = saleByUser.GetValueOrDefault(userId ?? Guid.Empty);
            return new ReportEmployeePerformance(userId,
                userId.HasValue ? names.GetValueOrDefault(userId.Value, "حساب غير متاح") : "بدون تسجيل موظف",
                sale?.Count ?? 0, Fmt(sale?.Value ?? 0m),
                userId.HasValue ? returns.GetValueOrDefault(userId.Value) : unassignedReturns);
        }).OrderByDescending(x => x.SalesCount).ThenByDescending(x => x.ReturnsCount).ToList();
    }

    public async Task<ReportFinancialSummary> FinancialSummaryAsync(CancellationToken ct)
    {
        var today = pharmacyCalendar.GetBusinessDate(clock.UtcNow);
        var finance = await cashFinancialReportingReader.ReadOwnerDashboardFinanceAsync(today, today, ct);
        var operating = finance.CashByType.Where(x => x.IsActive && x.Currency == "EGP").Sum(x => x.Balance);
        var activeAccounts = finance.CashByType.Where(x => x.IsActive && x.Currency == "EGP").Sum(x => x.AccountCount);
        return new(activeAccounts, finance.InactiveEgpAccountsWithBalance, Fmt(operating),
            Fmt(finance.Customers.Net), Fmt(finance.Suppliers.Net),
            finance.PendingOpeningBalances, finance.ReconciliationExceptions);
    }

    public Task<PharmaCore.Api.Modules.CashFinancial.Interfaces.CashFinancialActivityResult> FinancialActivityAsync(DateOnly from, DateOnly to, Guid? storeId, Guid? accountId, string? search, string? movementType, int page, int pageSize, CancellationToken ct, bool includeOwnerCapital = false)
        => cashFinancialReportingReader.ReadActivityAsync(new(from, to, storeId, accountId, search, movementType, page, pageSize, includeOwnerCapital), ct);

    public Task<PharmaCore.Api.Modules.CashFinancial.Interfaces.FinancialCategoryActivityResult> FinancialCategoriesAsync(DateOnly from, DateOnly to, Guid? storeId, Guid? accountId, string? kind, string? search, int page, int pageSize, CancellationToken ct)
    {
        if (to < from || to.DayNumber - from.DayNumber > 366) throw InvalidField("period", "الفترة لازم تكون صحيحة وبحد أقصى سنة.");
        if (!string.IsNullOrWhiteSpace(kind) && !Enum.TryParse<FinancialDocumentKind>(kind, true, out _)) throw InvalidField("kind", "اختار مصروف أو إيراد آخر.");
        if (search?.Trim().Length > 120) throw InvalidField("search", "البحث لازم يكون 120 حرفًا أو أقل.");
        return cashFinancialReportingReader.ReadCategoryActivityAsync(new(from, to, storeId, accountId, kind, NormalizeSearch(search), Math.Clamp(page, 1, 100_000), Math.Clamp(pageSize, 1, 100)), ct);
    }

    public async Task<string> ExportFinancialCategoriesCsvAsync(DateOnly from, DateOnly to, Guid? storeId, Guid? accountId, string? kind, string? search, CancellationToken ct)
    {
        var first = await FinancialCategoriesAsync(from, to, storeId, accountId, kind, search, 1, 100, ct);
        if (first.TotalCategoryCount > 10_000) throw InvalidField("export", "التقرير أكبر من حد التصدير 10,000 تصنيف. ضيّق الفترة أو البحث.");
        var rows = first.Items.ToList();
        for (var page = 2; page <= first.TotalPages; page++)
            rows.AddRange((await FinancialCategoriesAsync(from, to, storeId, accountId, kind, search, page, 100, ct)).Items);
        static string Cell(string value) => CsvText(value);
        var output = rows.Select(x => string.Join(',', Cell(x.Kind == "Expense" ? "مصروف" : "إيراد آخر"), Cell(x.CategoryNameAr),
            Cell(x.DocumentCount.ToString(CultureInfo.InvariantCulture)), Cell(x.ReversedDocumentCount.ToString(CultureInfo.InvariantCulture)),
            Cell(x.OriginalAmountText), Cell(x.ReversalAmountText), Cell(x.NetAmountText)));
        return Csv("النوع,التصنيف,عدد المستندات,المستندات المعكوسة,إجمالي الأصل,إجمالي العكس,الصافي بعد العكس", output);
    }

    public Task<PharmaCore.Api.Modules.CashFinancial.Interfaces.CashierShiftReportResult> CashierShiftReportAsync(DateOnly from, DateOnly to, Guid? storeId, Guid? accountId, string? status, bool discrepanciesOnly, string? search, int page, int pageSize, CancellationToken ct)
    {
        if (to < from || to.DayNumber - from.DayNumber > 366) throw InvalidField("period", "الفترة لازم تكون صحيحة وبحد أقصى سنة.");
        if (!string.IsNullOrWhiteSpace(status) && !Enum.TryParse<CashierShiftStatus>(status, true, out _)) throw InvalidField("status", "حالة الوردية غير صالحة.");
        if (search?.Trim().Length > 120) throw InvalidField("search", "البحث لازم يكون 120 حرفًا أو أقل.");
        return cashFinancialReportingReader.ReadCashierShiftsAsync(new(from, to, storeId, accountId, status, discrepanciesOnly, NormalizeSearch(search), Math.Clamp(page, 1, 100_000), Math.Clamp(pageSize, 1, 100)), ct);
    }

    public async Task<string> ExportCashierShiftReportCsvAsync(DateOnly from, DateOnly to, Guid? storeId, Guid? accountId, string? status, bool discrepanciesOnly, string? search, CancellationToken ct)
    {
        var first = await CashierShiftReportAsync(from, to, storeId, accountId, status, discrepanciesOnly, search, 1, 100, ct);
        if (first.TotalCount > 10_000) throw InvalidField("export", "التقرير أكبر من حد التصدير 10,000 وردية. ضيّق الفترة أو البحث.");
        var rows = first.Items.ToList();
        for (var page = 2; page <= first.TotalPages; page++) rows.AddRange((await CashierShiftReportAsync(from, to, storeId, accountId, status, discrepanciesOnly, search, page, 100, ct)).Items);
        static string Cell(string? value) => CsvText(value ?? string.Empty);
        var output = rows.Select(x => string.Join(',', Cell(x.BusinessDate.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture)), Cell(x.AccountName), Cell(x.CashierDisplayName), Cell(ArabicShiftStatus(x.Status)), Cell(x.OpeningCountText), Cell(x.ExpectedClosingText), Cell(x.CountedClosingText), Cell(x.VarianceText), Cell(x.CloseReason), Cell(x.ReviewNote)));
        return Csv("التاريخ,الحساب,الكاشير,حالة الوردية,عد الافتتاح,المتوقع عند التقفيل,العد الفعلي,الفرق,سبب الفرق,ملاحظة المراجعة", output);
    }

    private static string ArabicShiftStatus(string status) => status switch { "Open" => "مفتوحة", "Closed" => "مقفولة", "NeedsReview" => "تحتاج مراجعة", "Reviewed" => "تمت المراجعة", _ => status };

    public Task<PharmaCore.Api.Modules.Sales.Interfaces.SalesPaymentFeeResult> PaymentFeesAsync(DateOnly from, DateOnly to, Guid? storeId, Guid? accountId, string? search, int page, int pageSize, CancellationToken ct)
    {
        if (to < from || to.DayNumber - from.DayNumber > 366) throw InvalidField("period", "الفترة لازم تكون صحيحة وبحد أقصى سنة.");
        if (search?.Trim().Length > 120) throw InvalidField("search", "البحث لازم يكون 120 حرفًا أو أقل.");
        return salesReportingReader.ReadPaymentFeesAsync(new(pharmacyCalendar.GetStartOfBusinessDateUtc(from), pharmacyCalendar.GetStartOfBusinessDateUtc(to.AddDays(1)),
            storeId, accountId, NormalizeSearch(search), Math.Clamp(page, 1, 100_000), Math.Clamp(pageSize, 1, 100)), ct);
    }

    public async Task<string> ExportPaymentFeesCsvAsync(DateOnly from, DateOnly to, Guid? storeId, Guid? accountId, string? search, CancellationToken ct)
    {
        await using var snapshot = db.Database.CurrentTransaction is null ? await db.Database.BeginTransactionAsync(IsolationLevel.RepeatableRead, ct) : null;
        var first = await PaymentFeesAsync(from, to, storeId, accountId, search, 1, 100, ct);
        if (first.TotalCount > 10_000) throw InvalidField("export", "نتائج رسوم الدفع أكبر من حد 10,000 تخصيص. ضيّق الفترة أو البحث.");
        var rows = first.Items.ToList();
        for (var page = 2; page <= first.TotalPages; page++) rows.AddRange((await PaymentFeesAsync(from, to, storeId, accountId, search, page, 100, ct)).Items);
        static string Cell(string? value) => CsvText(value ?? string.Empty);
        return Csv("التاريخ,الفاتورة,الحساب,وسيلة الدفع,قيمة الدفعة,إجمالي الرسوم,رسوم على العميل,رسوم على الصيدلية,سياسة الرسوم,سبب التجاوز,المستخدم",
            rows.Select(x => string.Join(',', Cell(x.PostedAtUtc.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture)), Cell(x.InvoiceNumber.ToString(CultureInfo.InvariantCulture)), Cell(x.AccountName), Cell(x.Method), Cell(x.AmountText), Cell(x.FeeAmountText), Cell(x.CustomerFeeAmountText), Cell(x.PharmacyFeeAmountText), Cell(x.FeePolicySnapshot), Cell(x.FeeOverrideReason), Cell(x.ActorDisplayName))));
    }

    public Task<PharmaCore.Api.Modules.Sales.Interfaces.SalesDiscountOverrideResult> SalesDiscountOverridesAsync(DateOnly from, DateOnly to, Guid? storeId, string? search, int page, int pageSize, CancellationToken ct)
    {
        if (to < from || to.DayNumber - from.DayNumber > 366) throw InvalidField("period", "الفترة لازم تكون صحيحة وبحد أقصى سنة.");
        if (search?.Trim().Length > 120) throw InvalidField("search", "البحث لازم يكون 120 حرفًا أو أقل.");
        return salesReportingReader.ReadDiscountOverridesAsync(new(pharmacyCalendar.GetStartOfBusinessDateUtc(from), pharmacyCalendar.GetStartOfBusinessDateUtc(to.AddDays(1)),
            storeId, NormalizeSearch(search), Math.Clamp(page, 1, 100_000), Math.Clamp(pageSize, 1, 100)), ct);
    }

    public async Task<string> ExportSalesDiscountOverridesCsvAsync(DateOnly from, DateOnly to, Guid? storeId, string? search, CancellationToken ct)
    {
        await using var snapshot = db.Database.CurrentTransaction is null ? await db.Database.BeginTransactionAsync(IsolationLevel.RepeatableRead, ct) : null;
        var first = await SalesDiscountOverridesAsync(from, to, storeId, search, 1, 100, ct);
        if (first.TotalActorCount > 10_000) throw InvalidField("export", "النتائج أكبر من حد 10,000 مستخدم. ضيّق الفترة أو البحث.");
        static string Cell(string? value) => CsvText(value ?? string.Empty);
        var output = new System.Text.StringBuilder("المستخدم,الفواتير,سطور البيع,الخصم الموزع على السطور,عدد تجاوزات السعر,فرق السعر عن السعر الأصلي\r\n");
        for (var page = 1; page <= first.TotalPages; page++)
        {
            var result = page == 1 ? first : await SalesDiscountOverridesAsync(from, to, storeId, search, page, 100, ct);
            foreach (var row in result.Items)
                output.AppendJoin(',', Cell(row.ActorDisplayName), Cell(row.InvoiceCount.ToString(CultureInfo.InvariantCulture)), Cell(row.SaleLineCount.ToString(CultureInfo.InvariantCulture)), Cell(row.DiscountAmountText), Cell(row.PriceOverrideCount.ToString(CultureInfo.InvariantCulture)), Cell(row.PriceOverrideDeltaText)).Append("\r\n");
        }
        return output.ToString();
    }

    public async Task<string> ExportFinancialActivityCsvAsync(DateOnly from, DateOnly to, Guid? storeId, Guid? accountId, string? search, string? movementType, CancellationToken ct, bool includeOwnerCapital = false)
    {
        var first = await FinancialActivityAsync(from, to, storeId, accountId, search, movementType, 1, 100, ct, includeOwnerCapital);
        if (first.TotalCount > 10_000) throw new ApplicationConflictException("نتيجة التصدير أكبر من الحد المسموح وهو 10,000 حركة؛ ضيّق الفترة أو الفلاتر.");
        var items = first.Items.ToList();
        for (var page = 2; page <= first.TotalPages; page++)
        {
            var next = await FinancialActivityAsync(from, to, storeId, accountId, search, movementType, page, 100, ct, includeOwnerCapital);
            items.AddRange(next.Items);
        }
        static string Cell(string value) => CsvText(value);
        var rows = items.Select(x => string.Join(',', Cell(x.BusinessDate.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture)), Cell(x.AccountName), Cell(x.MovementType), Cell(x.ClassificationCode ?? ""), Cell(x.AmountText), Cell(x.SourceModule), Cell(x.SourceDocumentId), Cell(x.Reason ?? ""), Cell(x.ActorDisplayName ?? "")));
        return Csv("التاريخ,الحساب,نوع الحركة,التصنيف,المبلغ,المصدر,المستند,السبب,المستخدم", rows);
    }

    public async Task<ReportMigrationSummary> MigrationSummaryAsync(CancellationToken ct)
    {
        var snapshot = await legacyImportReportingReader.ReadReportingSnapshotAsync(ct);
        var sales = await db.LegacySalesEvidence.AsNoTracking().CountAsync(ct);
        var purchases = await db.LegacyPurchaseEvidence.AsNoTracking().CountAsync(ct);
        return new(snapshot.FinancialEvidenceCount, snapshot.FinancialItemsNeedingReview, sales, purchases, snapshot.LastSuccessfulRefreshUtc);
    }

    public async Task<IReadOnlyList<ReportStockRow>> StockAsync(Guid? storeId, string? search, int limit, CancellationToken ct)
    {
        var page = await inventoryReportingReader.ReadAvailabilityAsync(new(search, storeId, null, null, null, "product", "asc", 1, Math.Clamp(limit, 1, 250)), ct);
        return page.Items.Select(x => new ReportStockRow(x.ProductId, x.ProductNameAr, x.StoreId, x.StoreNameAr, x.UnitId, x.UnitNameAr,
            x.QuantityText ?? "", x.ExactNumerator, x.ExactDenominator, x.ExpiryDate, x.StockStatus, x.EvidenceSource, x.Sellable, x.NonSellableReason)).ToArray();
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
        var totalCount = await query.CountAsync(ct);
        if (totalCount > 10000) throw new ApplicationBlockedException("عدد الفواتير أكبر من الحد الآمن للتصدير (10,000). ضيّق الفترة الزمنية.", ["REPORT_EXPORT_RANGE_TOO_LARGE"]);
        var totalValue = await query.SumAsync(x => (decimal?)x.Total, ct) ?? 0m;
        var rows = await query.OrderByDescending(x => x.PostedAtUtc).ThenByDescending(x => x.DocumentNumber).ThenByDescending(x => x.Id)
            .Select(x => new { x.DocumentNumber, x.PostedAtUtc, x.TotalText, x.Status }).ToListAsync(ct);
        var generated = clock.UtcNow.ToString("O", CultureInfo.InvariantCulture);
        var body = rows.Select(x => string.Join(',', CsvText(x.DocumentNumber.ToString(CultureInfo.InvariantCulture)),
            CsvText(x.PostedAtUtc?.ToString("O", CultureInfo.InvariantCulture) ?? ""), CsvText(x.TotalText), CsvText("مرحلة"),
            CsvText(from.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture)), CsvText(to.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture)),
            CsvText(generated), totalCount.ToString(CultureInfo.InvariantCulture)));
        var totals = string.Join(',', CsvText("إجمالي النتائج المطابقة"), CsvText(""), CsvText(Fmt(totalValue)), CsvText(""),
            CsvText(from.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture)), CsvText(to.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture)),
            CsvText(generated), totalCount.ToString(CultureInfo.InvariantCulture));
        return Csv("رقم الفاتورة,وقت الترحيل UTC,إجمالي الفاتورة شامل الخدمات,الحالة,من تاريخ,إلى تاريخ,وقت الإخراج UTC,عدد السجلات", body.Append(totals));
    }

    private async Task<OperatingResultPeriod> BuildOperatingResultPeriodAsync(int year, int month, DateOnly today, int categoryPage, int categoryPageSize, CancellationToken ct)
    {
        var from = new DateOnly(year, month, 1);
        var calendarEnd = from.AddMonths(1).AddDays(-1);
        var to = calendarEnd > today ? today : calendarEnd;
        var completeCalendarMonth = calendarEnd < today;
        var fromUtc = pharmacyCalendar.GetStartOfBusinessDateUtc(from);
        var untilUtc = pharmacyCalendar.GetStartOfBusinessDateUtc(to.AddDays(1));

        var sales = await salesReportingReader.ReadOperatingActivityAsync(fromUtc, untilUtc, ct);
        var costCoverage = await salesReportingReader.ReadCostCoverageAsync(fromUtc, untilUtc, null, ct);
        var costActivity = await inventoryReportingReader.ReadCostPeriodActivityAsync(fromUtc, untilUtc, null, ct);
        var losses = await inventoryReportingReader.ReadLossesAsync(new(fromUtc, untilUtc, null, null, 1, 1), ct);
        var categories = await cashFinancialReportingReader.ReadOperatingCategoriesAsync(from, to, categoryPage, categoryPageSize, ct);
        var salary = await employeeReportingReader.ReadMonthlySalaryTotalsAsync(year, month, ct);

        var netSales = sales.GrossSales - sales.Discounts - sales.CommercialReturns;
        var netCogs = costActivity.ReleasedCost - costActivity.SalesReturnReversal;
        var unknownOrPartialCostLines = costCoverage.UnknownCostLineCount + costCoverage.PartialCostLineCount;
        var costComplete = unknownOrPartialCostLines == 0 && costActivity.UnresolvedCostMovements == 0;
        var grossComplete = costComplete && sales.UnresolvedReturnCount == 0;
        var grossProfit = grossComplete ? netSales - netCogs : (decimal?)null;
        var grossMargin = grossProfit.HasValue && netSales > 0m ? Fmt(grossProfit.Value * 100m / netSales) : null;
        var totalOperatingExpenses = categories.OperatingExpenseTotal + sales.PharmacyPaymentFees;
        var operatingComplete = grossComplete && losses.UnknownCostCount == 0
            && salary.ActiveEmployeesWithUnknownSalary == 0 && salary.ActiveEmployeesWithoutPreparedObligation == 0;
        var operatingResult = operatingComplete
            ? grossProfit!.Value + sales.ServiceIncome - totalOperatingExpenses - salary.ObligationAmount - losses.KnownLossValue + categories.OtherOperatingIncomeTotal
            : (decimal?)null;

        return new(year, month, from, to, completeCalendarMonth,
            Fmt(sales.GrossSales), Fmt(sales.Discounts), Fmt(sales.CommercialReturns), Fmt(netSales),
            Fmt(netCogs), grossProfit.HasValue ? Fmt(grossProfit.Value) : null, grossMargin,
            Fmt(categories.OperatingExpenseTotal), Fmt(sales.PharmacyPaymentFees), Fmt(totalOperatingExpenses),
            Fmt(salary.ObligationAmount), Fmt(salary.PaidAmount), Fmt(salary.OutstandingAmount), Fmt(losses.KnownLossValue),
            Fmt(categories.OtherOperatingIncomeTotal), operatingResult.HasValue ? Fmt(operatingResult.Value) : null,
            costComplete, grossComplete, operatingComplete, unknownOrPartialCostLines, costActivity.UnresolvedCostMovements,
            sales.UnresolvedReturnCount, losses.UnknownCostCount, salary.ActiveEmployeesWithUnknownSalary,
            salary.ActiveEmployeesWithoutPreparedObligation, sales.InvoiceCount, sales.SaleLineCount,
            categories.TotalCategoryCount, salary.ObligationCount, Fmt(sales.ServiceIncome));
    }

    public async Task<OperatingResultResponse> OperatingResultAsync(OperatingResultRequest request, CancellationToken ct)
    {
        var today = pharmacyCalendar.GetBusinessDate(clock.UtcNow);
        if (request.Year is < 2000 or > 9999 || request.Month is < 1 or > 12 || new DateOnly(request.Year, request.Month, 1) > today)
            throw InvalidField("period", "اختار شهرًا حاليًا أو سابقًا صالحًا.");
        var page = new PageRequest(request.Page, request.PageSize);
        if (page.PageSize > 100) throw InvalidField("pageSize", "عدد التصنيفات في الصفحة لا يتجاوز 100.");
        await using var snapshot = db.Database.CurrentTransaction is null
            ? await db.Database.BeginTransactionAsync(IsolationLevel.RepeatableRead, ct)
            : null;
        var current = await BuildOperatingResultPeriodAsync(request.Year, request.Month, today, page.Page, page.PageSize, ct);
        var previous = current.IsCompleteCalendarMonth
            ? await BuildOperatingResultPeriodAsync(request.Month == 1 ? request.Year - 1 : request.Year,
                request.Month == 1 ? 12 : request.Month - 1, today, 1, 1, ct)
            : null;
        var categories = await cashFinancialReportingReader.ReadOperatingCategoriesAsync(current.From, current.To, page.Page, page.PageSize, ct);
        if (snapshot is not null) await snapshot.CommitAsync(ct);
        var comparisonAvailable = previous is not null;
        return new(current, previous, comparisonAvailable, comparisonAvailable ? "AVAILABLE" : "CURRENT_MONTH_IN_PROGRESS",
            categories.Items.Select(x => new OperatingResultCategory(x.CategoryId, x.Code, x.NameAr, x.Kind, Fmt(x.NetAmount), x.DocumentCount, x.EntryCount)).ToArray(),
            page.Page, page.PageSize, categories.TotalCategoryCount);
    }

    public async Task<OperatingResultDetailsResponse> OperatingResultDetailsAsync(int year, int month, Guid categoryId, int page, int pageSize, CancellationToken ct)
    {
        var today = pharmacyCalendar.GetBusinessDate(clock.UtcNow);
        if (year is < 2000 or > 9999 || month is < 1 or > 12 || new DateOnly(year, month, 1) > today)
            throw InvalidField("period", "اختار شهرًا حاليًا أو سابقًا صالحًا.");
        var pageRequest = new PageRequest(page, pageSize);
        if (pageRequest.PageSize > 100) throw InvalidField("pageSize", "عدد التفاصيل في الصفحة لا يتجاوز 100.");
        var from = new DateOnly(year, month, 1);
        var calendarEnd = from.AddMonths(1).AddDays(-1);
        var to = calendarEnd > today ? today : calendarEnd;
        var result = await cashFinancialReportingReader.ReadOperatingCategoryDetailsAsync(from, to, categoryId, pageRequest.Page, pageRequest.PageSize, ct);
        return new(categoryId, result.Items.Select(x => new OperatingResultDetail(x.EntryId.ToString("N"), x.FinancialDocumentId.ToString("N"),
            x.DocumentNumber, x.BusinessDate, x.CategoryCode, x.CategoryNameAr, x.Kind, x.Description, x.EntryKind, Fmt(x.Amount), x.SourceReference)).ToArray(),
            result.TotalCount, result.Page, result.PageSize);
    }

    public async Task<string> ExportOperatingResultCsvAsync(int year, int month, CancellationToken ct)
    {
        await using var snapshot = db.Database.CurrentTransaction is null
            ? await db.Database.BeginTransactionAsync(IsolationLevel.RepeatableRead, ct)
            : null;
        var report = await OperatingResultAsync(new(year, month, 1, 100), ct);
        if (report.TotalCategoryCount > 100) throw ExportLimit("عدد تصنيفات المصروف والدخل أكبر من حد التصدير.");
        static string Cell(string text) => CsvText(text);
        var period = report.Current;
        var rows = new List<string>
        {
            "نوع البند,المبلغ",
            $"{Cell("إجمالي البيع قبل الخصم")},{Cell(period.GrossSalesText)}",
            $"{Cell("خصومات البيع المسجلة")},{Cell(period.SalesDiscountsText)}",
            $"{Cell("المرتجعات التجارية")},{Cell(period.CommercialReturnsText)}",
            $"{Cell("صافي مبيعات الأصناف بعد الخصم والمرتجعات")},{Cell(period.NetSalesText)}",
            $"{Cell("صافي تكلفة البضاعة المباعة")},{Cell(period.KnownNetCogsText)}",
            $"{Cell("مجمل ربح الأصناف")},{Cell(period.GrossProfitText ?? "غير مكتمل")} ",
            $"{Cell("مصروفات الفئات")},{Cell(period.ClassifiedOperatingExpensesText)}",
            $"{Cell("رسوم الدفع على الصيدلية — ضمن المصروفات التشغيلية")},{Cell(period.PharmacyPaymentFeesText)}",
            $"{Cell("المرتبات الشهرية المستحقة")},{Cell(period.MonthlySalaryObligationsText)}",
            $"{Cell("تكلفة الهالك المسجلة")},{Cell(period.KnownInventoryLossesText)}",
            $"{Cell("إيراد الخدمات الإضافية")},{Cell(period.ServiceIncomeText)}",
            $"{Cell("إيرادات تشغيلية أخرى")},{Cell(period.OtherOperatingIncomeText)}",
            $"{Cell("نتيجة التشغيل")},{Cell(period.OperatingResultText ?? "غير مكتملة")}"
        };
        foreach (var category in report.Categories)
            rows.Add($"{Cell(category.Kind == "Expense" ? "مصروف: " + category.NameAr : "دخل: " + category.NameAr)},{Cell(category.NetAmountText)}");
        foreach (var category in report.Categories)
        {
            var details = await cashFinancialReportingReader.ReadOperatingCategoryDetailsAsync(period.From, period.To, category.CategoryId, 1, 100, ct);
            if (details.TotalCount > 10_000) throw ExportLimit("تفاصيل أحد التصنيفات أكبر من حد التصدير 10,000 حركة.");
            for (var nextPage = 2; (nextPage - 1) * 100 < details.TotalCount; nextPage++)
            {
                var next = await cashFinancialReportingReader.ReadOperatingCategoryDetailsAsync(period.From, period.To, category.CategoryId, nextPage, 100, ct);
                details = details with { Items = details.Items.Concat(next.Items).ToArray() };
            }
            foreach (var entry in details.Items)
                rows.Add($"{Cell(entry.EntryKind == "Reversal" ? "عكس" : category.Kind == "Expense" ? "مصروف" : "دخل")},{Cell(entry.Description)} {Cell(entry.DocumentNumber)} {Cell(entry.BusinessDate.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture))},{Cell(Fmt(entry.Amount))}");
        }
        if (snapshot is not null) await snapshot.CommitAsync(ct);
        return "\uFEFF" + string.Join("\r\n", rows);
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
        var isPlainNumber = System.Text.RegularExpressions.Regex.IsMatch(value, @"^-?\d+(\.\d+)?$");
        var safe = !isPlainNumber && (value.StartsWith('=') || value.StartsWith('+') || value.StartsWith('-') || value.StartsWith('@') || value.StartsWith('\t') || value.StartsWith('\r')) ? "'" + value : value;
        return "\"" + safe.Replace("\"", "\"\"", StringComparison.Ordinal) + "\"";
    }
    private static string Csv(string header, IEnumerable<string> rows) => "\uFEFF" + header + "\r\n" + string.Join("\r\n", rows);
    private static ApplicationValidationException InvalidField(string field, string message) => new(new Dictionary<string, string[]> { [field] = [message] });
    private static ApplicationBlockedException ExportLimit(string message) => new(message, ["REPORT_EXPORT_RANGE_TOO_LARGE"]);
    private static string Fmt(decimal value) => value.ToString("0.####", CultureInfo.InvariantCulture);
    private static string? PercentChange(decimal current, decimal previous) => previous == 0m ? null : Fmt((current - previous) * 100m / previous);
}
