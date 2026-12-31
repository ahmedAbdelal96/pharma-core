using System.Data;
using System.Globalization;
using Microsoft.EntityFrameworkCore;
using Npgsql;
using PharmaCore.Api.Common.Exceptions;
using PharmaCore.Api.Common.Pagination;
using PharmaCore.Api.Common.Time;
using PharmaCore.Api.Infrastructure.Database;
using PharmaCore.Api.Modules.Customers.Entities;
using PharmaCore.Api.Modules.Employees.Entities;
using PharmaCore.Api.Modules.Sales.Entities;
using PharmaCore.Api.Modules.Sales.Interfaces;

namespace PharmaCore.Api.Modules.Sales.Services;

/// <summary>Read-only PostgreSQL reporting projections owned by Sales.</summary>
public sealed partial class SalesReportingReader(
    PharmaCoreDbContext db,
    IPharmacyCalendar calendar) : ISalesReportingReader
{
    public async Task<SalesPaymentFeeResult> ReadPaymentFeesAsync(SalesPaymentFeeQuery query, CancellationToken cancellationToken = default)
    {
        if (query.FromUtc >= query.UntilUtc) throw new ApplicationValidationException(new Dictionary<string, string[]> { ["period"] = ["الفترة لازم تكون صحيحة."] });
        var page = new PageRequest(query.Page, query.PageSize);
        var allocations = db.SalePaymentAllocations.AsNoTracking().Where(x => x.SaleDocument.Status == SaleDocumentStatus.Posted
            && x.SaleDocument.PostedAtUtc >= query.FromUtc && x.SaleDocument.PostedAtUtc < query.UntilUtc
            && (x.FeeAmount != 0m || x.CustomerFeeAmount != 0m || x.PharmacyFeeAmount != 0m));
        if (query.StoreId.HasValue) allocations = allocations.Where(x => x.SaleDocument.StoreLocationId == query.StoreId.Value);
        if (query.AccountId.HasValue) allocations = allocations.Where(x => x.AccountId == query.AccountId.Value);
        var search = query.Search?.Trim();
        if (!string.IsNullOrEmpty(search)) allocations = allocations.Where(x => x.Method.Contains(search)
            || x.SaleDocument.DocumentNumber.ToString().Contains(search)
            || (x.FeeOverrideReason != null && x.FeeOverrideReason.Contains(search))
            || db.FinancialAccounts.Any(account => account.Id == x.AccountId && account.Name.Contains(search)));
        var total = await allocations.CountAsync(cancellationToken);
        var totals = await allocations.GroupBy(_ => 1).Select(group => new
        {
            Fee = group.Sum(x => x.FeeAmount),
            CustomerFee = group.Sum(x => x.CustomerFeeAmount),
            PharmacyFee = group.Sum(x => x.PharmacyFeeAmount),
        }).SingleOrDefaultAsync(cancellationToken);
        var rows = await allocations.OrderByDescending(x => x.SaleDocument.PostedAtUtc).ThenByDescending(x => x.SaleDocument.DocumentNumber).ThenBy(x => x.AllocationIndex)
            .Skip(page.Skip).Take(page.PageSize)
            .Select(x => new
            {
                x.Id, SaleId = x.SaleDocument.Id, x.SaleDocument.DocumentNumber, PostedAtUtc = x.SaleDocument.PostedAtUtc!.Value,
                x.SaleDocument.StoreLocationId, x.AccountId, Method = x.Method, x.AmountText, x.FeeAmountText, x.CustomerFeeAmountText,
                x.PharmacyFeeAmountText, x.FeePolicySnapshot, x.FeeOverrideReason, ActorUserId = x.SaleDocument.ActorUserId,
                AccountName = x.AccountId.HasValue ? db.FinancialAccounts.Where(a => a.Id == x.AccountId.Value).Select(a => a.Name).FirstOrDefault() : null,
            }).ToListAsync(cancellationToken);
        var actors = rows.Where(x => x.ActorUserId.HasValue).Select(x => x.ActorUserId!.Value).Distinct().ToArray();
        var names = actors.Length == 0 ? new Dictionary<Guid, string>() : await db.UserAccounts.AsNoTracking().Where(x => actors.Contains(x.Id)).ToDictionaryAsync(x => x.Id, x => x.DisplayName, cancellationToken);
        var items = rows.Select(x => new SalesPaymentFeeItem(x.Id, x.SaleId, x.DocumentNumber, x.PostedAtUtc, x.StoreLocationId,
            x.AccountId, x.AccountName, x.Method, x.AmountText, x.FeeAmountText, x.CustomerFeeAmountText, x.PharmacyFeeAmountText,
            x.FeePolicySnapshot, x.FeeOverrideReason, x.ActorUserId, x.ActorUserId is Guid actor && names.TryGetValue(actor, out var name) ? name : null)).ToArray();
        return new(calendar.GetBusinessDate(query.FromUtc), calendar.GetBusinessDate(query.UntilUtc.AddTicks(-1)), query.StoreId, query.AccountId,
            total, (totals?.Fee ?? 0m).ToString("0.####", CultureInfo.InvariantCulture), (totals?.CustomerFee ?? 0m).ToString("0.####", CultureInfo.InvariantCulture), (totals?.PharmacyFee ?? 0m).ToString("0.####", CultureInfo.InvariantCulture),
            items, page.Page, page.PageSize, (int)Math.Ceiling(total / (double)page.PageSize));
    }

    private sealed class SalesCostCoverageAggregate
    {
        public int SaleLineCount { get; set; }
        public int VerifiedCostLineCount { get; set; }
        public int VerifiedZeroCostLineCount { get; set; }
        public int PartialCostLineCount { get; set; }
        public int UnknownCostLineCount { get; set; }
        public decimal CommercialLineValue { get; set; }
        public decimal KnownCostSnapshotAmount { get; set; }
    }

    private sealed class SalesOperatingActivityAggregate
    {
        public int InvoiceCount { get; set; }
        public int SaleLineCount { get; set; }
        public decimal GrossSales { get; set; }
        public decimal Discounts { get; set; }
        public decimal CommercialReturns { get; set; }
        public int UnresolvedReturnCount { get; set; }
        public decimal PharmacyPaymentFees { get; set; }
        public int PharmacyFeeAllocationCount { get; set; }
        public decimal ServiceIncome { get; set; }
    }

    public async Task<SalesOperatingActivity> ReadOperatingActivityAsync(DateTimeOffset fromUtc, DateTimeOffset untilUtc, CancellationToken cancellationToken = default)
    {
        if (fromUtc >= untilUtc) throw new ApplicationValidationException(new Dictionary<string, string[]> { ["period"] = ["الفترة لازم تكون صحيحة."] });
        var row = await db.Database.SqlQuery<SalesOperatingActivityAggregate>($"""
            WITH return_values AS (
                SELECT result.return_line_id, result.created_at_utc,
                       result.cumulative_net_value - coalesce(lag(result.cumulative_net_value) OVER (
                           PARTITION BY result.original_sale_line_id ORDER BY result.created_at_utc, result.document_number, result.return_line_id), 0)::numeric AS amount
                FROM (
                    SELECT return_line.id AS return_line_id, return_document.created_at_utc, return_document.document_number,
                           return_line.original_sale_line_id, original.line_total,
                           round(original.line_total *
                               sum(return_line.exact_quantity_numerator::numeric / return_line.exact_quantity_denominator::numeric)
                                   OVER (PARTITION BY return_line.original_sale_line_id ORDER BY return_document.created_at_utc, return_document.document_number, return_line.id)
                               / nullif(original.exact_quantity_numerator::numeric / original.exact_quantity_denominator::numeric, 0), 4) AS cumulative_net_value
                    FROM sale_return_lines return_line
                    JOIN sale_returns return_document ON return_document.id = return_line.sale_return_id AND return_document.status = 'Posted'
                    JOIN sale_lines original ON original.id = return_line.original_sale_line_id
                ) result
            ), sales AS (
                SELECT count(DISTINCT sale.id)::int AS invoice_count, count(line.id)::int AS sale_line_count,
                       coalesce(sum(line.gross_amount), 0)::numeric AS gross_sales,
                       coalesce(sum(line.gross_amount - line.line_total), 0)::numeric AS discounts
                FROM sale_documents sale
                LEFT JOIN sale_lines line ON line.sale_document_id = sale.id
                WHERE sale.status = 'Posted' AND sale.posted_at_utc >= {fromUtc} AND sale.posted_at_utc < {untilUtc}
            ), returns AS (
                SELECT coalesce(sum(value.amount), 0)::numeric AS commercial_returns,
                       (SELECT count(*)::int FROM sale_return_lines rl JOIN sale_returns rd ON rd.id = rl.sale_return_id AND rd.status = 'Posted'
                        WHERE rd.created_at_utc >= {fromUtc} AND rd.created_at_utc < {untilUtc}
                          AND NOT EXISTS (SELECT 1 FROM sale_lines sl WHERE sl.id = rl.original_sale_line_id))::int AS unresolved_return_count
                FROM return_values value WHERE value.created_at_utc >= {fromUtc} AND value.created_at_utc < {untilUtc}
            ), service AS (
                SELECT coalesce(sum(additional_charge_total), 0)::numeric AS service_income
                FROM sale_documents
                WHERE status = 'Posted' AND posted_at_utc >= {fromUtc} AND posted_at_utc < {untilUtc}
            ), fees AS (
                SELECT coalesce(sum(allocation.pharmacy_fee_amount), 0)::numeric AS pharmacy_payment_fees,
                       count(*) FILTER (WHERE allocation.pharmacy_fee_amount <> 0)::int AS pharmacy_fee_allocation_count
                FROM sale_payment_allocations allocation
                JOIN sale_documents sale ON sale.id = allocation.sale_document_id AND sale.status = 'Posted'
                WHERE sale.posted_at_utc >= {fromUtc} AND sale.posted_at_utc < {untilUtc}
            )
            SELECT sales.invoice_count AS "InvoiceCount", sales.sale_line_count AS "SaleLineCount",
                   sales.gross_sales AS "GrossSales", sales.discounts AS "Discounts",
                   returns.commercial_returns AS "CommercialReturns", returns.unresolved_return_count AS "UnresolvedReturnCount",
                   fees.pharmacy_payment_fees AS "PharmacyPaymentFees", fees.pharmacy_fee_allocation_count AS "PharmacyFeeAllocationCount",
                   service.service_income AS "ServiceIncome"
            FROM sales CROSS JOIN returns CROSS JOIN fees CROSS JOIN service
            """).SingleAsync(cancellationToken);
        return new(calendar.GetBusinessDate(fromUtc), calendar.GetBusinessDate(untilUtc.AddTicks(-1)), row.InvoiceCount,
            row.SaleLineCount, row.GrossSales, row.Discounts, row.CommercialReturns, row.UnresolvedReturnCount,
            row.PharmacyPaymentFees, row.PharmacyFeeAllocationCount, row.ServiceIncome);
    }


    public async Task<SalesOwnerDashboardActivity> ReadOwnerDashboardActivityAsync(DateTimeOffset fromUtc, DateTimeOffset untilUtc, CancellationToken cancellationToken = default)
    {
        if (fromUtc >= untilUtc) throw new ApplicationValidationException(new Dictionary<string, string[]> { ["period"] = ["الفترة لازم تكون صحيحة."] });
        // One repeatable-read snapshot so invoice, line, return and held facts agree.
        await using var tx = db.Database.CurrentTransaction is null
            ? await db.Database.BeginTransactionAsync(IsolationLevel.RepeatableRead, cancellationToken) : null;
        var invoices = db.SaleDocuments.AsNoTracking()
            .Where(x => x.Status == SaleDocumentStatus.Posted && x.PostedAtUtc >= fromUtc && x.PostedAtUtc < untilUtc);
        var invoice = await invoices.GroupBy(_ => 1).Select(g => new
        {
            Count = g.Count(), Value = g.Sum(x => x.Total), Service = g.Sum(x => x.AdditionalChargeTotal),
        }).SingleOrDefaultAsync(cancellationToken);
        var operating = await ReadOperatingActivityAsync(fromUtc, untilUtc, cancellationToken);
        var returnsCount = await db.SaleReturns.AsNoTracking()
            .CountAsync(x => x.Status == SaleReturnStatus.Posted && x.CreatedAtUtc >= fromUtc && x.CreatedAtUtc < untilUtc, cancellationToken);
        var held = await db.HeldSales.AsNoTracking().Include(x => x.Lines)
            .Where(x => x.Status == HeldSaleStatus.Held)
            .OrderBy(x => x.CreatedAtUtc).ThenBy(x => x.Id)
            .ToListAsync(cancellationToken);
        var heldValues = held.Select(SalesMoneyMath.EstimatedHeldTotal).ToArray();
        if (tx is not null) await tx.CommitAsync(cancellationToken);
        return new(invoice?.Count ?? 0, invoice?.Value ?? 0m,
            (invoice?.Value ?? 0m) - (invoice?.Service ?? 0m), invoice?.Service ?? 0m,
            operating.Discounts, returnsCount, operating.CommercialReturns, operating.UnresolvedReturnCount,
            held.Count, heldValues.Where(x => x.HasValue).Sum(x => x!.Value),
            heldValues.Count(x => !x.HasValue), held.FirstOrDefault()?.CreatedAtUtc);
    }

    public async Task<SalesOwnerProductPage> ReadOwnerProductPerformanceAsync(DateTimeOffset fromUtc, DateTimeOffset untilUtc, string? search, string? sortBy, string? sortDirection, int page, int pageSize, CancellationToken cancellationToken = default)
    {
        if (fromUtc >= untilUtc) throw new ApplicationValidationException(new Dictionary<string, string[]> { ["period"] = ["الفترة لازم تكون صحيحة."] });
        var pageRequest = new PageRequest(page, pageSize);
        if (pageRequest.PageSize > 100) throw new ApplicationValidationException(new Dictionary<string, string[]> { ["pageSize"] = ["عدد الصفوف في الصفحة لا يتجاوز 100."] });
        var descending = !string.Equals(sortDirection, "asc", StringComparison.OrdinalIgnoreCase);
        if (!string.IsNullOrWhiteSpace(sortDirection) && sortDirection is not ("asc" or "desc")
            && !string.Equals(sortDirection, "asc", StringComparison.OrdinalIgnoreCase)
            && !string.Equals(sortDirection, "desc", StringComparison.OrdinalIgnoreCase))
            throw new ApplicationValidationException(new Dictionary<string, string[]> { ["sortDirection"] = ["اتجاه الترتيب تصاعدي أو تنازلي فقط."] });
        var sort = (sortBy ?? "value").Trim().ToLowerInvariant();
        if (sort is not ("value" or "quantity" or "name" or "invoices"))
            throw new ApplicationValidationException(new Dictionary<string, string[]> { ["sortBy"] = ["الترتيب بالقيمة أو الكمية أو الاسم أو عدد الفواتير فقط."] });
        var term = NormalizeSearch(search) ?? string.Empty;
        await using var tx = db.Database.CurrentTransaction is null
            ? await db.Database.BeginTransactionAsync(IsolationLevel.RepeatableRead, cancellationToken) : null;
        // Product x unit grain: quantities are summed only inside one unit, never across units.
        // Totals come from their own CTE cross-joined to the page, so a page beyond the
        // end (or an empty page) still reports the full-filter total, never zero.
        var rows = await db.Database.SqlQuery<SalesOwnerProductSqlRow>($"""
            WITH grouped AS (
                SELECT line.catalog_product_id AS product_id, max(line.product_name_ar_snapshot) AS product_name,
                       line.unit_definition_id AS unit_id, max(line.unit_name_ar_snapshot) AS unit_name,
                       sum(line.quantity_text::numeric) AS quantity,
                       sum(line.line_total) AS line_value,
                       count(DISTINCT line.sale_document_id)::int AS invoice_count,
                       count(*)::int AS line_count
                FROM sale_lines line
                JOIN sale_documents sale ON sale.id = line.sale_document_id AND sale.status = 'Posted'
                WHERE sale.posted_at_utc >= {fromUtc} AND sale.posted_at_utc < {untilUtc}
                  AND (NULLIF({term}, '') IS NULL OR strpos(lower(line.product_name_ar_snapshot), lower({term})) > 0)
                GROUP BY line.catalog_product_id, line.unit_definition_id
            ), totals AS (
                SELECT count(*)::int AS total_count, coalesce(sum(line_value), 0)::numeric AS filtered_value FROM grouped
            ), paged AS (
                SELECT * FROM grouped
                ORDER BY
                  CASE WHEN {sort} = 'quantity' AND {descending} THEN quantity END DESC NULLS LAST,
                  CASE WHEN {sort} = 'quantity' AND NOT {descending} THEN quantity END ASC NULLS LAST,
                  CASE WHEN {sort} = 'invoices' AND {descending} THEN invoice_count END DESC NULLS LAST,
                  CASE WHEN {sort} = 'invoices' AND NOT {descending} THEN invoice_count END ASC NULLS LAST,
                  CASE WHEN {sort} = 'name' AND {descending} THEN product_name END DESC NULLS LAST,
                  CASE WHEN {sort} = 'name' AND NOT {descending} THEN product_name END ASC NULLS LAST,
                  CASE WHEN {sort} = 'value' AND {descending} THEN line_value END DESC NULLS LAST,
                  CASE WHEN {sort} = 'value' AND NOT {descending} THEN line_value END ASC NULLS LAST,
                  product_name ASC, product_id ASC, unit_id ASC
                OFFSET {pageRequest.Skip} LIMIT {pageRequest.PageSize}
            )
            SELECT paged.product_id AS "ProductId", paged.product_name AS "ProductNameAr",
                   paged.unit_id AS "UnitId", paged.unit_name AS "UnitNameAr",
                   paged.quantity AS "Quantity", paged.line_value AS "LineValue",
                   paged.invoice_count AS "InvoiceCount", paged.line_count AS "SaleLineCount",
                   totals.total_count AS "TotalCount", totals.filtered_value AS "FilteredLineValue"
            FROM totals LEFT JOIN paged ON true
            ORDER BY
              CASE WHEN {sort} = 'quantity' AND {descending} THEN paged.quantity END DESC NULLS LAST,
              CASE WHEN {sort} = 'quantity' AND NOT {descending} THEN paged.quantity END ASC NULLS LAST,
              CASE WHEN {sort} = 'invoices' AND {descending} THEN paged.invoice_count END DESC NULLS LAST,
              CASE WHEN {sort} = 'invoices' AND NOT {descending} THEN paged.invoice_count END ASC NULLS LAST,
              CASE WHEN {sort} = 'name' AND {descending} THEN paged.product_name END DESC NULLS LAST,
              CASE WHEN {sort} = 'name' AND NOT {descending} THEN paged.product_name END ASC NULLS LAST,
              CASE WHEN {sort} = 'value' AND {descending} THEN paged.line_value END DESC NULLS LAST,
              CASE WHEN {sort} = 'value' AND NOT {descending} THEN paged.line_value END ASC NULLS LAST,
              paged.product_name ASC, paged.product_id ASC, paged.unit_id ASC
            """).ToListAsync(cancellationToken);
        var pattern = $"%{EscapeLike(term)}%";
        var filteredInvoices = await db.SaleDocuments.AsNoTracking()
            .Where(sale => sale.Status == SaleDocumentStatus.Posted && sale.PostedAtUtc >= fromUtc && sale.PostedAtUtc < untilUtc
                && (term == string.Empty || sale.Lines.Any(line => EF.Functions.ILike(line.ProductNameArSnapshot, pattern, "\\"))))
            .CountAsync(cancellationToken);
        if (tx is not null) await tx.CommitAsync(cancellationToken);
        var totalsRow = rows.FirstOrDefault();
        return new(rows.Where(x => x.ProductId.HasValue).Select(x => new SalesOwnerProductRow(x.ProductId!.Value, x.ProductNameAr ?? string.Empty,
                x.UnitId!.Value, x.UnitNameAr ?? string.Empty, Format(x.Quantity ?? 0m), x.LineValue ?? 0m,
                x.InvoiceCount ?? 0, x.SaleLineCount ?? 0)).ToArray(),
            pageRequest.Page, pageRequest.PageSize, totalsRow?.TotalCount ?? 0,
            totalsRow?.FilteredLineValue ?? 0m, filteredInvoices);
    }

    private sealed class SalesOwnerProductSqlRow
    {
        public Guid? ProductId { get; set; }
        public string? ProductNameAr { get; set; }
        public Guid? UnitId { get; set; }
        public string? UnitNameAr { get; set; }
        public decimal? Quantity { get; set; }
        public decimal? LineValue { get; set; }
        public int? InvoiceCount { get; set; }
        public int? SaleLineCount { get; set; }
        public int TotalCount { get; set; }
        public decimal FilteredLineValue { get; set; }
    }

    public async Task<IReadOnlyList<SalesProductActivity>> ReadProductActivityAsync(DateTimeOffset fromUtc, DateTimeOffset untilUtc, Guid? storeId, CancellationToken cancellationToken = default)
    {
        if (fromUtc >= untilUtc) throw new ApplicationValidationException(new Dictionary<string, string[]> { ["period"] = ["الفترة لازم تكون صحيحة."] });
        var query = db.SaleLines.AsNoTracking().Where(line => line.SaleDocument.Status == SaleDocumentStatus.Posted && line.SaleDocument.PostedAtUtc < untilUtc);
        if (storeId.HasValue) query = query.Where(line => line.SaleDocument.StoreLocationId == storeId.Value);
        return await query
            .GroupBy(line => line.CatalogProductId)
            .Select(group => new SalesProductActivity(group.Key,
                group.Count(line => line.SaleDocument.PostedAtUtc >= fromUtc), group.Count(), group.Max(line => line.SaleDocument.PostedAtUtc)))
            .ToListAsync(cancellationToken);
    }

    private sealed class SalesDiscountOverrideSqlRow
    {
        public bool HasGroup { get; set; }
        public Guid? ActorUserId { get; set; }
        public string ActorDisplayName { get; set; } = string.Empty;
        public int InvoiceCount { get; set; }
        public int SaleLineCount { get; set; }
        public decimal DiscountAmount { get; set; }
        public int PriceOverrideCount { get; set; }
        public decimal PriceOverrideDelta { get; set; }
        public int TotalActorCount { get; set; }
        public int TotalInvoiceCount { get; set; }
        public int TotalSaleLineCount { get; set; }
        public decimal TotalDiscountAmount { get; set; }
        public int TotalPriceOverrideCount { get; set; }
        public decimal TotalPriceOverrideDelta { get; set; }
    }

    public async Task<SalesDiscountOverrideResult> ReadDiscountOverridesAsync(SalesDiscountOverrideQuery query, CancellationToken cancellationToken = default)
    {
        if (query.FromUtc >= query.UntilUtc) throw new ApplicationValidationException(new Dictionary<string, string[]> { ["period"] = ["الفترة لازم تكون صحيحة."] });
        var page = new PageRequest(query.Page, query.PageSize);
        var search = query.Search?.Trim() ?? string.Empty;
        var store = query.StoreId?.ToString("D") ?? string.Empty;
        var sql = $"""
            WITH scoped AS (
                SELECT sale.id AS sale_id, sale.actor_user_id, coalesce(actor.display_name, 'غير محدد') AS actor_display_name,
                       greatest(line.gross_amount - line.line_total, 0)::numeric AS discount_amount, line.is_price_override,
                       CASE WHEN line.is_price_override THEN round((line.original_unit_price - line.unit_price)
                           * line.exact_quantity_numerator::numeric / line.exact_quantity_denominator::numeric, 4) ELSE 0 END AS price_override_delta
                FROM sale_documents sale
                JOIN sale_lines line ON line.sale_document_id = sale.id
                LEFT JOIN user_accounts actor ON actor.id = sale.actor_user_id
                WHERE sale.status = 'Posted' AND sale.posted_at_utc >= @from_utc AND sale.posted_at_utc < @until_utc
                  AND (NULLIF(@store_id, '') IS NULL OR sale.store_location_id = CAST(NULLIF(@store_id, '') AS uuid))
                  AND (@search = '' OR sale.document_number::text ILIKE '%' || @search || '%'
                       OR line.product_name_ar_snapshot ILIKE '%' || @search || '%')
                  AND (line.gross_amount > line.line_total OR line.is_price_override)
            ), groups AS (
                SELECT actor_user_id, actor_display_name, count(DISTINCT sale_id)::int AS invoice_count, count(*)::int AS sale_line_count,
                       coalesce(sum(discount_amount), 0)::numeric AS discount_amount,
                       count(*) FILTER (WHERE is_price_override)::int AS price_override_count,
                       coalesce(sum(price_override_delta), 0)::numeric AS price_override_delta
                FROM scoped GROUP BY actor_user_id, actor_display_name
            ), overall AS (
                SELECT count(DISTINCT sale_id)::int AS invoice_count, count(*)::int AS sale_line_count,
                       coalesce(sum(discount_amount), 0)::numeric AS discount_amount,
                       count(*) FILTER (WHERE is_price_override)::int AS price_override_count,
                       coalesce(sum(price_override_delta), 0)::numeric AS price_override_delta,
                       (SELECT count(*)::int FROM groups) AS actor_count
                FROM scoped
            )
            SELECT paged.invoice_count IS NOT NULL AS "HasGroup",
                   paged.actor_user_id AS "ActorUserId", coalesce(paged.actor_display_name, 'غير محدد') AS "ActorDisplayName",
                   coalesce(paged.invoice_count, 0)::int AS "InvoiceCount", coalesce(paged.sale_line_count, 0)::int AS "SaleLineCount",
                   coalesce(paged.discount_amount, 0)::numeric AS "DiscountAmount", coalesce(paged.price_override_count, 0)::int AS "PriceOverrideCount",
                   coalesce(paged.price_override_delta, 0)::numeric AS "PriceOverrideDelta", overall.actor_count AS "TotalActorCount",
                   overall.invoice_count AS "TotalInvoiceCount", overall.sale_line_count AS "TotalSaleLineCount",
                   overall.discount_amount AS "TotalDiscountAmount", overall.price_override_count AS "TotalPriceOverrideCount",
                   overall.price_override_delta AS "TotalPriceOverrideDelta"
            FROM overall LEFT JOIN (
                SELECT groups.*, count(*) OVER()::int AS total_actor_count
                FROM groups ORDER BY groups.actor_display_name, groups.actor_user_id NULLS LAST OFFSET @skip LIMIT @take
            ) paged ON true
            """;
        var rows = await db.Database.SqlQueryRaw<SalesDiscountOverrideSqlRow>(sql,
            new NpgsqlParameter("from_utc", query.FromUtc), new NpgsqlParameter("until_utc", query.UntilUtc),
            new NpgsqlParameter("store_id", store), new NpgsqlParameter("search", search),
            new NpgsqlParameter("skip", page.Skip), new NpgsqlParameter("take", page.PageSize)).ToListAsync(cancellationToken);
        int invoiceCount = 0, lineCount = 0, overrideCount = 0, actorCount = 0;
        decimal discountAmount = 0m, overrideDelta = 0m;
        if (rows.Count > 0)
        {
            var totals = rows[0];
            invoiceCount = totals.TotalInvoiceCount; lineCount = totals.TotalSaleLineCount; discountAmount = totals.TotalDiscountAmount;
            overrideCount = totals.TotalPriceOverrideCount; overrideDelta = totals.TotalPriceOverrideDelta; actorCount = totals.TotalActorCount;
        }
        var items = rows.Where(x => x.HasGroup).Select(x => new SalesDiscountOverrideItem(x.ActorUserId, x.ActorDisplayName, x.InvoiceCount, x.SaleLineCount,
            x.DiscountAmount.ToString("0.####", CultureInfo.InvariantCulture), x.PriceOverrideCount, x.PriceOverrideDelta.ToString("0.####", CultureInfo.InvariantCulture))).ToArray();
        return new(calendar.GetBusinessDate(query.FromUtc), calendar.GetBusinessDate(query.UntilUtc.AddTicks(-1)), query.StoreId, invoiceCount, lineCount,
            discountAmount.ToString("0.####", CultureInfo.InvariantCulture), overrideCount, overrideDelta.ToString("0.####", CultureInfo.InvariantCulture), actorCount,
            items, page.Page, page.PageSize, (int)Math.Ceiling(actorCount / (double)page.PageSize));
    }

    private sealed class SalesCostGroupSqlRow
    {
        public string Key { get; set; } = string.Empty;
        public string Label { get; set; } = string.Empty;
        public int GroupInvoiceCount { get; set; }
        public int GroupSaleLineCount { get; set; }
        public decimal GroupCommercialLineValue { get; set; }
        public decimal GroupRecordedDiscount { get; set; }
        public int GroupPriceOverrideCount { get; set; }
        public decimal GroupPriceOverrideDelta { get; set; }
        public decimal GroupReturnedCommercialValue { get; set; }
        public int GroupUnresolvedReturnCommercialCount { get; set; }
        public decimal GroupKnownCogs { get; set; }
        public decimal GroupReturnedCogs { get; set; }
        public int GroupVerifiedLineCount { get; set; }
        public int GroupVerifiedZeroLineCount { get; set; }
        public int GroupPartialLineCount { get; set; }
        public int GroupUnknownLineCount { get; set; }
        public int GroupUnresolvedReturnCostCount { get; set; }
        public int TotalGroupCount { get; set; }
        public int TotalInvoiceCount { get; set; }
        public int TotalSaleLineCount { get; set; }
        public decimal TotalCommercialLineValue { get; set; }
        public decimal TotalRecordedDiscount { get; set; }
        public int TotalPriceOverrideCount { get; set; }
        public decimal TotalPriceOverrideDelta { get; set; }
        public decimal TotalReturnedCommercialValue { get; set; }
        public int TotalUnresolvedReturnCommercialCount { get; set; }
        public decimal TotalKnownCogs { get; set; }
        public decimal TotalReturnedCogs { get; set; }
        public int TotalVerifiedLineCount { get; set; }
        public int TotalVerifiedZeroLineCount { get; set; }
        public int TotalPartialLineCount { get; set; }
        public int TotalUnknownLineCount { get; set; }
        public int TotalUnresolvedReturnCostCount { get; set; }
    }
    private sealed class SalesCostLineSqlRow
    {
        public Guid SaleId { get; set; }
        public long InvoiceNumber { get; set; }
        public DateTimeOffset PostedAtUtc { get; set; }
        public Guid ProductId { get; set; }
        public string ProductNameAr { get; set; } = string.Empty;
        public Guid UnitId { get; set; }
        public string UnitNameAr { get; set; } = string.Empty;
        public string QuantityNumerator { get; set; } = string.Empty;
        public string QuantityDenominator { get; set; } = string.Empty;
        public string QuantityText { get; set; } = string.Empty;
        public decimal CommercialLineValue { get; set; }
        public decimal RecordedDiscount { get; set; }
        public bool IsPriceOverride { get; set; }
        public string? PriceOverrideReason { get; set; }
        public decimal PriceOverrideDelta { get; set; }
        public decimal ReturnedCommercialValue { get; set; }
        public int UnresolvedReturnCommercialCount { get; set; }
        public string CostStatus { get; set; } = string.Empty;
        public decimal? KnownCogs { get; set; }
        public decimal ReturnedCogs { get; set; }
        public int ReturnLineCount { get; set; }
        public int UnresolvedReturnCostCount { get; set; }
        public int TotalCount { get; set; }
        public decimal TotalCommercialLineValue { get; set; }
        public decimal TotalReturnedCommercialValue { get; set; }
        public int TotalUnresolvedReturnCommercialCount { get; set; }
        public decimal TotalKnownCogs { get; set; }
        public decimal TotalReturnedCogs { get; set; }
        public int TotalVerifiedLineCount { get; set; }
        public int TotalVerifiedZeroLineCount { get; set; }
        public int TotalPartialLineCount { get; set; }
        public int TotalUnknownLineCount { get; set; }
        public int TotalUnresolvedReturnCostCount { get; set; }
    }
    private sealed class DailyAggregate
    {
        public DateOnly Day { get; set; }
        public int InvoiceCount { get; set; }
        public decimal InvoiceValue { get; set; }
        public decimal LineValue { get; set; }
        public int LineCount { get; set; }
        public int TotalGroups { get; set; }
    }

    public async Task<SalesReportReadResult> ReadAnalysisAsync(SalesReportReadQuery request, CancellationToken cancellationToken = default)
    {
        await using var tx = db.Database.CurrentTransaction is null
            ? await db.Database.BeginTransactionAsync(IsolationLevel.RepeatableRead, cancellationToken)
            : null;
        var bounds = ResolveBounds(request.From, request.To);
        var page = new PageRequest(request.Page, request.PageSize);
        var current = BuildInvoiceQuery(request, bounds.StartUtc, bounds.EndUtc);
        var totalCount = await current.CountAsync(cancellationToken);
        var totalValue = await current.SumAsync(item => (decimal?)item.Total, cancellationToken) ?? 0m;
        var periodLength = request.To.DayNumber - request.From.DayNumber + 1;
        var priorStart = calendar.GetStartOfBusinessDateUtc(request.From.AddDays(-periodLength));
        var prior = BuildInvoiceQuery(request with { From = request.From.AddDays(-periodLength), To = request.From.AddDays(-1) }, priorStart, bounds.StartUtc);
        var priorCount = await prior.CountAsync(cancellationToken);
        var priorValue = await prior.SumAsync(item => (decimal?)item.Total, cancellationToken) ?? 0m;

        var groupBy = NormalizeTimeGroup(request.GroupBy);
        var storeText = request.StoreId?.ToString("D") ?? string.Empty;
        var customerText = request.CustomerId?.ToString("D") ?? string.Empty;
        var search = NormalizeSearch(request.Search) ?? string.Empty;
        var days = await db.Database.SqlQuery<DailyAggregate>($"""
            SELECT date_trunc(CASE WHEN {groupBy} = 'week' THEN 'week' WHEN {groupBy} = 'month' THEN 'month' ELSE 'day' END,
                             s.posted_at_utc AT TIME ZONE {calendar.PostgreSqlTimeZoneId})::date AS "Day",
                   count(*)::int AS "InvoiceCount", coalesce(sum(s.total), 0)::numeric AS "InvoiceValue",
                   0::numeric AS "LineValue", 0::int AS "LineCount", 0::int AS "TotalGroups"
            FROM sale_documents s
            WHERE s.status = 'Posted' AND s.posted_at_utc >= {bounds.StartUtc} AND s.posted_at_utc < {bounds.EndUtc}
              AND (NULLIF({storeText}, '') IS NULL OR s.store_location_id = CAST(NULLIF({storeText}, '') AS uuid))
              AND (NULLIF({customerText}, '') IS NULL OR s.customer_id = CAST(NULLIF({customerText}, '') AS uuid))
              AND (NULLIF({search}, '') IS NULL OR strpos(lower(s.document_number::text), lower({search})) > 0
                OR ({request.IncludeCustomerIdentity} AND EXISTS (SELECT 1 FROM customers c WHERE c.id = s.customer_id AND strpos(lower(c.name_ar), lower({search})) > 0))
                OR EXISTS (SELECT 1 FROM sale_lines l WHERE l.sale_document_id = s.id AND strpos(lower(l.product_name_ar_snapshot), lower({search})) > 0))
            GROUP BY 1 ORDER BY 1
            """).ToListAsync(cancellationToken);
        var peak = days.Select(item => item.InvoiceValue).DefaultIfEmpty(0m).Max();
        var trends = days.Select(item => new SalesReportTrendPoint(
            item.Day,
            item.InvoiceCount,
            Format(item.InvoiceValue),
            peak == 0 ? 0 : (int)Math.Round(item.InvoiceValue * 100m / peak, MidpointRounding.AwayFromZero))).ToArray();

        var descending = !string.Equals(request.SortDirection, "asc", StringComparison.OrdinalIgnoreCase);
        if (!string.IsNullOrWhiteSpace(request.SortDirection)
            && !string.Equals(request.SortDirection, "asc", StringComparison.OrdinalIgnoreCase)
            && !string.Equals(request.SortDirection, "desc", StringComparison.OrdinalIgnoreCase))
            throw new ApplicationValidationException(new Dictionary<string, string[]> { ["sortDirection"] = ["اتجاه الترتيب تصاعدي أو تنازلي فقط."] });
        var sortBy = request.SortBy?.Trim().ToLowerInvariant();
        if (!string.IsNullOrWhiteSpace(sortBy) && sortBy is not ("number" or "total" or "postedatutc" or "posted_at_utc" or "date"))
            throw new ApplicationValidationException(new Dictionary<string, string[]> { ["sortBy"] = ["الترتيب بوقت الترحيل أو رقم الفاتورة أو القيمة فقط."] });
        var ordered = sortBy switch
        {
            "number" => descending ? current.OrderByDescending(item => item.DocumentNumber).ThenByDescending(item => item.Id) : current.OrderBy(item => item.DocumentNumber).ThenBy(item => item.Id),
            "total" => descending ? current.OrderByDescending(item => item.Total).ThenByDescending(item => item.Id) : current.OrderBy(item => item.Total).ThenBy(item => item.Id),
            _ => descending ? current.OrderByDescending(item => item.PostedAtUtc).ThenByDescending(item => item.DocumentNumber).ThenByDescending(item => item.Id) : current.OrderBy(item => item.PostedAtUtc).ThenBy(item => item.DocumentNumber).ThenBy(item => item.Id)
        };
        var raw = await ordered.Skip(page.Skip).Take(page.PageSize)
            .Select(sale => new
            {
                Sale = sale,
                StoreName = db.StoreLocations.Where(store => store.Id == sale.StoreLocationId).Select(store => store.NameAr).FirstOrDefault() ?? "",
                CustomerName = request.IncludeCustomerIdentity
                    ? (sale.CustomerId == null ? "بيع نقدي" : db.Customers.Where(customer => customer.Id == sale.CustomerId).Select(customer => customer.NameAr).FirstOrDefault() ?? "عميل غير مرتبط")
                    : (sale.CustomerId == null ? "بيع نقدي" : "عميل مسجل"),
                LineCount = db.SaleLines.Count(line => line.SaleDocumentId == sale.Id)
            }).ToListAsync(cancellationToken);
        var rows = raw.Select(item => new SalesReportReadRow(
            item.Sale.Id, item.Sale.DocumentNumber, item.Sale.PostedAtUtc, item.Sale.StoreLocationId,
            item.StoreName, request.IncludeCustomerIdentity ? item.Sale.CustomerId : null,
            item.CustomerName, item.LineCount, item.Sale.TotalText, item.Sale.Currency)).ToArray();
        if (tx is not null) await tx.CommitAsync(cancellationToken);
        return new(request.From, request.To, rows, page.Page, page.PageSize, totalCount, Format(totalValue),
            priorCount, Format(priorValue), Percent(totalCount, priorCount), Percent(totalValue, priorValue),
            groupBy, trends, Format(peak));
    }

    public async Task<HistoricalSalesReadResult> ReadHistoricalAsync(HistoricalSalesReadQuery request, CancellationToken ct = default)
    {
        if (request.InsertedFrom.HasValue && request.InsertedTo.HasValue && request.InsertedTo < request.InsertedFrom)
            throw new ApplicationValidationException(new Dictionary<string, string[]> { ["period"] = ["الفترة لازم تكون صحيحة."] });
        if (request.SourceTable is not null && request.SourceTable is not ("Sales_header" or "Back_sales_header"))
            throw new ApplicationValidationException(new Dictionary<string, string[]> { ["sourceTable"] = ["اختر فواتير البيع أو مرتجعات البيع القديمة."] });
        await using var tx = db.Database.CurrentTransaction is null ? await db.Database.BeginTransactionAsync(IsolationLevel.RepeatableRead, ct) : null;
        var query = db.LegacySalesEvidence.AsNoTracking().Where(x => x.SourceTable == "Sales_header" || x.SourceTable == "Back_sales_header");
        if (request.SourceTable is not null) query = query.Where(x => x.SourceTable == request.SourceTable);
        if (request.InsertedFrom is { } from) query = query.Where(x => x.SourceInsertedAt >= calendar.GetStartOfBusinessDateUtc(from));
        if (request.InsertedTo is { } to) query = query.Where(x => x.SourceInsertedAt < calendar.GetStartOfBusinessDateUtc(to.AddDays(1)));
        if (request.CustomerId.HasValue) query = query.Where(x => x.CustomerId == request.CustomerId);
        if (request.StoreId.HasValue) query = query.Where(x => x.StoreLocationId == request.StoreId);
        if (request.ProductId.HasValue) query = query.Where(x => x.Lines.Any(line => line.CatalogProductId == request.ProductId));
        query = ApplyHistoricalGroupFilter(query, request.GroupDimension, request.GroupKey, request.ActorRole);
        var search = NormalizeSearch(request.Search);
        if (search is not null) query = query.Where(x => x.SourceRecordId.Contains(search)
            || (x.SourceDocumentNumber != null && x.SourceDocumentNumber.Contains(search))
            || (x.CashierSourceId != null && x.CashierSourceId.Contains(search))
            || (x.InsertActorSourceId != null && x.InsertActorSourceId.Contains(search))
            || x.Lines.Any(line => line.CatalogProductId.HasValue && db.CatalogProducts.Any(product => product.Id == line.CatalogProductId && product.NameAr.Contains(search))));
        var total = await query.CountAsync(ct);
        var matchingIds = query.Select(x => x.Id);
        var matchingLines = db.LegacySalesLineEvidence.AsNoTracking().Where(line => matchingIds.Contains(line.DocumentId));
        Guid? groupedProductId = null;
        if (request.GroupDimension == HistoricalSalesGroupDimension.Product)
        {
            if (request.GroupKey == "unmapped") matchingLines = matchingLines.Where(line => line.CatalogProductId == null);
            else if (Guid.TryParse(request.GroupKey, out var parsedProductId)) { groupedProductId = parsedProductId; matchingLines = matchingLines.Where(line => line.CatalogProductId == parsedProductId); }
            else throw InvalidGroupKey();
        }
        var lineSummary = await matchingLines
            .GroupBy(_ => 1).Select(group => new { Count = group.Count(), Mapped = group.Count(line => line.CatalogProductId.HasValue) }).SingleOrDefaultAsync(ct);
        var page = new PageRequest(request.Page, request.PageSize);
        var descending = !string.Equals(request.SortDirection, "asc", StringComparison.OrdinalIgnoreCase);
        var ordered = request.SortBy?.Trim().ToLowerInvariant() switch
        {
            "source" => descending ? query.OrderByDescending(x => x.SourceRecordId).ThenByDescending(x => x.Id) : query.OrderBy(x => x.SourceRecordId).ThenBy(x => x.Id),
            _ => descending ? query.OrderByDescending(x => x.SourceInsertedAt).ThenByDescending(x => x.Id) : query.OrderBy(x => x.SourceInsertedAt).ThenBy(x => x.Id)
        };
        var rows = await ordered.Skip(page.Skip).Take(page.PageSize).Select(x => new HistoricalSalesReadRow(
            x.Id, x.SourceTable, x.SourceRecordId, x.SourceDocumentNumber, x.SourceDocumentDate, x.SourceInsertedAt,
            x.CustomerAttribution, request.IncludeCustomerIdentity ? x.CustomerId : null,
            request.IncludeCustomerIdentity ? db.Customers.Where(customer => customer.Id == x.CustomerId).Select(customer => customer.NameAr).FirstOrDefault() : null,
            request.IncludeStoreIdentity ? x.StoreLocationId : null,
            request.IncludeStoreIdentity ? db.StoreLocations.Where(store => store.Id == x.StoreLocationId).Select(store => store.NameAr).FirstOrDefault() : null,
            request.GroupDimension == HistoricalSalesGroupDimension.Product
                ? x.Lines.Count(line => groupedProductId.HasValue ? line.CatalogProductId == groupedProductId.Value : line.CatalogProductId == null)
                : x.Lines.Count(),
            request.GroupDimension == HistoricalSalesGroupDimension.Product
                ? x.Lines.Count(line => groupedProductId.HasValue && line.CatalogProductId == groupedProductId.Value)
                : x.Lines.Count(line => line.CatalogProductId.HasValue),
            request.IncludeActorIdentity ? x.CashierSourceId : null, x.CashierEmployeeId.HasValue,
            request.IncludeActorIdentity ? x.InsertActorSourceId : null, x.InsertActorEmployeeId.HasValue)).ToListAsync(ct);
        if (tx is not null) await tx.CommitAsync(ct);
        var totalLines = lineSummary?.Count ?? 0;
        var mapped = lineSummary?.Mapped ?? 0;
        return new(rows, page.Page, page.PageSize, total, totalLines, mapped, totalLines - mapped);
    }

    public async Task<HistoricalSalesCoverage> ReadHistoricalCoverageAsync(CancellationToken ct = default)
    {
        var coverage = await db.LegacySalesEvidence.AsNoTracking()
            .Where(item => (item.SourceTable == "Sales_header" || item.SourceTable == "Back_sales_header") && item.SourceInsertedAt.HasValue)
            .GroupBy(_ => 1)
            .Select(group => new { First = group.Min(item => item.SourceInsertedAt), Last = group.Max(item => item.SourceInsertedAt), Count = group.Count() })
            .SingleOrDefaultAsync(ct);
        return coverage is null ? new(null, null, 0) : new(coverage.First, coverage.Last, coverage.Count);
    }

    public async Task<HistoricalSalesGroupedResult> ReadHistoricalGroupsAsync(HistoricalSalesGroupedQuery request, CancellationToken ct = default)
    {
        if (request.Scope.InsertedFrom.HasValue && request.Scope.InsertedTo.HasValue && request.Scope.InsertedTo < request.Scope.InsertedFrom)
            throw new ApplicationValidationException(new Dictionary<string, string[]> { ["period"] = ["الفترة لازم تكون صحيحة."] });
        if (request.Dimension == HistoricalSalesGroupDimension.Actor && request.ActorRole is not ("Cashier" or "InsertedBy"))
            throw new ApplicationValidationException(new Dictionary<string, string[]> { ["actorRole"] = ["حدد الكاشير أو مدخل المستند للتجميع. "] });
        var scope = request.Scope with { GroupDimension = null, GroupKey = null, ActorRole = null };
        var headers = BuildHistoricalQuery(scope);
        var fullCount = await headers.CountAsync(ct);
        var lineTotals = await db.LegacySalesLineEvidence.AsNoTracking().Where(line => headers.Any(header => header.Id == line.DocumentId))
            .GroupBy(_ => 1).Select(g => new { Lines = g.Count(), Mapped = g.Count(line => line.CatalogProductId.HasValue) }).SingleOrDefaultAsync(ct);
        var page = new PageRequest(request.Page, request.PageSize);
        var groups = new List<HistoricalSalesGroupedRow>();
        var totalGroups = 0;
        switch (request.Dimension)
        {
            case HistoricalSalesGroupDimension.SourceChronology:
            {
                var grouped = headers.GroupBy(x => x.SourceInsertedAt.HasValue ? x.SourceInsertedAt.Value.Date : (DateTime?)null)
                    .Select(g => new { Day = g.Key, Headers = g.Count(), Lines = g.Sum(x => x.Lines.Count()), Mapped = g.Sum(x => x.Lines.Count(line => line.CatalogProductId.HasValue)) });
                totalGroups = await grouped.CountAsync(ct);
                var rows = await grouped.OrderBy(x => x.Day).Skip(page.Skip).Take(page.PageSize).ToListAsync(ct);
                groups.AddRange(rows.Select(x => new HistoricalSalesGroupedRow(x.Day?.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture) ?? "unknown", x.Day?.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture) ?? "تاريخ الإدخال غير متوفر", x.Headers, x.Lines, x.Mapped)));
                break;
            }
            case HistoricalSalesGroupDimension.Customer:
            {
                var grouped = headers.GroupBy(x => x.CustomerId).Select(g => new { Id = g.Key, Headers = g.Count(), Lines = g.Sum(x => x.Lines.Count()), Mapped = g.Sum(x => x.Lines.Count(line => line.CatalogProductId.HasValue)) });
                totalGroups = await grouped.CountAsync(ct);
                var rows = await grouped.OrderByDescending(x => x.Headers).ThenBy(x => x.Id).Skip(page.Skip).Take(page.PageSize).ToListAsync(ct);
                var ids = rows.Where(x => x.Id.HasValue).Select(x => x.Id!.Value).ToArray();
                var names = await db.Customers.AsNoTracking().Where(x => ids.Contains(x.Id)).Select(x => new { x.Id, x.NameAr }).ToDictionaryAsync(x => x.Id, x => x.NameAr, ct);
                groups.AddRange(rows.Select(x => new HistoricalSalesGroupedRow(x.Id?.ToString("D") ?? "anonymous", x.Id is null ? "بيع نقدي/بدون عميل مسجل" : names.GetValueOrDefault(x.Id.Value, "عميل غير مرتبط"), x.Headers, x.Lines, x.Mapped)));
                break;
            }
            case HistoricalSalesGroupDimension.Store:
            {
                var grouped = headers.GroupBy(x => x.StoreLocationId).Select(g => new { Id = g.Key, Headers = g.Count(), Lines = g.Sum(x => x.Lines.Count()), Mapped = g.Sum(x => x.Lines.Count(line => line.CatalogProductId.HasValue)) });
                totalGroups = await grouped.CountAsync(ct);
                var rows = await grouped.OrderByDescending(x => x.Headers).ThenBy(x => x.Id).Skip(page.Skip).Take(page.PageSize).ToListAsync(ct);
                var ids = rows.Where(x => x.Id.HasValue).Select(x => x.Id!.Value).ToArray();
                var names = await db.StoreLocations.AsNoTracking().Where(x => ids.Contains(x.Id)).Select(x => new { x.Id, x.NameAr }).ToDictionaryAsync(x => x.Id, x => x.NameAr, ct);
                groups.AddRange(rows.Select(x => new HistoricalSalesGroupedRow(x.Id?.ToString("D") ?? "unresolved", x.Id is null ? "مخزن غير مرتبط" : names.GetValueOrDefault(x.Id.Value, "مخزن غير مرتبط"), x.Headers, x.Lines, x.Mapped)));
                break;
            }
            case HistoricalSalesGroupDimension.Actor:
            {
                var actorQuery = request.ActorRole == "Cashier" ? headers.Select(x => new { ActorId = x.CashierEmployeeId, x.Id, x.Lines }) : headers.Select(x => new { ActorId = x.InsertActorEmployeeId, x.Id, x.Lines });
                var grouped = actorQuery.GroupBy(x => x.ActorId).Select(g => new { Id = g.Key, Headers = g.Count(), Lines = g.Sum(x => x.Lines.Count()), Mapped = g.Sum(x => x.Lines.Count(line => line.CatalogProductId.HasValue)) });
                totalGroups = await grouped.CountAsync(ct);
                var rows = await grouped.OrderByDescending(x => x.Headers).ThenBy(x => x.Id).Skip(page.Skip).Take(page.PageSize).ToListAsync(ct);
                var ids = rows.Where(x => x.Id.HasValue).Select(x => x.Id!.Value).ToArray();
                var names = await db.Employees.AsNoTracking().Where(x => ids.Contains(x.Id)).Select(x => new { x.Id, x.NameAr }).ToDictionaryAsync(x => x.Id, x => x.NameAr, ct);
                groups.AddRange(rows.Select(x => new HistoricalSalesGroupedRow(x.Id?.ToString("D") ?? "unlinked", x.Id is null ? "موظف غير مرتبط" : names.GetValueOrDefault(x.Id.Value, "موظف غير مرتبط"), x.Headers, x.Lines, x.Mapped)));
                break;
            }
            case HistoricalSalesGroupDimension.Product:
            {
                var lineQuery = from line in db.LegacySalesLineEvidence.AsNoTracking()
                                join header in headers on line.DocumentId equals header.Id
                                select new { line.CatalogProductId, HeaderId = header.Id };
                var grouped = lineQuery.GroupBy(x => x.CatalogProductId).Select(g => new { Id = g.Key, Headers = g.Select(x => x.HeaderId).Distinct().Count(), Lines = g.Count(), Mapped = g.Count(x => x.CatalogProductId.HasValue) });
                totalGroups = await grouped.CountAsync(ct);
                var rows = await grouped.OrderByDescending(x => x.Lines).ThenBy(x => x.Id).Skip(page.Skip).Take(page.PageSize).ToListAsync(ct);
                var ids = rows.Where(x => x.Id.HasValue).Select(x => x.Id!.Value).ToArray();
                var names = await db.CatalogProducts.AsNoTracking().Where(x => ids.Contains(x.Id)).Select(x => new { x.Id, x.NameAr }).ToDictionaryAsync(x => x.Id, x => x.NameAr, ct);
                groups.AddRange(rows.Select(x => new HistoricalSalesGroupedRow(x.Id?.ToString("D") ?? "unmapped", x.Id is null ? "أصناف غير مربوطة" : names.GetValueOrDefault(x.Id.Value, "صنف غير مرتبط"), x.Headers, x.Lines, x.Mapped)));
                break;
            }
        }
        var lineCount = lineTotals?.Lines ?? 0;
        var mappedCount = lineTotals?.Mapped ?? 0;
        return new(request.Dimension, groups, page.Page, page.PageSize, totalGroups, fullCount, lineCount, mappedCount, lineCount - mappedCount);
    }

    public async Task<SalesGroupedReadResult> ReadGroupsAsync(SalesGroupedReadQuery request, CancellationToken cancellationToken = default)
    {
        await using var tx = db.Database.CurrentTransaction is null
            ? await db.Database.BeginTransactionAsync(IsolationLevel.RepeatableRead, cancellationToken)
            : null;
        var scope = request.Scope;
        var bounds = ResolveBounds(scope.From, scope.To);
        var invoices = BuildInvoiceQuery(scope, bounds.StartUtc, bounds.EndUtc);
        var all = await ReadFullTotalsAsync(invoices, cancellationToken);
        var groupPage = new PageRequest(request.Page, request.PageSize);
        var groups = request.Dimension switch
        {
            SalesReportGroupDimension.BusinessDate => await ReadDateGroupsAsync(scope, bounds.StartUtc, bounds.EndUtc, groupPage, cancellationToken),
            SalesReportGroupDimension.Customer => await ReadCustomerGroupsAsync(invoices, groupPage, cancellationToken),
            SalesReportGroupDimension.Store => await ReadStoreGroupsAsync(invoices, groupPage, cancellationToken),
            SalesReportGroupDimension.Employee => await ReadEmployeeGroupsAsync(invoices, request.IncludeEmployeeIdentity, groupPage, cancellationToken),
            SalesReportGroupDimension.Product => await ReadProductGroupsAsync(invoices, groupPage, cancellationToken),
            SalesReportGroupDimension.PaymentMethod => await ReadPaymentGroupsAsync(invoices, groupPage, cancellationToken),
            _ => throw InvalidGrouping()
        };
        var periodLength = scope.To.DayNumber - scope.From.DayNumber + 1;
        var priorFrom = scope.From.AddDays(-periodLength);
        var priorTo = scope.From.AddDays(-1);
        var priorBounds = ResolveBounds(priorFrom, priorTo);
        var prior = await ReadFullTotalsAsync(BuildInvoiceQuery(scope with { From = priorFrom, To = priorTo }, priorBounds.StartUtc, priorBounds.EndUtc), cancellationToken);
        if (tx is not null) await tx.CommitAsync(cancellationToken);
        return new(request.Dimension, groups.Items, groupPage.Page, groupPage.PageSize, groups.TotalGroups,
            all.InvoiceCount, all.LineCount, all.PaymentCount, Format(all.InvoiceValue), Format(all.LineValue),
            Format(all.PaymentValue), prior.InvoiceCount, Format(prior.InvoiceValue), prior.LineCount, Format(prior.LineValue),
            prior.PaymentCount, Format(prior.PaymentValue), Percent(all.InvoiceCount, prior.InvoiceCount),
            Percent(all.InvoiceValue, prior.InvoiceValue), Percent(all.LineCount, prior.LineCount),
            Percent(all.LineValue, prior.LineValue), Percent(all.PaymentCount, prior.PaymentCount),
            Percent(all.PaymentValue, prior.PaymentValue));
    }

    public async Task<SalesGroupDetailReadResult> ReadGroupDetailsAsync(SalesGroupDetailReadQuery request, CancellationToken cancellationToken = default)
    {
        var scope = request.GroupQuery.Scope;
        var bounds = ResolveBounds(scope.From, scope.To);
        var page = new PageRequest(request.Page, request.PageSize);
        var invoices = BuildInvoiceQuery(scope, bounds.StartUtc, bounds.EndUtc);
        if (request.GroupQuery.Dimension is SalesReportGroupDimension.Product or SalesReportGroupDimension.PaymentMethod)
            return await ReadLineOrPaymentDetailsAsync(request, invoices, page, cancellationToken);

        var grouped = ApplyInvoiceGroupKey(request.GroupQuery.Dimension, request.GroupKey, invoices);
        var count = await grouped.CountAsync(cancellationToken);
        var value = await grouped.SumAsync(item => (decimal?)item.Total, cancellationToken) ?? 0m;
        var rows = await grouped.OrderBy(item => item.PostedAtUtc).ThenBy(item => item.DocumentNumber).ThenBy(item => item.Id)
            .Skip(page.Skip).Take(page.PageSize)
            .Select(sale => new SalesGroupDetailReadRow(SalesReportDetailGrain.Invoice, sale.Id, sale.DocumentNumber,
                sale.PostedAtUtc, request.GroupQuery.Scope.IncludeCustomerIdentity ? sale.CustomerId : null,
                request.GroupQuery.Scope.IncludeCustomerIdentity ? (sale.CustomerId == null ? "بيع نقدي" : db.Customers.Where(customer => customer.Id == sale.CustomerId).Select(customer => customer.NameAr).FirstOrDefault()) : null,
                sale.StoreLocationId, db.StoreLocations.Where(store => store.Id == sale.StoreLocationId).Select(store => store.NameAr).FirstOrDefault(),
                request.GroupQuery.IncludeEmployeeIdentity ? sale.ActorUserId : null,
                request.GroupQuery.IncludeEmployeeIdentity ? db.Employees.Where(employee => employee.UserAccountId == sale.ActorUserId).Select(employee => employee.NameAr).FirstOrDefault() : null,
                null, null, null, null, null, null, null, null, sale.TotalText, sale.Currency)).ToListAsync(cancellationToken);
        return new(SalesReportDetailGrain.Invoice, rows, page.Page, page.PageSize, count, Format(value));
    }

    private async Task<SalesGroupDetailReadResult> ReadLineOrPaymentDetailsAsync(SalesGroupDetailReadQuery request, IQueryable<SaleDocument> invoices, PageRequest page, CancellationToken ct)
    {
        if (request.GroupQuery.Dimension == SalesReportGroupDimension.Product)
        {
            if (!Guid.TryParse(request.GroupKey, out var productId)) throw InvalidGroupKey();
            var lines = db.SaleLines.AsNoTracking().Where(line => line.CatalogProductId == productId && invoices.Any(sale => sale.Id == line.SaleDocumentId));
            var count = await lines.CountAsync(ct);
            var value = await lines.SumAsync(line => (decimal?)line.LineTotal, ct) ?? 0m;
            var rows = await (from line in lines
                              join sale in invoices on line.SaleDocumentId equals sale.Id
                              orderby sale.PostedAtUtc, sale.DocumentNumber, line.LineNumber, line.Id
                              select new SalesGroupDetailReadRow(SalesReportDetailGrain.SaleLine, sale.Id, sale.DocumentNumber, sale.PostedAtUtc,
                                  request.GroupQuery.Scope.IncludeCustomerIdentity ? sale.CustomerId : null,
                                  request.GroupQuery.Scope.IncludeCustomerIdentity ? (sale.CustomerId == null ? "بيع نقدي" : db.Customers.Where(customer => customer.Id == sale.CustomerId).Select(customer => customer.NameAr).FirstOrDefault()) : null,
                                  sale.StoreLocationId, db.StoreLocations.Where(store => store.Id == sale.StoreLocationId).Select(store => store.NameAr).FirstOrDefault(),
                                  null, null, line.CatalogProductId, line.ProductNameArSnapshot, line.UnitDefinitionId, line.UnitNameArSnapshot,
                                  line.QuantityText, line.LineTotalText, null, null, null, sale.Currency)).Skip(page.Skip).Take(page.PageSize).ToListAsync(ct);
            return new(SalesReportDetailGrain.SaleLine, rows, page.Page, page.PageSize, count, Format(value));
        }

        var method = NormalizePaymentMethodKey(request.GroupKey);
        var payments = from allocation in db.SalePaymentAllocations.AsNoTracking()
                       join sale in invoices on allocation.SaleDocumentId equals sale.Id
                       where allocation.Method == method
                       select new { Allocation = allocation, Sale = sale };
        var paymentCount = await payments.CountAsync(ct);
        var paymentValue = await payments.SumAsync(item => (decimal?)item.Allocation.Amount, ct) ?? 0m;
        var paymentRows = await payments.OrderBy(item => item.Sale.PostedAtUtc).ThenBy(item => item.Sale.DocumentNumber).ThenBy(item => item.Allocation.Id)
            .Skip(page.Skip).Take(page.PageSize)
            .Select(item => new SalesGroupDetailReadRow(SalesReportDetailGrain.PaymentAllocation, item.Sale.Id,
                item.Sale.DocumentNumber, item.Sale.PostedAtUtc, null, null, item.Sale.StoreLocationId, null, null, null,
                null, null, null, null, null, null, item.Allocation.Method, item.Allocation.AmountText, null, item.Sale.Currency)).ToListAsync(ct);
        return new(SalesReportDetailGrain.PaymentAllocation, paymentRows, page.Page, page.PageSize, paymentCount, Format(paymentValue));
    }

    private async Task<(IReadOnlyList<SalesGroupedReadRow> Items, int TotalGroups)> ReadCustomerGroupsAsync(IQueryable<SaleDocument> invoices, PageRequest page, CancellationToken ct)
    {
        var groups = invoices.GroupBy(sale => sale.CustomerId)
            .Select(group => new { CustomerId = group.Key, InvoiceCount = group.Count(), InvoiceValue = group.Sum(sale => sale.Total) });
        var count = await groups.CountAsync(ct);
        var rows = await groups.OrderByDescending(item => item.InvoiceValue).ThenBy(item => item.CustomerId).Skip(page.Skip).Take(page.PageSize).ToListAsync(ct);
        var selectedIds = rows.Where(item => item.CustomerId.HasValue).Select(item => item.CustomerId!.Value).ToArray();
        var includeAnonymous = rows.Any(item => item.CustomerId is null);
        var lineGroups = from line in db.SaleLines.AsNoTracking()
                         join sale in invoices on line.SaleDocumentId equals sale.Id
                         where (includeAnonymous && sale.CustomerId == null) || (sale.CustomerId.HasValue && selectedIds.Contains(sale.CustomerId.Value))
                         group line by sale.CustomerId into customerLines
                         select new { CustomerId = customerLines.Key, LineCount = customerLines.Count(), LineValue = customerLines.Sum(line => line.LineTotal) };
        var lineTotals = await lineGroups.ToListAsync(ct);
        var linesByCustomer = lineTotals.ToDictionary(item => item.CustomerId?.ToString("D") ?? "anonymous");
        var customerIds = rows.Where(item => item.CustomerId.HasValue).Select(item => item.CustomerId!.Value).ToArray();
        var names = await db.Customers.AsNoTracking().Where(customer => customerIds.Contains(customer.Id)).Select(customer => new { customer.Id, customer.NameAr }).ToDictionaryAsync(customer => customer.Id, customer => customer.NameAr, ct);
        return (rows.Select(item =>
        {
            var lineTotal = linesByCustomer.GetValueOrDefault(item.CustomerId?.ToString("D") ?? "anonymous");
            return new SalesGroupedReadRow(item.CustomerId?.ToString("D") ?? "anonymous",
                item.CustomerId is null ? "بيع نقدي" : names.GetValueOrDefault(item.CustomerId.Value, "عميل غير مرتبط"),
                item.InvoiceCount, lineTotal?.LineCount ?? 0, 0, Format(item.InvoiceValue), Format(lineTotal?.LineValue ?? 0m), null);
        }).ToArray(), count);
    }

    private async Task<(IReadOnlyList<SalesGroupedReadRow> Items, int TotalGroups)> ReadStoreGroupsAsync(IQueryable<SaleDocument> invoices, PageRequest page, CancellationToken ct)
    {
        var groups = invoices.GroupBy(sale => sale.StoreLocationId)
            .Select(group => new { StoreId = group.Key, InvoiceCount = group.Count(), InvoiceValue = group.Sum(sale => sale.Total) });
        var count = await groups.CountAsync(ct);
        var rows = await groups.OrderByDescending(item => item.InvoiceValue).ThenBy(item => item.StoreId).Skip(page.Skip).Take(page.PageSize).ToListAsync(ct);
        var storeIds = rows.Select(item => item.StoreId).ToArray();
        var lineTotals = await (from line in db.SaleLines.AsNoTracking()
                                join sale in invoices on line.SaleDocumentId equals sale.Id
                                where storeIds.Contains(sale.StoreLocationId)
                                group line by sale.StoreLocationId into storeLines
                                select new { StoreId = storeLines.Key, LineCount = storeLines.Count(), LineValue = storeLines.Sum(line => line.LineTotal) })
            .ToDictionaryAsync(item => item.StoreId, ct);
        var names = await db.StoreLocations.AsNoTracking().Where(store => storeIds.Contains(store.Id)).Select(store => new { store.Id, store.NameAr }).ToDictionaryAsync(store => store.Id, store => store.NameAr, ct);
        return (rows.Select(item =>
        {
            lineTotals.TryGetValue(item.StoreId, out var lines);
            return new SalesGroupedReadRow(item.StoreId.ToString("D"), names.GetValueOrDefault(item.StoreId, "مخزن غير مرتبط"), item.InvoiceCount, lines?.LineCount ?? 0, 0, Format(item.InvoiceValue), Format(lines?.LineValue ?? 0m), null);
        }).ToArray(), count);
    }

    private async Task<(IReadOnlyList<SalesGroupedReadRow> Items, int TotalGroups)> ReadEmployeeGroupsAsync(IQueryable<SaleDocument> invoices, bool includeIdentity, PageRequest page, CancellationToken ct)
    {
        var groups = invoices.GroupBy(sale => sale.ActorUserId)
            .Select(group => new { ActorId = group.Key, InvoiceCount = group.Count(), InvoiceValue = group.Sum(sale => sale.Total) });
        var count = await groups.CountAsync(ct);
        var rows = await groups.OrderByDescending(item => item.InvoiceValue).ThenBy(item => item.ActorId).Skip(page.Skip).Take(page.PageSize).ToListAsync(ct);
        var actorIds = rows.Where(item => item.ActorId.HasValue).Select(item => item.ActorId!.Value).ToArray();
        var includeUnassigned = rows.Any(item => item.ActorId is null);
        var lineTotals = await (from line in db.SaleLines.AsNoTracking()
                                join sale in invoices on line.SaleDocumentId equals sale.Id
                                where (includeUnassigned && sale.ActorUserId == null) || (sale.ActorUserId.HasValue && actorIds.Contains(sale.ActorUserId.Value))
                                group line by sale.ActorUserId into actorLines
                                select new { ActorId = actorLines.Key, LineCount = actorLines.Count(), LineValue = actorLines.Sum(line => line.LineTotal) })
            .ToListAsync(ct);
        var linesByActor = lineTotals.ToDictionary(item => item.ActorId?.ToString("D") ?? "unassigned");
        var employeeNames = await db.Employees.AsNoTracking().Where(employee => employee.UserAccountId.HasValue && actorIds.Contains(employee.UserAccountId.Value)).Select(employee => new { Id = employee.UserAccountId!.Value, employee.NameAr }).ToDictionaryAsync(employee => employee.Id, employee => employee.NameAr, ct);
        var userNames = includeIdentity ? await db.UserAccounts.AsNoTracking().Where(user => actorIds.Contains(user.Id)).Select(user => new { user.Id, user.DisplayName }).ToDictionaryAsync(user => user.Id, user => user.DisplayName, ct) : new Dictionary<Guid, string>();
        return (rows.Select(item =>
        {
            var lines = linesByActor.GetValueOrDefault(item.ActorId?.ToString("D") ?? "unassigned");
            return new SalesGroupedReadRow(item.ActorId?.ToString("D") ?? "unassigned", item.ActorId is null ? "غير محدد" : !includeIdentity ? "موظف مسجل" : employeeNames.GetValueOrDefault(item.ActorId.Value, userNames.GetValueOrDefault(item.ActorId.Value, "موظف غير مرتبط")), item.InvoiceCount, lines?.LineCount ?? 0, 0, Format(item.InvoiceValue), Format(lines?.LineValue ?? 0m), null);
        }).ToArray(), count);
    }

    private async Task<(IReadOnlyList<SalesGroupedReadRow> Items, int TotalGroups)> ReadProductGroupsAsync(IQueryable<SaleDocument> invoices, PageRequest page, CancellationToken ct)
    {
        var groups = from line in db.SaleLines.AsNoTracking()
                     join sale in invoices on line.SaleDocumentId equals sale.Id
                     group new { line, sale } by line.CatalogProductId into productGroup
                     select new { ProductId = productGroup.Key, InvoiceCount = productGroup.Select(item => item.sale.Id).Distinct().Count(), LineCount = productGroup.Count(), Value = productGroup.Sum(item => item.line.LineTotal) };
        var count = await groups.CountAsync(ct);
        var rows = await groups.OrderByDescending(item => item.Value).ThenBy(item => item.ProductId)
            .Skip(page.Skip).Take(page.PageSize).ToListAsync(ct);
        var ids = rows.Select(item => item.ProductId).ToArray();
        var names = await db.CatalogProducts.AsNoTracking().Where(product => ids.Contains(product.Id)).Select(product => new { product.Id, product.NameAr }).ToDictionaryAsync(product => product.Id, product => product.NameAr, ct);
        return (rows.Select(item => new SalesGroupedReadRow(item.ProductId.ToString("D"), names.GetValueOrDefault(item.ProductId, "صنف غير مرتبط"), item.InvoiceCount, item.LineCount, 0, null, Format(item.Value), null)).ToArray(), count);
    }

    private async Task<(IReadOnlyList<SalesGroupedReadRow> Items, int TotalGroups)> ReadPaymentGroupsAsync(IQueryable<SaleDocument> invoices, PageRequest page, CancellationToken ct)
    {
        var groups = from allocation in db.SalePaymentAllocations.AsNoTracking()
                     join sale in invoices on allocation.SaleDocumentId equals sale.Id
                     group new { allocation, sale } by allocation.Method into paymentGroup
                     select new { Method = paymentGroup.Key, InvoiceCount = paymentGroup.Select(item => item.sale.Id).Distinct().Count(), PaymentCount = paymentGroup.Count(), Value = paymentGroup.Sum(item => item.allocation.Amount) };
        var count = await groups.CountAsync(ct);
        var rows = await groups.OrderByDescending(item => item.Value).ThenBy(item => item.Method)
            .Skip(page.Skip).Take(page.PageSize).ToListAsync(ct);
        return (rows.Select(item => new SalesGroupedReadRow(item.Method, item.Method, item.InvoiceCount, 0, item.PaymentCount, null, null, Format(item.Value))).ToArray(), count);
    }

    private async Task<(IReadOnlyList<SalesGroupedReadRow> Items, int TotalGroups)> ReadDateGroupsAsync(SalesReportReadQuery scope, DateTimeOffset fromUtc, DateTimeOffset toUtc, PageRequest page, CancellationToken ct)
    {
        var groupBy = NormalizeTimeGroup(scope.GroupBy);
        var storeText = scope.StoreId?.ToString("D") ?? string.Empty;
        var customerText = scope.CustomerId?.ToString("D") ?? string.Empty;
        var search = NormalizeSearch(scope.Search) ?? string.Empty;
        var rows = await db.Database.SqlQuery<DailyAggregate>($"""
            WITH filtered AS (
              SELECT s.id, s.posted_at_utc, s.total
              FROM sale_documents s
            WHERE s.status = 'Posted' AND s.posted_at_utc >= {fromUtc} AND s.posted_at_utc < {toUtc}
              AND (NULLIF({storeText}, '') IS NULL OR s.store_location_id = CAST(NULLIF({storeText}, '') AS uuid))
              AND (NULLIF({customerText}, '') IS NULL OR s.customer_id = CAST(NULLIF({customerText}, '') AS uuid))
              AND (NULLIF({search}, '') IS NULL OR strpos(lower(s.document_number::text), lower({search})) > 0
                OR ({scope.IncludeCustomerIdentity} AND EXISTS (SELECT 1 FROM customers c WHERE c.id = s.customer_id AND strpos(lower(c.name_ar), lower({search})) > 0))
                OR EXISTS (SELECT 1 FROM sale_lines l WHERE l.sale_document_id = s.id AND strpos(lower(l.product_name_ar_snapshot), lower({search})) > 0))
            ), days AS (
              SELECT date_trunc(CASE WHEN {groupBy} = 'week' THEN 'week' WHEN {groupBy} = 'month' THEN 'month' ELSE 'day' END,
                                f.posted_at_utc AT TIME ZONE {calendar.PostgreSqlTimeZoneId})::date AS "Day",
                     count(*)::int AS "InvoiceCount", coalesce(sum(f.total),0)::numeric AS "InvoiceValue"
              FROM filtered f GROUP BY 1
            ), line_days AS (
              SELECT date_trunc(CASE WHEN {groupBy} = 'week' THEN 'week' WHEN {groupBy} = 'month' THEN 'month' ELSE 'day' END,
                                f.posted_at_utc AT TIME ZONE {calendar.PostgreSqlTimeZoneId})::date AS "Day",
                     count(*)::int AS "LineCount", coalesce(sum(l.line_total),0)::numeric AS "LineValue"
              FROM filtered f JOIN sale_lines l ON l.sale_document_id = f.id GROUP BY 1
            )
            SELECT d."Day", d."InvoiceCount", d."InvoiceValue", coalesce(l."LineValue",0)::numeric AS "LineValue", coalesce(l."LineCount",0)::int AS "LineCount",
                   count(*) OVER()::int AS "TotalGroups"
            FROM days d LEFT JOIN line_days l ON l."Day" = d."Day"
            ORDER BY d."Day" LIMIT {page.PageSize} OFFSET {page.Skip}
            """).ToListAsync(ct);
        var totalGroups = rows.FirstOrDefault()?.TotalGroups;
        if (!totalGroups.HasValue)
        {
            totalGroups = await db.Database.SqlQuery<int>($"""
                SELECT count(DISTINCT (s.posted_at_utc AT TIME ZONE {calendar.PostgreSqlTimeZoneId})::date)::int AS "Value"
                FROM sale_documents s
                WHERE s.status = 'Posted' AND s.posted_at_utc >= {fromUtc} AND s.posted_at_utc < {toUtc}
                  AND (NULLIF({storeText}, '') IS NULL OR s.store_location_id = CAST(NULLIF({storeText}, '') AS uuid))
                  AND (NULLIF({customerText}, '') IS NULL OR s.customer_id = CAST(NULLIF({customerText}, '') AS uuid))
                  AND (NULLIF({search}, '') IS NULL OR strpos(lower(s.document_number::text), lower({search})) > 0
                    OR ({scope.IncludeCustomerIdentity} AND EXISTS (SELECT 1 FROM customers c WHERE c.id = s.customer_id AND strpos(lower(c.name_ar), lower({search})) > 0))
                    OR EXISTS (SELECT 1 FROM sale_lines l WHERE l.sale_document_id = s.id AND strpos(lower(l.product_name_ar_snapshot), lower({search})) > 0))
                """).SingleAsync(ct);
        }
        var result = rows.Select(item => new SalesGroupedReadRow(item.Day.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture),
            item.Day.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture), item.InvoiceCount, item.LineCount, 0,
            Format(item.InvoiceValue), Format(item.LineValue), null)).ToArray();
        return (result, totalGroups.Value);
    }

    private IQueryable<SaleDocument> ApplyInvoiceGroupKey(SalesReportGroupDimension dimension, string key, IQueryable<SaleDocument> query)
    {
        return dimension switch
        {
            SalesReportGroupDimension.BusinessDate when DateOnly.TryParseExact(key, "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out var day)
                => query.Where(sale => sale.PostedAtUtc >= calendar.GetStartOfBusinessDateUtc(day) && sale.PostedAtUtc < calendar.GetStartOfBusinessDateUtc(day.AddDays(1))),
            SalesReportGroupDimension.Customer when key == "anonymous" => query.Where(sale => sale.CustomerId == null),
            SalesReportGroupDimension.Customer when Guid.TryParse(key, out var customerId) => query.Where(sale => sale.CustomerId == customerId),
            SalesReportGroupDimension.Store when Guid.TryParse(key, out var storeId) => query.Where(sale => sale.StoreLocationId == storeId),
            SalesReportGroupDimension.Employee when key == "unassigned" => query.Where(sale => sale.ActorUserId == null),
            SalesReportGroupDimension.Employee when Guid.TryParse(key, out var employeeId) => query.Where(sale => sale.ActorUserId == employeeId),
            _ => throw InvalidGroupKey()
        };
    }

    private IQueryable<SaleDocument> BuildInvoiceQuery(SalesReportReadQuery request, DateTimeOffset fromUtc, DateTimeOffset toUtc)
    {
        var query = db.SaleDocuments.AsNoTracking().Where(sale => sale.Status == SaleDocumentStatus.Posted && sale.PostedAtUtc >= fromUtc && sale.PostedAtUtc < toUtc);
        if (request.StoreId.HasValue) query = query.Where(sale => sale.StoreLocationId == request.StoreId.Value);
        if (request.CustomerId.HasValue) query = query.Where(sale => sale.CustomerId == request.CustomerId.Value);
        var search = NormalizeSearch(request.Search);
        if (search is not null)
        {
            var pattern = $"%{EscapeLike(search)}%";
            query = query.Where(sale => EF.Functions.ILike(sale.DocumentNumber.ToString(), pattern, "\\")
                || (request.IncludeCustomerIdentity && sale.CustomerId.HasValue && db.Customers.Any(customer => customer.Id == sale.CustomerId && EF.Functions.ILike(customer.NameAr, pattern, "\\")))
                || db.SaleLines.Any(line => line.SaleDocumentId == sale.Id && EF.Functions.ILike(line.ProductNameArSnapshot, pattern, "\\")));
        }
        return query;
    }

    private IQueryable<LegacySalesEvidence> BuildHistoricalQuery(HistoricalSalesReadQuery request)
    {
        var query = db.LegacySalesEvidence.AsNoTracking().Where(x => x.SourceTable == "Sales_header" || x.SourceTable == "Back_sales_header");
        if (request.SourceTable is not null) query = query.Where(x => x.SourceTable == request.SourceTable);
        if (request.InsertedFrom is { } from) query = query.Where(x => x.SourceInsertedAt >= calendar.GetStartOfBusinessDateUtc(from));
        if (request.InsertedTo is { } to) query = query.Where(x => x.SourceInsertedAt < calendar.GetStartOfBusinessDateUtc(to.AddDays(1)));
        if (request.CustomerId.HasValue) query = query.Where(x => x.CustomerId == request.CustomerId);
        if (request.StoreId.HasValue) query = query.Where(x => x.StoreLocationId == request.StoreId);
        if (request.ProductId.HasValue) query = query.Where(x => x.Lines.Any(line => line.CatalogProductId == request.ProductId));
        var search = NormalizeSearch(request.Search);
        if (search is not null) query = query.Where(x => x.SourceRecordId.Contains(search)
            || (x.SourceDocumentNumber != null && x.SourceDocumentNumber.Contains(search))
            || (x.CashierSourceId != null && x.CashierSourceId.Contains(search))
            || (x.InsertActorSourceId != null && x.InsertActorSourceId.Contains(search))
            || x.Lines.Any(line => line.CatalogProductId.HasValue && db.CatalogProducts.Any(product => product.Id == line.CatalogProductId && product.NameAr.Contains(search))));
        return ApplyHistoricalGroupFilter(query, request.GroupDimension, request.GroupKey, request.ActorRole);
    }

    private IQueryable<LegacySalesEvidence> ApplyHistoricalGroupFilter(IQueryable<LegacySalesEvidence> query,
        HistoricalSalesGroupDimension? dimension, string? key, string? actorRole)
    {
        if (dimension is null || key is null) return query;
        return dimension.Value switch
        {
            HistoricalSalesGroupDimension.SourceChronology when key == "unknown" => query.Where(x => x.SourceInsertedAt == null),
            HistoricalSalesGroupDimension.SourceChronology when DateOnly.TryParseExact(key, "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out var day)
                => query.Where(x => x.SourceInsertedAt.HasValue && x.SourceInsertedAt.Value.Date == day.ToDateTime(TimeOnly.MinValue)),
            HistoricalSalesGroupDimension.Product when key == "unmapped" => query.Where(x => x.Lines.Any(line => line.CatalogProductId == null)),
            HistoricalSalesGroupDimension.Product when Guid.TryParse(key, out var productId) => query.Where(x => x.Lines.Any(line => line.CatalogProductId == productId)),
            HistoricalSalesGroupDimension.Customer when key == "anonymous" => query.Where(x => x.CustomerId == null),
            HistoricalSalesGroupDimension.Customer when Guid.TryParse(key, out var customerId) => query.Where(x => x.CustomerId == customerId),
            HistoricalSalesGroupDimension.Store when key == "unresolved" => query.Where(x => x.StoreLocationId == null),
            HistoricalSalesGroupDimension.Store when Guid.TryParse(key, out var storeId) => query.Where(x => x.StoreLocationId == storeId),
            HistoricalSalesGroupDimension.Actor when actorRole == "Cashier" && key == "unlinked" => query.Where(x => x.CashierEmployeeId == null),
            HistoricalSalesGroupDimension.Actor when actorRole == "Cashier" && Guid.TryParse(key, out var cashierId) => query.Where(x => x.CashierEmployeeId == cashierId),
            HistoricalSalesGroupDimension.Actor when actorRole == "InsertedBy" && key == "unlinked" => query.Where(x => x.InsertActorEmployeeId == null),
            HistoricalSalesGroupDimension.Actor when actorRole == "InsertedBy" && Guid.TryParse(key, out var insertActorId) => query.Where(x => x.InsertActorEmployeeId == insertActorId),
            _ => throw InvalidGroupKey()
        };
    }

    public async Task<SalesCostCoverage> ReadCostCoverageAsync(DateTimeOffset fromUtc, DateTimeOffset untilUtc, Guid? storeId, CancellationToken cancellationToken = default)
    {
        var store = storeId?.ToString("D") ?? string.Empty;
        var result = await db.Database.SqlQuery<SalesCostCoverageAggregate>($"""
            WITH scoped_lines AS (
                SELECT line.id, line.cost_status, line.cost_amount, line.inventory_movement_id, line.line_total
                FROM sale_lines line JOIN sale_documents sale ON sale.id = line.sale_document_id
                WHERE sale.status = 'Posted' AND sale.posted_at_utc >= {fromUtc} AND sale.posted_at_utc < {untilUtc}
                  AND (NULLIF({store}, '') IS NULL OR sale.store_location_id = CAST(NULLIF({store}, '') AS uuid))
            ), issues AS (
                SELECT movement.stock_movement_id, count(*)::int AS issue_count,
                       count(*) FILTER (WHERE movement.amount IS NULL OR movement.status NOT IN ('Verified', 'VerifiedZero'))::int AS unknown_count,
                       coalesce(sum(-movement.amount) FILTER (WHERE movement.amount IS NOT NULL AND movement.status IN ('Verified', 'VerifiedZero')), 0)::numeric AS known_amount
                FROM inventory_cost_movements movement
                WHERE movement.kind = 'SaleIssue'
                GROUP BY movement.stock_movement_id
            ), corrections AS (
                SELECT original.stock_movement_id, count(*)::int AS correction_count,
                       coalesce(sum(correction.amount), 0)::numeric AS correction_amount
                FROM inventory_cost_movements correction
                JOIN inventory_cost_movements original ON original.id = correction.original_cost_movement_id
                WHERE correction.kind = 'HistoricalCostCorrection'
                GROUP BY original.stock_movement_id
            ), enriched AS (
                SELECT line.*,
                       coalesce(issue.issue_count, 0)::int AS issue_count,
                       coalesce(issue.unknown_count, 0)::int AS unknown_count,
                       coalesce(issue.known_amount, line.cost_amount, 0)::numeric AS known_amount,
                       coalesce(correction.correction_count, 0)::int AS correction_count,
                       coalesce(correction.correction_amount, 0)::numeric AS correction_amount
                FROM scoped_lines line
                LEFT JOIN issues issue ON issue.stock_movement_id = line.inventory_movement_id
                LEFT JOIN corrections correction ON correction.stock_movement_id = line.inventory_movement_id
            ), classified AS (
                SELECT *,
                  CASE WHEN cost_status IN ('Verified', 'VerifiedZero') THEN cost_status
                       WHEN issue_count > 0 AND unknown_count > 0 AND correction_count >= unknown_count
                         THEN CASE WHEN known_amount + correction_amount = 0 THEN 'VerifiedZero' ELSE 'Verified' END
                       WHEN known_amount + correction_amount > 0 THEN 'Partial'
                       ELSE 'Unknown' END AS effective_status,
                  CASE WHEN cost_status IN ('Verified', 'VerifiedZero') THEN coalesce(cost_amount, 0)
                       ELSE known_amount + correction_amount END AS effective_cost
                FROM enriched
            )
            SELECT count(*)::int AS "SaleLineCount",
                   count(*) FILTER (WHERE effective_status = 'Verified')::int AS "VerifiedCostLineCount",
                   count(*) FILTER (WHERE effective_status = 'VerifiedZero')::int AS "VerifiedZeroCostLineCount",
                   count(*) FILTER (WHERE effective_status = 'Partial')::int AS "PartialCostLineCount",
                   count(*) FILTER (WHERE effective_status IN ('Unknown', 'Unavailable'))::int AS "UnknownCostLineCount",
                   coalesce(sum(line_total), 0)::numeric AS "CommercialLineValue",
                   coalesce(sum(effective_cost), 0)::numeric AS "KnownCostSnapshotAmount"
            FROM classified
            """).SingleAsync(cancellationToken);
        return new SalesCostCoverage(result.SaleLineCount, result.VerifiedCostLineCount, result.VerifiedZeroCostLineCount,
            result.PartialCostLineCount, result.UnknownCostLineCount, result.CommercialLineValue, result.KnownCostSnapshotAmount);
    }

    public async Task<SalesCostGroupedReadResult> ReadCostGroupsAsync(SalesCostReportReadQuery request, CancellationToken cancellationToken = default)
    {
        var page = new PageRequest(request.Page, request.PageSize);
        var store = request.StoreId?.ToString("D") ?? string.Empty;
        var search = request.Search?.Trim() ?? string.Empty;
        const string invoiceKey = "sale_id::text";
        const string productKey = "product_id::text";
        var key = request.Grouping == SalesCostReportGrouping.Invoice ? invoiceKey : productKey;
        var label = request.Grouping == SalesCostReportGrouping.Invoice ? "document_number::text" : "min(product_name_ar)";
        var groupBy = request.Grouping == SalesCostReportGrouping.Invoice ? "sale_id::text, document_number::text" : "product_id::text";
        var sql = $"""
            WITH scoped AS (
                SELECT sale.id AS sale_id, sale.document_number, sale.posted_at_utc, sale.store_location_id,
                       line.id AS line_id, line.catalog_product_id AS product_id, line.product_name_ar_snapshot AS product_name_ar,
                       line.unit_definition_id AS unit_id, line.unit_name_ar_snapshot AS unit_name_ar,
                       line.exact_quantity_numerator, line.exact_quantity_denominator, line.quantity_text,
                       line.line_total, line.gross_amount, line.unit_price, line.original_unit_price, line.is_price_override, line.price_override_reason,
                       line.cost_status::text AS snapshot_status, line.cost_amount, line.inventory_movement_id
                FROM sale_documents sale
                JOIN sale_lines line ON line.sale_document_id = sale.id
                WHERE sale.status = 'Posted' AND sale.posted_at_utc >= @from_utc AND sale.posted_at_utc < @until_utc
                  AND (NULLIF(@store_id, '') IS NULL OR sale.store_location_id = CAST(NULLIF(@store_id, '') AS uuid))
                  AND (@search = '' OR sale.document_number::text ILIKE '%' || @search || '%'
                       OR line.product_name_ar_snapshot ILIKE '%' || @search || '%')
            ), issues AS (
                SELECT movement.stock_movement_id, count(*)::int AS issue_count,
                       count(*) FILTER (WHERE movement.amount IS NULL OR movement.status NOT IN ('Verified', 'VerifiedZero'))::int AS unknown_count,
                       coalesce(sum(-movement.amount) FILTER (WHERE movement.amount IS NOT NULL AND movement.status IN ('Verified', 'VerifiedZero')), 0)::numeric AS known_amount
                FROM inventory_cost_movements movement WHERE movement.kind = 'SaleIssue' GROUP BY movement.stock_movement_id
            ), corrections AS (
                SELECT original.stock_movement_id, count(*)::int AS correction_count,
                       coalesce(sum(correction.amount), 0)::numeric AS correction_amount
                FROM inventory_cost_movements correction
                JOIN inventory_cost_movements original ON original.id = correction.original_cost_movement_id
                WHERE correction.kind = 'HistoricalCostCorrection' GROUP BY original.stock_movement_id
            ), returned AS (
                SELECT original.stock_movement_id,
                       coalesce(sum(restore.amount) FILTER (WHERE restore.amount IS NOT NULL AND restore.status IN ('Verified', 'VerifiedZero')), 0)::numeric AS returned_cogs,
                       count(*) FILTER (WHERE restore.amount IS NULL OR restore.status NOT IN ('Verified', 'VerifiedZero'))::int AS unresolved_return_cost_count
                FROM inventory_cost_movements restore
                JOIN inventory_cost_movements original ON original.id = restore.original_cost_movement_id
                WHERE restore.kind = 'SaleReturnRestore' GROUP BY original.stock_movement_id
            ), commercial_return_cumulative AS (
                SELECT return_line.original_sale_line_id, return_document.created_at_utc, return_document.document_number,
                       return_line.id AS return_line_id,
                       round(original.line_total *
                           sum(return_line.exact_quantity_numerator::numeric / return_line.exact_quantity_denominator::numeric)
                               OVER (PARTITION BY return_line.original_sale_line_id ORDER BY return_document.created_at_utc, return_document.document_number, return_line.id)
                           / (original.exact_quantity_numerator::numeric / original.exact_quantity_denominator::numeric), 4) AS cumulative_net_value
                FROM sale_return_lines return_line
                JOIN sale_returns return_document ON return_document.id = return_line.sale_return_id AND return_document.status = 'Posted'
                JOIN sale_lines original ON original.id = return_line.original_sale_line_id
            ), commercial_return_allocations AS (
                SELECT original_sale_line_id,
                       cumulative_net_value - coalesce(lag(cumulative_net_value) OVER (PARTITION BY original_sale_line_id ORDER BY created_at_utc, document_number, return_line_id), 0)::numeric AS net_value
                FROM commercial_return_cumulative
            ), commercial_returns AS (
                SELECT original_sale_line_id, coalesce(sum(net_value), 0)::numeric AS returned_commercial_value,
                       0::int AS unresolved_return_commercial_count
                FROM commercial_return_allocations GROUP BY original_sale_line_id
            ), enriched AS (
                SELECT line.*,
                       coalesce(issue.issue_count, 0)::int AS issue_count,
                       coalesce(issue.unknown_count, 0)::int AS unknown_count,
                       coalesce(issue.known_amount, line.cost_amount, 0)::numeric AS known_amount,
                       coalesce(correction.correction_count, 0)::int AS correction_count,
                       coalesce(correction.correction_amount, 0)::numeric AS correction_amount,
                       coalesce(returned.returned_cogs, 0)::numeric AS returned_cogs,
                       coalesce(returned.unresolved_return_cost_count, 0)::int AS unresolved_return_cost_count,
                       coalesce(commercial_returns.returned_commercial_value, 0)::numeric AS returned_commercial_value,
                       coalesce(commercial_returns.unresolved_return_commercial_count, 0)::int AS unresolved_return_commercial_count
                FROM scoped line
                LEFT JOIN issues issue ON issue.stock_movement_id = line.inventory_movement_id
                LEFT JOIN corrections correction ON correction.stock_movement_id = line.inventory_movement_id
                LEFT JOIN returned ON returned.stock_movement_id = line.inventory_movement_id
                LEFT JOIN commercial_returns ON commercial_returns.original_sale_line_id = line.line_id
            ), classified AS (
                SELECT *,
                    CASE WHEN snapshot_status IN ('Verified', 'VerifiedZero') THEN snapshot_status
                         WHEN issue_count > 0 AND unknown_count > 0 AND correction_count >= unknown_count
                           THEN CASE WHEN known_amount + correction_amount = 0 THEN 'VerifiedZero' ELSE 'Verified' END
                         WHEN known_amount + correction_amount > 0 THEN 'Partial'
                         ELSE 'Unknown' END AS effective_status,
                    CASE WHEN snapshot_status IN ('Verified', 'VerifiedZero') THEN coalesce(cost_amount, 0)
                         ELSE known_amount + correction_amount END AS effective_cogs
                FROM enriched
            ), groups AS (
                SELECT {key} AS key, {label} AS label, count(DISTINCT sale_id)::int AS group_invoice_count,
                       count(*)::int AS group_sale_line_count, sum(line_total)::numeric AS group_commercial_line_value,
                       sum(gross_amount - line_total)::numeric AS group_recorded_discount,
                       count(*) FILTER (WHERE is_price_override)::int AS group_price_override_count,
                       coalesce(sum(CASE WHEN is_price_override THEN round((original_unit_price - unit_price) * exact_quantity_numerator::numeric / exact_quantity_denominator::numeric, 4) ELSE 0 END), 0)::numeric AS group_price_override_delta,
                       sum(returned_commercial_value)::numeric AS group_returned_commercial_value,
                       sum(unresolved_return_commercial_count)::int AS group_unresolved_return_commercial_count,
                       sum(effective_cogs)::numeric AS group_known_cogs, sum(returned_cogs)::numeric AS group_returned_cogs,
                       count(*) FILTER (WHERE effective_status = 'Verified')::int AS group_verified_line_count,
                       count(*) FILTER (WHERE effective_status = 'VerifiedZero')::int AS group_verified_zero_line_count,
                       count(*) FILTER (WHERE effective_status = 'Partial')::int AS group_partial_line_count,
                       count(*) FILTER (WHERE effective_status IN ('Unknown', 'Unavailable'))::int AS group_unknown_line_count,
                       sum(unresolved_return_cost_count)::int AS group_unresolved_return_cost_count
                FROM classified GROUP BY {groupBy}
            ), overall AS (
                SELECT count(DISTINCT sale_id)::int AS total_invoice_count, count(*)::int AS total_sale_line_count,
                       coalesce(sum(line_total), 0)::numeric AS total_commercial_line_value,
                       coalesce(sum(gross_amount - line_total), 0)::numeric AS total_recorded_discount,
                       count(*) FILTER (WHERE is_price_override)::int AS total_price_override_count,
                       coalesce(sum(CASE WHEN is_price_override THEN round((original_unit_price - unit_price) * exact_quantity_numerator::numeric / exact_quantity_denominator::numeric, 4) ELSE 0 END), 0)::numeric AS total_price_override_delta,
                       coalesce(sum(returned_commercial_value), 0)::numeric AS total_returned_commercial_value,
                       coalesce(sum(unresolved_return_commercial_count), 0)::int AS total_unresolved_return_commercial_count,
                       coalesce(sum(effective_cogs), 0)::numeric AS total_known_cogs,
                       coalesce(sum(returned_cogs), 0)::numeric AS total_returned_cogs,
                       count(*) FILTER (WHERE effective_status = 'Verified')::int AS total_verified_line_count,
                       count(*) FILTER (WHERE effective_status = 'VerifiedZero')::int AS total_verified_zero_line_count,
                       count(*) FILTER (WHERE effective_status = 'Partial')::int AS total_partial_line_count,
                       count(*) FILTER (WHERE effective_status IN ('Unknown', 'Unavailable'))::int AS total_unknown_line_count,
                       coalesce(sum(unresolved_return_cost_count), 0)::int AS total_unresolved_return_cost_count
                FROM classified
            )
            SELECT groups.key AS "Key", groups.label AS "Label", groups.group_invoice_count AS "GroupInvoiceCount",
                   groups.group_sale_line_count AS "GroupSaleLineCount", groups.group_commercial_line_value AS "GroupCommercialLineValue",
                   groups.group_recorded_discount AS "GroupRecordedDiscount", groups.group_price_override_count AS "GroupPriceOverrideCount",
                   groups.group_price_override_delta AS "GroupPriceOverrideDelta",
                   groups.group_returned_commercial_value AS "GroupReturnedCommercialValue",
                   groups.group_unresolved_return_commercial_count AS "GroupUnresolvedReturnCommercialCount",
                   groups.group_known_cogs AS "GroupKnownCogs", groups.group_returned_cogs AS "GroupReturnedCogs",
                   groups.group_verified_line_count AS "GroupVerifiedLineCount", groups.group_verified_zero_line_count AS "GroupVerifiedZeroLineCount",
                   groups.group_partial_line_count AS "GroupPartialLineCount", groups.group_unknown_line_count AS "GroupUnknownLineCount",
                   groups.group_unresolved_return_cost_count AS "GroupUnresolvedReturnCostCount", count(*) OVER()::int AS "TotalGroupCount",
                   overall.total_invoice_count AS "TotalInvoiceCount", overall.total_sale_line_count AS "TotalSaleLineCount",
                   overall.total_commercial_line_value AS "TotalCommercialLineValue",
                   overall.total_recorded_discount AS "TotalRecordedDiscount", overall.total_price_override_count AS "TotalPriceOverrideCount",
                   overall.total_price_override_delta AS "TotalPriceOverrideDelta",
                   overall.total_returned_commercial_value AS "TotalReturnedCommercialValue",
                   overall.total_unresolved_return_commercial_count AS "TotalUnresolvedReturnCommercialCount",
                   overall.total_known_cogs AS "TotalKnownCogs",
                   overall.total_returned_cogs AS "TotalReturnedCogs", overall.total_verified_line_count AS "TotalVerifiedLineCount",
                   overall.total_verified_zero_line_count AS "TotalVerifiedZeroLineCount", overall.total_partial_line_count AS "TotalPartialLineCount",
                   overall.total_unknown_line_count AS "TotalUnknownLineCount", overall.total_unresolved_return_cost_count AS "TotalUnresolvedReturnCostCount"
            FROM groups CROSS JOIN overall ORDER BY groups.label, groups.key OFFSET @skip LIMIT @take
            """;
        var result = await db.Database.SqlQueryRaw<SalesCostGroupSqlRow>(sql,
            new NpgsqlParameter("from_utc", request.FromUtc), new NpgsqlParameter("until_utc", request.UntilUtc),
            new NpgsqlParameter("store_id", store), new NpgsqlParameter("search", search),
            new NpgsqlParameter("skip", page.Skip), new NpgsqlParameter("take", page.PageSize)).ToListAsync(cancellationToken);
        if (result.Count == 0) return new(request.Grouping, [], page.Page, page.PageSize, 0, 0, 0, 0m, 0m, 0, 0m, 0m, 0m, 0, 0, 0, 0, 0, 0, 0);
        var first = result[0];
        return new(request.Grouping, result.Select(row => new SalesCostGroupedReadRow(row.Key, row.Label,
                row.GroupInvoiceCount, row.GroupSaleLineCount, row.GroupCommercialLineValue, row.GroupRecordedDiscount, row.GroupPriceOverrideCount, row.GroupPriceOverrideDelta,
                row.GroupReturnedCommercialValue, row.GroupKnownCogs, row.GroupReturnedCogs,
                row.GroupUnresolvedReturnCommercialCount, row.GroupVerifiedLineCount, row.GroupVerifiedZeroLineCount,
                row.GroupPartialLineCount, row.GroupUnknownLineCount, row.GroupUnresolvedReturnCostCount)).ToArray(),
            page.Page, page.PageSize, first.TotalGroupCount, first.TotalInvoiceCount, first.TotalSaleLineCount,
            first.TotalCommercialLineValue, first.TotalRecordedDiscount, first.TotalPriceOverrideCount, first.TotalPriceOverrideDelta, first.TotalReturnedCommercialValue, first.TotalKnownCogs, first.TotalReturnedCogs,
            first.TotalUnresolvedReturnCommercialCount,
            first.TotalVerifiedLineCount, first.TotalVerifiedZeroLineCount, first.TotalPartialLineCount,
            first.TotalUnknownLineCount, first.TotalUnresolvedReturnCostCount);
    }

    public async Task<SalesCostGroupDetailsReadResult> ReadCostGroupDetailsAsync(SalesCostReportReadQuery request, string groupKey, int pageNumber, int pageSize, CancellationToken cancellationToken = default)
    {
        if (!Guid.TryParse(groupKey, out var parsedKey))
            throw new ApplicationValidationException(new Dictionary<string, string[]> { ["groupKey"] = ["مفتاح مجموعة التكلفة غير صالح."] });
        var invoiceId = request.Grouping == SalesCostReportGrouping.Invoice ? parsedKey : (Guid?)null;
        var productId = request.Grouping == SalesCostReportGrouping.Product ? parsedKey : (Guid?)null;
        var page = new PageRequest(pageNumber, pageSize);
        var store = request.StoreId?.ToString("D") ?? string.Empty;
        var search = request.Search?.Trim() ?? string.Empty;
        var rows = await db.Database.SqlQuery<SalesCostLineSqlRow>($"""
            WITH scoped AS (
                SELECT sale.id AS sale_id, sale.document_number, sale.posted_at_utc, line.id AS line_id,
                       line.catalog_product_id AS product_id, line.product_name_ar_snapshot AS product_name_ar,
                       line.unit_definition_id AS unit_id, line.unit_name_ar_snapshot AS unit_name_ar,
                       line.exact_quantity_numerator, line.exact_quantity_denominator, line.quantity_text,
                       line.line_total, line.gross_amount, line.unit_price, line.original_unit_price, line.is_price_override, line.price_override_reason,
                       line.cost_status::text AS snapshot_status, line.cost_amount, line.inventory_movement_id
                FROM sale_documents sale JOIN sale_lines line ON line.sale_document_id = sale.id
                WHERE sale.status = 'Posted' AND sale.posted_at_utc >= {request.FromUtc} AND sale.posted_at_utc < {request.UntilUtc}
                  AND (NULLIF({store}, '') IS NULL OR sale.store_location_id = CAST(NULLIF({store}, '') AS uuid))
                  AND ({invoiceId}::uuid IS NULL OR sale.id = {invoiceId})
                  AND ({productId}::uuid IS NULL OR line.catalog_product_id = {productId})
                  AND (NULLIF({search}, '') IS NULL OR sale.document_number::text ILIKE '%' || {search} || '%'
                       OR line.product_name_ar_snapshot ILIKE '%' || {search} || '%')
            ), issues AS (
                SELECT movement.stock_movement_id, count(*)::int AS issue_count,
                       count(*) FILTER (WHERE movement.amount IS NULL OR movement.status NOT IN ('Verified', 'VerifiedZero'))::int AS unknown_count,
                       coalesce(sum(-movement.amount) FILTER (WHERE movement.amount IS NOT NULL AND movement.status IN ('Verified', 'VerifiedZero')), 0)::numeric AS known_amount
                FROM inventory_cost_movements movement WHERE movement.kind = 'SaleIssue' GROUP BY movement.stock_movement_id
            ), corrections AS (
                SELECT original.stock_movement_id, count(*)::int AS correction_count,
                       coalesce(sum(correction.amount), 0)::numeric AS correction_amount
                FROM inventory_cost_movements correction JOIN inventory_cost_movements original ON original.id = correction.original_cost_movement_id
                WHERE correction.kind = 'HistoricalCostCorrection' GROUP BY original.stock_movement_id
            ), returned AS (
                SELECT original.stock_movement_id,
                       coalesce(sum(restore.amount) FILTER (WHERE restore.amount IS NOT NULL AND restore.status IN ('Verified', 'VerifiedZero')), 0)::numeric AS returned_cogs,
                       count(*) FILTER (WHERE restore.amount IS NULL OR restore.status NOT IN ('Verified', 'VerifiedZero'))::int AS unresolved_return_cost_count
                FROM inventory_cost_movements restore JOIN inventory_cost_movements original ON original.id = restore.original_cost_movement_id
                WHERE restore.kind = 'SaleReturnRestore' GROUP BY original.stock_movement_id
            ), return_lines AS (
                SELECT line.original_sale_line_id, count(*)::int AS return_line_count
                FROM sale_return_lines line JOIN sale_returns document ON document.id = line.sale_return_id
                WHERE document.status = 'Posted' GROUP BY line.original_sale_line_id
            ), commercial_return_cumulative AS (
                SELECT return_line.original_sale_line_id, return_document.created_at_utc, return_document.document_number,
                       return_line.id AS return_line_id,
                       round(original.line_total *
                           sum(return_line.exact_quantity_numerator::numeric / return_line.exact_quantity_denominator::numeric)
                               OVER (PARTITION BY return_line.original_sale_line_id ORDER BY return_document.created_at_utc, return_document.document_number, return_line.id)
                           / (original.exact_quantity_numerator::numeric / original.exact_quantity_denominator::numeric), 4) AS cumulative_net_value
                FROM sale_return_lines return_line
                JOIN sale_returns return_document ON return_document.id = return_line.sale_return_id AND return_document.status = 'Posted'
                JOIN sale_lines original ON original.id = return_line.original_sale_line_id
            ), commercial_return_allocations AS (
                SELECT original_sale_line_id,
                       cumulative_net_value - coalesce(lag(cumulative_net_value) OVER (PARTITION BY original_sale_line_id ORDER BY created_at_utc, document_number, return_line_id), 0)::numeric AS net_value
                FROM commercial_return_cumulative
            ), commercial_returns AS (
                SELECT original_sale_line_id, coalesce(sum(net_value), 0)::numeric AS returned_commercial_value,
                       0::int AS unresolved_return_commercial_count
                FROM commercial_return_allocations GROUP BY original_sale_line_id
            ), enriched AS (
                SELECT line.*, coalesce(issue.issue_count, 0)::int AS issue_count,
                       coalesce(issue.unknown_count, 0)::int AS unknown_count,
                       coalesce(issue.known_amount, line.cost_amount, 0)::numeric AS known_amount,
                       coalesce(correction.correction_count, 0)::int AS correction_count,
                       coalesce(correction.correction_amount, 0)::numeric AS correction_amount,
                       coalesce(returned.returned_cogs, 0)::numeric AS returned_cogs,
                       coalesce(returned.unresolved_return_cost_count, 0)::int AS unresolved_return_cost_count,
                       coalesce(commercial_returns.returned_commercial_value, 0)::numeric AS returned_commercial_value,
                       coalesce(commercial_returns.unresolved_return_commercial_count, 0)::int AS unresolved_return_commercial_count,
                       coalesce(return_lines.return_line_count, 0)::int AS return_line_count
                FROM scoped line
                LEFT JOIN issues issue ON issue.stock_movement_id = line.inventory_movement_id
                LEFT JOIN corrections correction ON correction.stock_movement_id = line.inventory_movement_id
                LEFT JOIN returned ON returned.stock_movement_id = line.inventory_movement_id
                LEFT JOIN commercial_returns ON commercial_returns.original_sale_line_id = line.line_id
                LEFT JOIN return_lines ON return_lines.original_sale_line_id = line.line_id
            ), classified AS (
                SELECT *,
                    CASE WHEN snapshot_status IN ('Verified', 'VerifiedZero') THEN snapshot_status
                         WHEN issue_count > 0 AND unknown_count > 0 AND correction_count >= unknown_count
                           THEN CASE WHEN known_amount + correction_amount = 0 THEN 'VerifiedZero' ELSE 'Verified' END
                         WHEN known_amount + correction_amount > 0 THEN 'Partial' ELSE 'Unknown' END AS effective_status,
                    CASE WHEN snapshot_status IN ('Verified', 'VerifiedZero') THEN coalesce(cost_amount, 0)
                         ELSE known_amount + correction_amount END AS effective_cogs
                FROM enriched
            )
            SELECT sale_id AS "SaleId", document_number AS "InvoiceNumber", posted_at_utc AS "PostedAtUtc",
                   product_id AS "ProductId", product_name_ar AS "ProductNameAr", unit_id AS "UnitId", unit_name_ar AS "UnitNameAr",
                   exact_quantity_numerator AS "QuantityNumerator", exact_quantity_denominator AS "QuantityDenominator", quantity_text AS "QuantityText",
                   line_total AS "CommercialLineValue", (gross_amount - line_total) AS "RecordedDiscount",
                   is_price_override AS "IsPriceOverride", price_override_reason AS "PriceOverrideReason",
                   CASE WHEN is_price_override THEN round((original_unit_price - unit_price) * exact_quantity_numerator::numeric / exact_quantity_denominator::numeric, 4) ELSE 0 END AS "PriceOverrideDelta",
                   returned_commercial_value AS "ReturnedCommercialValue",
                   unresolved_return_commercial_count AS "UnresolvedReturnCommercialCount", effective_status AS "CostStatus",
                   CASE WHEN effective_status IN ('Verified', 'VerifiedZero', 'Partial') THEN effective_cogs ELSE NULL END AS "KnownCogs",
                   returned_cogs AS "ReturnedCogs", return_line_count AS "ReturnLineCount", unresolved_return_cost_count AS "UnresolvedReturnCostCount",
                   count(*) OVER()::int AS "TotalCount", sum(line_total) OVER()::numeric AS "TotalCommercialLineValue",
                   coalesce(sum(returned_commercial_value) OVER(), 0)::numeric AS "TotalReturnedCommercialValue",
                   coalesce(sum(unresolved_return_commercial_count) OVER(), 0)::int AS "TotalUnresolvedReturnCommercialCount",
                   coalesce(sum(effective_cogs) OVER(), 0)::numeric AS "TotalKnownCogs",
                   coalesce(sum(returned_cogs) OVER(), 0)::numeric AS "TotalReturnedCogs",
                   count(*) FILTER (WHERE effective_status = 'Verified') OVER()::int AS "TotalVerifiedLineCount",
                   count(*) FILTER (WHERE effective_status = 'VerifiedZero') OVER()::int AS "TotalVerifiedZeroLineCount",
                   count(*) FILTER (WHERE effective_status = 'Partial') OVER()::int AS "TotalPartialLineCount",
                   count(*) FILTER (WHERE effective_status IN ('Unknown', 'Unavailable')) OVER()::int AS "TotalUnknownLineCount",
                   coalesce(sum(unresolved_return_cost_count) OVER(), 0)::int AS "TotalUnresolvedReturnCostCount"
            FROM classified ORDER BY posted_at_utc DESC, document_number DESC, sale_id, line_id
            OFFSET {page.Skip} LIMIT {page.PageSize}
            """).ToListAsync(cancellationToken);
        if (rows.Count == 0) return new([], page.Page, page.PageSize, 0, 0m, 0m, 0, 0m, 0m, 0, 0, 0, 0, 0);
        var totals = rows[0];
        return new(rows.Select(row => new SalesCostLineReadRow(row.SaleId, row.InvoiceNumber, row.PostedAtUtc,
                row.ProductId, row.ProductNameAr, row.UnitId, row.UnitNameAr, row.QuantityNumerator,
                row.QuantityDenominator, row.QuantityText, row.CommercialLineValue, row.RecordedDiscount, row.IsPriceOverride, row.PriceOverrideReason, row.PriceOverrideDelta, row.ReturnedCommercialValue,
                row.UnresolvedReturnCommercialCount, row.CostStatus, row.KnownCogs, row.ReturnedCogs,
                row.ReturnLineCount, row.UnresolvedReturnCostCount)).ToArray(), page.Page, page.PageSize,
            totals.TotalCount, totals.TotalCommercialLineValue, totals.TotalReturnedCommercialValue,
            totals.TotalUnresolvedReturnCommercialCount, totals.TotalKnownCogs, totals.TotalReturnedCogs,
            totals.TotalVerifiedLineCount, totals.TotalVerifiedZeroLineCount, totals.TotalPartialLineCount,
            totals.TotalUnknownLineCount, totals.TotalUnresolvedReturnCostCount);
    }

    private IQueryable<SaleLine> FilteredLines(IQueryable<SaleDocument> invoices)
        => db.SaleLines.AsNoTracking().Where(line => invoices.Any(sale => sale.Id == line.SaleDocumentId));

    private async Task<(int InvoiceCount, int LineCount, int PaymentCount, decimal InvoiceValue, decimal LineValue, decimal PaymentValue)> ReadFullTotalsAsync(IQueryable<SaleDocument> invoices, CancellationToken ct)
    {
        var invoiceCount = await invoices.CountAsync(ct);
        var invoiceValue = await invoices.SumAsync(sale => (decimal?)sale.Total, ct) ?? 0m;
        var lineSummary = await FilteredLines(invoices).GroupBy(_ => 1).Select(group => new { Count = group.Count(), Value = group.Sum(line => line.LineTotal) }).SingleOrDefaultAsync(ct);
        var paymentQuery = from payment in db.SalePaymentAllocations.AsNoTracking()
                           where invoices.Any(sale => sale.Id == payment.SaleDocumentId)
                           select payment;
        var paymentSummary = await paymentQuery.GroupBy(_ => 1).Select(group => new { Count = group.Count(), Value = group.Sum(item => item.Amount) }).SingleOrDefaultAsync(ct);
        return (invoiceCount, lineSummary?.Count ?? 0, paymentSummary?.Count ?? 0, invoiceValue, lineSummary?.Value ?? 0m, paymentSummary?.Value ?? 0m);
    }

    private (DateTimeOffset StartUtc, DateTimeOffset EndUtc) ResolveBounds(DateOnly from, DateOnly to)
    {
        if (to < from || to.DayNumber - from.DayNumber > 366) throw new ApplicationValidationException(new Dictionary<string, string[]> { ["period"] = ["الفترة لازم تكون صحيحة وبحد أقصى سنة."] });
        return (calendar.GetStartOfBusinessDateUtc(from), calendar.GetStartOfBusinessDateUtc(to.AddDays(1)));
    }

    private static string NormalizeTimeGroup(string? groupBy)
    {
        var value = (groupBy ?? "day").Trim().ToLowerInvariant();
        if (value is not ("day" or "week" or "month")) throw new ApplicationValidationException(new Dictionary<string, string[]> { ["groupBy"] = ["التجميع الزمني غير مدعوم."] });
        return value;
    }

    private static string NormalizePaymentMethodKey(string key)
    {
        var value = key.Trim();
        if (value.Length is < 1 or > 20) throw InvalidGroupKey();
        return value;
    }

    private static string? NormalizeSearch(string? search) => string.IsNullOrWhiteSpace(search) ? null : search.Trim();
    private static string EscapeLike(string value) => value.Replace("\\", "\\\\", StringComparison.Ordinal).Replace("%", "\\%", StringComparison.Ordinal).Replace("_", "\\_", StringComparison.Ordinal);
    private static string Format(decimal value) => value.ToString("0.####", CultureInfo.InvariantCulture);
    private static string? Percent(int current, int previous) => previous == 0 ? (current == 0 ? "0" : null) : Math.Round((current - previous) * 100m / previous, 2, MidpointRounding.AwayFromZero).ToString("0.##", CultureInfo.InvariantCulture);
    private static string? Percent(decimal current, decimal previous) => previous == 0 ? (current == 0 ? "0" : null) : Math.Round((current - previous) * 100m / previous, 2, MidpointRounding.AwayFromZero).ToString("0.##", CultureInfo.InvariantCulture);
    private static ApplicationValidationException InvalidGrouping() => new(new Dictionary<string, string[]> { ["groupBy"] = ["نوع التجميع غير معروف."] });
    private static ApplicationValidationException InvalidGroupKey() => new(new Dictionary<string, string[]> { ["groupKey"] = ["مفتاح المجموعة غير صالح."] });
}
