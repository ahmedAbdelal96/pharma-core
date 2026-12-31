// SQL fragments below are compile-time constants or allowlisted sort/group expressions;
// every user value travels as an NpgsqlParameter.
#pragma warning disable EF1003
using Microsoft.EntityFrameworkCore;
using Npgsql;
using PharmaCore.Api.Common.Exceptions;
using PharmaCore.Api.Common.Pagination;
using PharmaCore.Api.Modules.Sales.Entities;
using PharmaCore.Api.Modules.Sales.Interfaces;

namespace PharmaCore.Api.Modules.Sales.Services;

/// <summary>R9 discounts/overrides, payment mix/fees and held sales.</summary>
public sealed partial class SalesReportingReader
{
    private sealed class DiscountGroupSqlRow
    {
        public string Key { get; set; } = ""; public string Label { get; set; } = "";
        public int InvoiceCount { get; set; } public int SaleLineCount { get; set; }
        public decimal GrossProductValue { get; set; } public decimal LineDiscount { get; set; }
        public decimal InvoiceDiscount { get; set; } public decimal DiscountTotal { get; set; }
        public int PriceOverrideCount { get; set; } public decimal PriceOverrideDelta { get; set; }
        public decimal? MaxInvoiceDiscountPercent { get; set; }
        public decimal? CurrentLimitPercent { get; set; } public decimal? CurrentLimitAmount { get; set; }
        public int? InvoicesOverCurrentLimit { get; set; } public int TotalGroupCount { get; set; }
    }

    private sealed class DiscountTotalsSqlRow
    {
        public int InvoiceCount { get; set; } public int SaleLineCount { get; set; }
        public decimal GrossProductValue { get; set; } public decimal LineDiscount { get; set; }
        public decimal InvoiceDiscount { get; set; } public decimal DiscountTotal { get; set; }
        public int PriceOverrideCount { get; set; } public decimal PriceOverrideDelta { get; set; }
    }

    // One scoped line population for every grouping and the line drill-down:
    // posted lines with a recorded discount or a price override.
    private const string DiscountScopedCte = """
        scoped AS (
            SELECT sale.id AS sale_id, sale.document_number, sale.posted_at_utc, sale.store_location_id,
                   sale.customer_id, sale.actor_user_id, sale.subtotal AS invoice_subtotal,
                   line.id AS line_id, line.catalog_product_id AS product_id,
                   line.product_name_ar_snapshot AS product_name, line.unit_name_ar_snapshot AS unit_name,
                   line.quantity_text, line.gross_amount, line.line_total,
                   line.line_discount_amount, line.allocated_invoice_discount_amount,
                   (line.gross_amount - line.line_total)::numeric AS discount_total,
                   line.is_price_override, line.discount_reason, line.price_override_reason,
                   CASE WHEN line.is_price_override THEN round((line.original_unit_price - line.unit_price)
                       * line.exact_quantity_numerator::numeric / line.exact_quantity_denominator::numeric, 4)
                        ELSE 0 END AS override_delta
            FROM sale_documents sale
            JOIN sale_lines line ON line.sale_document_id = sale.id
            WHERE sale.status = 'Posted' AND sale.posted_at_utc >= @from_utc AND sale.posted_at_utc < @until_utc
              AND (NULLIF(@store_id, '') IS NULL OR sale.store_location_id = CAST(NULLIF(@store_id, '') AS uuid))
              AND (NULLIF(@customer_id, '') IS NULL OR sale.customer_id = CAST(NULLIF(@customer_id, '') AS uuid))
              AND (NULLIF(@employee_id, '') IS NULL OR sale.actor_user_id = CAST(NULLIF(@employee_id, '') AS uuid))
              AND (line.gross_amount <> line.line_total OR line.is_price_override)
              AND (@search = '' OR strpos(lower(sale.document_number::text), lower(@search)) > 0
                   OR strpos(lower(line.product_name_ar_snapshot), lower(@search)) > 0
                   OR (@include_customer AND EXISTS (SELECT 1 FROM customers c WHERE c.id = sale.customer_id
                        AND strpos(lower(c.name_ar), lower(@search)) > 0))
                   OR (@include_employee AND EXISTS (SELECT 1 FROM user_accounts u WHERE u.id = sale.actor_user_id
                        AND strpos(lower(u.display_name), lower(@search)) > 0)))
        ), invoice_discounts AS (
            SELECT sale_id, actor_user_id, invoice_subtotal,
                   sum(discount_total)::numeric AS invoice_discount
            FROM scoped GROUP BY sale_id, actor_user_id, invoice_subtotal
        )
        """;

    private static NpgsqlParameter[] DiscountParameters(SalesDiscountReadQuery query, DateTimeOffset fromUtc, DateTimeOffset untilUtc) =>
    [
        new("from_utc", fromUtc), new("until_utc", untilUtc),
        new("store_id", query.StoreId?.ToString("D") ?? string.Empty),
        new("customer_id", query.CustomerId?.ToString("D") ?? string.Empty),
        new("employee_id", query.EmployeeUserId?.ToString("D") ?? string.Empty),
        new("search", NormalizeSearch(query.Search) ?? string.Empty),
        new("include_customer", query.IncludeCustomerIdentity),
        new("include_employee", query.IncludeEmployeeIdentity),
    ];

    private static string NormalizeDiscountGroupBy(string? groupBy)
    {
        var value = (groupBy ?? "actor").Trim().ToLowerInvariant();
        if (value is not ("actor" or "product" or "customer" or "invoice"))
            throw new ApplicationValidationException(new Dictionary<string, string[]> { ["groupBy"] = ["التجميع بالمستخدم أو الصنف أو العميل أو الفاتورة فقط."] });
        return value;
    }

    public async Task<SalesDiscountReadResult> ReadSalesDiscountsAsync(SalesDiscountReadQuery query, CancellationToken cancellationToken = default)
    {
        var bounds = ResolveBounds(query.From, query.To);
        var page = PageRequest.ForReportExport(query.Page, query.PageSize);
        var groupBy = NormalizeDiscountGroupBy(query.GroupBy);
        var (sort, descending) = R9Sort(query.SortBy, query.SortDirection, "discount",
            ["discount", "label", "invoices", "override", "overridedelta", "gross"]);
        var snapshot = await R9SnapshotAsync(cancellationToken);
        try
        {
            var parameters = DiscountParameters(query, bounds.StartUtc, bounds.EndUtc);
            var (keyExpr, labelExpr, groupExpr) = groupBy switch
            {
                "product" => ("scoped.product_id::text", "max(scoped.product_name)", "scoped.product_id"),
                "customer" => ("coalesce(scoped.customer_id::text, 'none')",
                    "CASE WHEN NOT @include_customer THEN 'عميل مسجل' WHEN scoped.customer_id IS NULL THEN 'بدون عميل مسجل' ELSE coalesce(max(customer.name_ar), 'عميل غير مرتبط') END",
                    "scoped.customer_id"),
                "invoice" => ("scoped.sale_id::text", "scoped.document_number::text", "scoped.sale_id, scoped.document_number"),
                _ => ("coalesce(scoped.actor_user_id::text, 'none')",
                    "CASE WHEN NOT @include_employee THEN 'موظف' ELSE coalesce(max(actor.display_name), 'غير محدد') END",
                    "scoped.actor_user_id"),
            };
            var joins = groupBy switch
            {
                "customer" => "LEFT JOIN customers customer ON customer.id = scoped.customer_id",
                "actor" => "LEFT JOIN user_accounts actor ON actor.id = scoped.actor_user_id",
                _ => "",
            };
            var orderBy = sort switch
            {
                "label" => descending ? "label DESC, key ASC" : "label ASC, key ASC",
                "invoices" => descending ? "invoice_count DESC, discount_total DESC, key ASC" : "invoice_count ASC, discount_total ASC, key ASC",
                "override" or "overridedelta" => descending ? "override_delta DESC, discount_total DESC, key ASC" : "override_delta ASC, discount_total ASC, key ASC",
                "gross" => descending ? "gross_product DESC, key ASC" : "gross_product ASC, key ASC",
                _ => descending ? "discount_total DESC, override_delta DESC, key ASC" : "discount_total ASC, override_delta ASC, key ASC",
            };
            // Current per-user limits are read live and labelled as current, never as a
            // sale-time snapshot (no such snapshot exists). Over-limit compares each
            // invoice's combined discount to the actor's CURRENT limit.
            var actorExtras = groupBy == "actor" ? """
                , (SELECT max(u.max_sales_discount_percent) FROM user_accounts u WHERE u.id = groups.actor_user_id) AS current_limit_percent
                , (SELECT max(u.max_sales_discount_amount) FROM user_accounts u WHERE u.id = groups.actor_user_id) AS current_limit_amount
                , (SELECT count(*)::int FROM invoice_discounts inv
                    LEFT JOIN user_accounts u ON u.id = inv.actor_user_id
                    WHERE inv.actor_user_id IS NOT DISTINCT FROM groups.actor_user_id
                      AND ((u.max_sales_discount_percent IS NOT NULL AND inv.invoice_subtotal > 0
                            AND round(inv.invoice_discount / inv.invoice_subtotal * 100, 4) > u.max_sales_discount_percent)
                           OR (u.max_sales_discount_amount IS NOT NULL AND inv.invoice_discount > u.max_sales_discount_amount))) AS over_limit
                , (SELECT max(CASE WHEN inv.invoice_subtotal > 0
                        THEN round(inv.invoice_discount / inv.invoice_subtotal * 100, 4) END)
                   FROM invoice_discounts inv WHERE inv.actor_user_id IS NOT DISTINCT FROM groups.actor_user_id) AS max_invoice_percent
                """ : """
                , NULL::numeric AS current_limit_percent, NULL::numeric AS current_limit_amount
                , NULL::int AS over_limit
                , (SELECT max(CASE WHEN inv.invoice_subtotal > 0
                        THEN round(inv.invoice_discount / inv.invoice_subtotal * 100, 4) END)
                   FROM invoice_discounts inv WHERE inv.sale_id::text = groups.key) AS max_invoice_percent
                """;
            var actorKeyColumn = groupBy == "actor" ? ", scoped.actor_user_id AS actor_user_id" : "";
            var actorGroupColumn = groupBy == "actor" ? ", scoped.actor_user_id" : "";
            var rows = await db.Database.SqlQueryRaw<DiscountGroupSqlRow>("WITH " + DiscountScopedCte + $"""
                , groups AS (
                    SELECT {keyExpr} AS key, {labelExpr} AS label {actorKeyColumn},
                           count(DISTINCT scoped.sale_id)::int AS invoice_count, count(*)::int AS line_count,
                           sum(scoped.gross_amount)::numeric AS gross_product,
                           sum(scoped.line_discount_amount)::numeric AS line_discount,
                           sum(scoped.allocated_invoice_discount_amount)::numeric AS invoice_discount,
                           sum(scoped.discount_total)::numeric AS discount_total,
                           count(*) FILTER (WHERE scoped.is_price_override)::int AS override_count,
                           coalesce(sum(scoped.override_delta), 0)::numeric AS override_delta
                    FROM scoped {joins} GROUP BY {groupExpr}{actorGroupColumn}
                )
                SELECT groups.key AS "Key", groups.label AS "Label", groups.invoice_count AS "InvoiceCount",
                       groups.line_count AS "SaleLineCount", groups.gross_product AS "GrossProductValue",
                       groups.line_discount AS "LineDiscount", groups.invoice_discount AS "InvoiceDiscount",
                       groups.discount_total AS "DiscountTotal", groups.override_count AS "PriceOverrideCount",
                       groups.override_delta AS "PriceOverrideDelta",
                       enriched.max_invoice_percent AS "MaxInvoiceDiscountPercent",
                       enriched.current_limit_percent AS "CurrentLimitPercent",
                       enriched.current_limit_amount AS "CurrentLimitAmount",
                       enriched.over_limit AS "InvoicesOverCurrentLimit",
                       count(*) OVER()::int AS "TotalGroupCount"
                FROM groups
                CROSS JOIN LATERAL (SELECT 1 AS one {actorExtras.Replace("groups.", "groups.")}) enriched
                ORDER BY {orderBy.Replace("discount_total", "groups.discount_total").Replace("override_delta", "groups.override_delta").Replace("invoice_count", "groups.invoice_count").Replace("gross_product", "groups.gross_product").Replace("label", "groups.label").Replace("key", "groups.key")}
                OFFSET @skip LIMIT @take
                """, parameters.Concat([new NpgsqlParameter("skip", page.Skip), new NpgsqlParameter("take", page.PageSize)]).ToArray())
                .ToListAsync(cancellationToken);
            var totalsRow = await db.Database.SqlQueryRaw<DiscountTotalsSqlRow>("WITH " + DiscountScopedCte + """
                SELECT count(DISTINCT sale_id)::int AS "InvoiceCount", count(*)::int AS "SaleLineCount",
                       coalesce(sum(gross_amount), 0)::numeric AS "GrossProductValue",
                       coalesce(sum(line_discount_amount), 0)::numeric AS "LineDiscount",
                       coalesce(sum(allocated_invoice_discount_amount), 0)::numeric AS "InvoiceDiscount",
                       coalesce(sum(discount_total), 0)::numeric AS "DiscountTotal",
                       count(*) FILTER (WHERE is_price_override)::int AS "PriceOverrideCount",
                       coalesce(sum(override_delta), 0)::numeric AS "PriceOverrideDelta"
                FROM scoped
                """, parameters).SingleAsync(cancellationToken);
            await CommitSnapshotAsync(snapshot, cancellationToken);
            return new(groupBy, rows.Select(row => new SalesDiscountGroupRow(row.Key, row.Label, row.InvoiceCount,
                    row.SaleLineCount, row.GrossProductValue, row.LineDiscount, row.InvoiceDiscount, row.DiscountTotal,
                    row.PriceOverrideCount, row.PriceOverrideDelta,
                    groupBy is "actor" or "invoice" ? row.MaxInvoiceDiscountPercent : null,
                    row.CurrentLimitPercent, row.CurrentLimitAmount, row.InvoicesOverCurrentLimit)).ToArray(),
                page.Page, page.PageSize, rows.FirstOrDefault()?.TotalGroupCount ?? 0,
                new(totalsRow.InvoiceCount, totalsRow.SaleLineCount, totalsRow.GrossProductValue,
                    totalsRow.LineDiscount, totalsRow.InvoiceDiscount, totalsRow.DiscountTotal,
                    totalsRow.PriceOverrideCount, totalsRow.PriceOverrideDelta));
        }
        catch
        {
            snapshot?.Dispose();
            throw;
        }
    }

    private sealed class DiscountLineSqlRow
    {
        public Guid SaleId { get; set; } public long InvoiceNumber { get; set; }
        public DateTimeOffset PostedAtUtc { get; set; } public Guid ProductId { get; set; }
        public string ProductNameAr { get; set; } = ""; public string UnitNameAr { get; set; } = "";
        public string QuantityText { get; set; } = ""; public Guid? CustomerId { get; set; }
        public string? CustomerNameAr { get; set; } public Guid? EmployeeUserId { get; set; }
        public string? EmployeeName { get; set; } public decimal GrossAmount { get; set; }
        public decimal LineDiscount { get; set; } public decimal InvoiceDiscountAllocated { get; set; }
        public decimal DiscountTotal { get; set; } public bool IsPriceOverride { get; set; }
        public decimal PriceOverrideDelta { get; set; } public string? DiscountReason { get; set; }
        public string? PriceOverrideReason { get; set; } public int TotalCount { get; set; }
        public decimal TotalDiscount { get; set; } public decimal TotalOverrideDelta { get; set; }
    }

    public async Task<SalesDiscountLinesResult> ReadSalesDiscountLinesAsync(SalesDiscountReadQuery query, string? groupKey, CancellationToken cancellationToken = default)
    {
        var bounds = ResolveBounds(query.From, query.To);
        var page = PageRequest.ForReportExport(query.Page, query.PageSize);
        var groupBy = NormalizeDiscountGroupBy(query.GroupBy);
        var (sort, descending) = R9Sort(query.SortBy, query.SortDirection, "postedatutc",
            ["postedatutc", "discount", "override", "overridedelta", "number"]);
        var key = (groupKey ?? string.Empty).Trim();
        var snapshot = await R9SnapshotAsync(cancellationToken);
        try
        {
            var parameters = DiscountParameters(query, bounds.StartUtc, bounds.EndUtc)
                .Concat([new NpgsqlParameter("group_key", key)]).ToArray();
            var groupFilter = groupBy switch
            {
                "product" => "(@group_key = '' OR scoped.product_id::text = @group_key)",
                "customer" => "(@group_key = '' OR coalesce(scoped.customer_id::text, 'none') = @group_key)",
                "invoice" => "(@group_key = '' OR scoped.sale_id::text = @group_key)",
                _ => "(@group_key = '' OR coalesce(scoped.actor_user_id::text, 'none') = @group_key)",
            };
            var orderBy = sort switch
            {
                "discount" => descending ? "discount_total DESC, posted_at_utc DESC, document_number DESC, line_id DESC" : "discount_total ASC, posted_at_utc ASC, document_number ASC, line_id ASC",
                "override" or "overridedelta" => descending ? "override_delta DESC, posted_at_utc DESC, document_number DESC, line_id DESC" : "override_delta ASC, posted_at_utc ASC, document_number ASC, line_id ASC",
                "number" => descending ? "document_number DESC, line_id DESC" : "document_number ASC, line_id ASC",
                _ => descending ? "posted_at_utc DESC, document_number DESC, line_id DESC" : "posted_at_utc ASC, document_number ASC, line_id ASC",
            };
            var rows = await db.Database.SqlQueryRaw<DiscountLineSqlRow>("WITH " + DiscountScopedCte + $"""
                , filtered AS (SELECT scoped.* FROM scoped WHERE {groupFilter})
                SELECT sale_id AS "SaleId", document_number AS "InvoiceNumber", posted_at_utc AS "PostedAtUtc",
                       product_id AS "ProductId", product_name AS "ProductNameAr", unit_name AS "UnitNameAr",
                       quantity_text AS "QuantityText",
                       CASE WHEN @include_customer THEN customer_id END AS "CustomerId",
                       CASE WHEN NOT @include_customer THEN NULL WHEN customer_id IS NULL THEN 'بدون عميل مسجل'
                            ELSE coalesce((SELECT c.name_ar FROM customers c WHERE c.id = customer_id), 'عميل غير مرتبط') END AS "CustomerNameAr",
                       CASE WHEN @include_employee THEN actor_user_id END AS "EmployeeUserId",
                       CASE WHEN NOT @include_employee THEN NULL
                            ELSE coalesce((SELECT u.display_name FROM user_accounts u WHERE u.id = actor_user_id), 'غير محدد') END AS "EmployeeName",
                       gross_amount AS "GrossAmount", line_discount_amount AS "LineDiscount",
                       allocated_invoice_discount_amount AS "InvoiceDiscountAllocated",
                       discount_total AS "DiscountTotal", is_price_override AS "IsPriceOverride",
                       override_delta AS "PriceOverrideDelta", discount_reason AS "DiscountReason",
                       price_override_reason AS "PriceOverrideReason",
                       count(*) OVER()::int AS "TotalCount",
                       coalesce(sum(discount_total) OVER(), 0)::numeric AS "TotalDiscount",
                       coalesce(sum(override_delta) OVER(), 0)::numeric AS "TotalOverrideDelta"
                FROM filtered ORDER BY {orderBy} OFFSET @skip LIMIT @take
                """, parameters.Concat([new NpgsqlParameter("skip", page.Skip), new NpgsqlParameter("take", page.PageSize)]).ToArray())
                .ToListAsync(cancellationToken);
            await CommitSnapshotAsync(snapshot, cancellationToken);
            var first = rows.FirstOrDefault();
            return new(rows.Select(row => new SalesDiscountLineRow(row.SaleId, row.InvoiceNumber, row.PostedAtUtc,
                    row.ProductId, row.ProductNameAr, row.UnitNameAr, row.QuantityText, row.CustomerId,
                    row.CustomerNameAr, row.EmployeeUserId, row.EmployeeName, row.GrossAmount, row.LineDiscount,
                    row.InvoiceDiscountAllocated, row.DiscountTotal, row.IsPriceOverride, row.PriceOverrideDelta,
                    row.DiscountReason, row.PriceOverrideReason)).ToArray(),
                page.Page, page.PageSize, first?.TotalCount ?? 0,
                first?.TotalDiscount ?? 0m, first?.TotalOverrideDelta ?? 0m);
        }
        catch
        {
            snapshot?.Dispose();
            throw;
        }
    }

    private sealed class PaymentMixSqlRow
    {
        public string Method { get; set; } = ""; public Guid? AccountId { get; set; }
        public string? AccountName { get; set; } public int AllocationCount { get; set; }
        public int InvoiceCount { get; set; } public decimal GrossAllocation { get; set; }
        public decimal CustomerFee { get; set; } public decimal PharmacyFee { get; set; }
        public decimal RefundsByMethod { get; set; } public int TotalGroupCount { get; set; }
    }

    private sealed class PaymentMixTotalsSqlRow
    {
        public int AllocationCount { get; set; } public int InvoiceCount { get; set; }
        public decimal GrossAllocation { get; set; } public decimal CustomerFee { get; set; }
        public decimal PharmacyFee { get; set; } public decimal RefundsByMethod { get; set; }
        public decimal FilteredInvoiceTotal { get; set; }
    }

    public async Task<PaymentMixReadResult> ReadPaymentMixAsync(PaymentMixReadQuery query, CancellationToken cancellationToken = default)
    {
        var bounds = ResolveBounds(query.From, query.To);
        var page = PageRequest.ForReportExport(query.Page, query.PageSize);
        var (sort, descending) = R9Sort(query.SortBy, query.SortDirection, "gross",
            ["gross", "method", "invoices", "fees", "pharmacyfee", "net", "netsettled"]);
        var snapshot = await R9SnapshotAsync(cancellationToken);
        try
        {
            var parameters = new[]
            {
                new NpgsqlParameter("from_utc", bounds.StartUtc), new NpgsqlParameter("until_utc", bounds.EndUtc),
                new NpgsqlParameter("store_id", query.StoreId?.ToString("D") ?? string.Empty),
                new NpgsqlParameter("account_id", query.AccountId?.ToString("D") ?? string.Empty),
                new NpgsqlParameter("method", (query.Method ?? string.Empty).Trim()),
                new NpgsqlParameter("employee_id", query.EmployeeUserId?.ToString("D") ?? string.Empty),
                new NpgsqlParameter("customer_id", query.CustomerId?.ToString("D") ?? string.Empty),
                new NpgsqlParameter("search", NormalizeSearch(query.Search) ?? string.Empty),
            };
            // Allocation grain for money; invoice total counted once per invoice in totals.
            // Refunds are return documents of the period by refund method (event basis),
            // shown beside allocations and only then netted in an explicitly labelled column.
            const string scopedCte = """
                scoped AS (
                    SELECT allocation.id, allocation.sale_document_id, allocation.method, allocation.account_id,
                           allocation.amount, allocation.customer_fee_amount, allocation.pharmacy_fee_amount,
                           sale.total AS invoice_total
                    FROM sale_payment_allocations allocation
                    JOIN sale_documents sale ON sale.id = allocation.sale_document_id AND sale.status = 'Posted'
                    WHERE sale.posted_at_utc >= @from_utc AND sale.posted_at_utc < @until_utc
                      AND (NULLIF(@store_id, '') IS NULL OR sale.store_location_id = CAST(NULLIF(@store_id, '') AS uuid))
                      AND (NULLIF(@account_id, '') IS NULL OR allocation.account_id = CAST(NULLIF(@account_id, '') AS uuid))
                      AND (@method = '' OR allocation.method = @method)
                      AND (NULLIF(@employee_id, '') IS NULL OR sale.actor_user_id = CAST(NULLIF(@employee_id, '') AS uuid))
                      AND (NULLIF(@customer_id, '') IS NULL OR sale.customer_id = CAST(NULLIF(@customer_id, '') AS uuid))
                      AND (@search = '' OR strpos(lower(sale.document_number::text), lower(@search)) > 0
                           OR strpos(lower(allocation.method), lower(@search)) > 0
                           OR EXISTS (SELECT 1 FROM financial_accounts a WHERE a.id = allocation.account_id
                                AND strpos(lower(a.name), lower(@search)) > 0))
                ), refunds AS (
                    SELECT refund_method AS method, coalesce(sum(total_refund_amount), 0)::numeric AS refund_amount
                    FROM sale_returns
                    WHERE status = 'Posted' AND created_at_utc >= @from_utc AND created_at_utc < @until_utc
                      AND refund_method IS NOT NULL AND total_refund_amount > 0
                      AND (NULLIF(@store_id, '') IS NULL OR store_location_id = CAST(NULLIF(@store_id, '') AS uuid))
                      AND (@method = '' OR refund_method = @method)
                      AND (NULLIF(@employee_id, '') IS NULL OR actor_user_id = CAST(NULLIF(@employee_id, '') AS uuid))
                      AND (NULLIF(@customer_id, '') IS NULL OR customer_id = CAST(NULLIF(@customer_id, '') AS uuid))
                    GROUP BY refund_method
                )
                """;
            var orderBy = sort switch
            {
                "method" => descending ? "method DESC, account_name DESC NULLS LAST" : "method ASC, account_name ASC NULLS LAST",
                "invoices" => descending ? "invoice_count DESC, gross_allocation DESC, method ASC" : "invoice_count ASC, gross_allocation ASC, method ASC",
                "fees" or "pharmacyfee" => descending ? "pharmacy_fee DESC, gross_allocation DESC, method ASC" : "pharmacy_fee ASC, gross_allocation ASC, method ASC",
                "net" or "netsettled" => descending ? "net_settled DESC, method ASC" : "net_settled ASC, method ASC",
                _ => descending ? "gross_allocation DESC, method ASC, account_id ASC NULLS LAST" : "gross_allocation ASC, method ASC, account_id ASC NULLS LAST",
            };
            var rows = await db.Database.SqlQueryRaw<PaymentMixSqlRow>("WITH " + scopedCte + $"""
                , groups AS (
                    SELECT scoped.method, scoped.account_id, max(account.name) AS account_name,
                           count(*)::int AS allocation_count, count(DISTINCT scoped.sale_document_id)::int AS invoice_count,
                           sum(scoped.amount)::numeric AS gross_allocation,
                           sum(scoped.customer_fee_amount)::numeric AS customer_fee,
                           sum(scoped.pharmacy_fee_amount)::numeric AS pharmacy_fee,
                           (sum(scoped.amount) + sum(scoped.customer_fee_amount) - sum(scoped.pharmacy_fee_amount))::numeric AS net_settled
                    FROM scoped LEFT JOIN financial_accounts account ON account.id = scoped.account_id
                    GROUP BY scoped.method, scoped.account_id
                ), with_refunds AS (
                    SELECT groups.*,
                           CASE WHEN groups.account_id IS NULL THEN coalesce(refunds.refund_amount, 0)
                                ELSE 0 END::numeric AS refunds_by_method
                    FROM groups LEFT JOIN refunds ON refunds.method = groups.method
                    UNION ALL
                    SELECT refunds.method, NULL, NULL, 0, 0, 0, 0, 0, 0, refunds.refund_amount
                    FROM refunds WHERE NOT EXISTS (SELECT 1 FROM groups WHERE groups.method = refunds.method)
                )
                SELECT method AS "Method", account_id AS "AccountId", account_name AS "AccountName",
                       allocation_count AS "AllocationCount", invoice_count AS "InvoiceCount",
                       gross_allocation AS "GrossAllocation", customer_fee AS "CustomerFee",
                       pharmacy_fee AS "PharmacyFee", refunds_by_method AS "RefundsByMethod",
                       count(*) OVER()::int AS "TotalGroupCount"
                FROM with_refunds ORDER BY {orderBy} OFFSET @skip LIMIT @take
                """, parameters.Concat([new NpgsqlParameter("skip", page.Skip), new NpgsqlParameter("take", page.PageSize)]).ToArray())
                .ToListAsync(cancellationToken);
            var totalsRow = await db.Database.SqlQueryRaw<PaymentMixTotalsSqlRow>("WITH " + scopedCte + """
                SELECT count(*)::int AS "AllocationCount",
                       count(DISTINCT sale_document_id)::int AS "InvoiceCount",
                       coalesce(sum(amount), 0)::numeric AS "GrossAllocation",
                       coalesce(sum(customer_fee_amount), 0)::numeric AS "CustomerFee",
                       coalesce(sum(pharmacy_fee_amount), 0)::numeric AS "PharmacyFee",
                       coalesce((SELECT sum(refund_amount) FROM refunds), 0)::numeric AS "RefundsByMethod",
                       coalesce((SELECT sum(invoice_total) FROM (SELECT DISTINCT sale_document_id, invoice_total FROM scoped) invoices), 0)::numeric AS "FilteredInvoiceTotal"
                FROM scoped
                """, parameters).SingleAsync(cancellationToken);
            await CommitSnapshotAsync(snapshot, cancellationToken);
            var items = rows.Select(row =>
            {
                var netSettled = row.GrossAllocation + row.CustomerFee - row.PharmacyFee;
                return new PaymentMixRow(row.Method, row.AccountId, row.AccountName, row.AllocationCount,
                    row.InvoiceCount, row.GrossAllocation, row.CustomerFee, row.PharmacyFee, netSettled,
                    row.RefundsByMethod, netSettled - row.RefundsByMethod);
            }).ToArray();
            var netTotal = totalsRow.GrossAllocation + totalsRow.CustomerFee - totalsRow.PharmacyFee;
            return new(items, page.Page, page.PageSize, rows.FirstOrDefault()?.TotalGroupCount ?? 0,
                new(totalsRow.AllocationCount, totalsRow.InvoiceCount, totalsRow.GrossAllocation,
                    totalsRow.CustomerFee, totalsRow.PharmacyFee, netTotal, totalsRow.RefundsByMethod,
                    netTotal - totalsRow.RefundsByMethod, totalsRow.FilteredInvoiceTotal,
                    totalsRow.GrossAllocation - totalsRow.FilteredInvoiceTotal));
        }
        catch
        {
            snapshot?.Dispose();
            throw;
        }
    }

    public async Task<HeldSalesReadResult> ReadHeldSalesAsync(HeldSalesReadQuery query, CancellationToken cancellationToken = default)
    {
        var page = PageRequest.ForReportExport(query.Page, query.PageSize);
        var (sort, descending) = R9Sort(query.SortBy, query.SortDirection, "createdatutc",
            ["createdatutc", "age", "value", "estimatedtotal", "customer", "employee"]);
        var status = (query.Status ?? "held").Trim().ToLowerInvariant();
        if (status is not ("held" or "completed" or "cancelled" or "all"))
            throw new ApplicationValidationException(new Dictionary<string, string[]> { ["status"] = ["اختار معلقة أو اكتملت أو اتلغت أو الكل."] });
        DateTimeOffset? fromUtc = null, untilUtc = null;
        if (query.From.HasValue || query.To.HasValue)
        {
            var from = query.From ?? query.To!.Value;
            var to = query.To ?? query.From!.Value;
            var bounds = ResolveBounds(from, to);
            fromUtc = bounds.StartUtc; untilUtc = bounds.EndUtc;
        }
        var snapshot = await R9SnapshotAsync(cancellationToken);
        try
        {
            var held = db.HeldSales.AsNoTracking().Include(x => x.Lines).AsQueryable();
            if (query.StoreId.HasValue) held = held.Where(x => x.StoreLocationId == query.StoreId.Value);
            if (query.CustomerId.HasValue) held = held.Where(x => x.CustomerId == query.CustomerId.Value);
            if (query.EmployeeUserId.HasValue) held = held.Where(x => x.CreatedByUserId == query.EmployeeUserId.Value);
            if (fromUtc.HasValue) held = held.Where(x => x.CreatedAtUtc >= fromUtc.Value && x.CreatedAtUtc < untilUtc!.Value);
            var search = NormalizeSearch(query.Search);
            var all = await held.OrderByDescending(x => x.CreatedAtUtc).ThenByDescending(x => x.Id)
                .ToListAsync(cancellationToken);
            var storeNames = await db.StoreLocations.AsNoTracking()
                .ToDictionaryAsync(x => x.Id, x => x.NameAr, cancellationToken);
            var customerNames = query.IncludeCustomerIdentity
                ? await db.Customers.AsNoTracking().ToDictionaryAsync(x => x.Id, x => x.NameAr, cancellationToken)
                : new Dictionary<Guid, string>();
            var employeeNames = query.IncludeEmployeeIdentity
                ? await db.UserAccounts.AsNoTracking().ToDictionaryAsync(x => x.Id, x => x.DisplayName, cancellationToken)
                : new Dictionary<Guid, string>();
            var completedIds = all.Where(h => h.CompletedSaleDocumentId.HasValue)
                .Select(h => h.CompletedSaleDocumentId!.Value).Distinct().ToArray();
            var completedNumbers = completedIds.Length == 0
                ? new Dictionary<Guid, long>()
                : await db.SaleDocuments.AsNoTracking().Where(x => completedIds.Contains(x.Id))
                    .ToDictionaryAsync(x => x.Id, x => x.DocumentNumber, cancellationToken);
            bool Matches(HeldSale item)
            {
                if (search is null) return true;
                return item.Lines.Any(line => line.ProductNameArSnapshot.Contains(search, StringComparison.OrdinalIgnoreCase))
                    || (item.Notes?.Contains(search, StringComparison.OrdinalIgnoreCase) ?? false)
                    || (query.IncludeCustomerIdentity && item.CustomerId.HasValue
                        && customerNames.GetValueOrDefault(item.CustomerId.Value, "").Contains(search, StringComparison.OrdinalIgnoreCase))
                    || (query.IncludeEmployeeIdentity
                        && employeeNames.GetValueOrDefault(item.CreatedByUserId, "").Contains(search, StringComparison.OrdinalIgnoreCase));
            }
            var cohort = all.Where(Matches).ToArray();
            var filtered = cohort.Where(item => status == "all"
                || (status == "held" && item.Status == HeldSaleStatus.Held)
                || (status == "completed" && item.Status == HeldSaleStatus.Completed)
                || (status == "cancelled" && item.Status == HeldSaleStatus.Cancelled)).ToArray();
            var values = filtered.ToDictionary(item => item.Id, SalesMoneyMath.EstimatedHeldTotal);
            var ordered = (sort, descending) switch
            {
                ("age", true) => filtered.OrderBy(x => x.CreatedAtUtc).ThenBy(x => x.Id),
                ("age", false) => filtered.OrderByDescending(x => x.CreatedAtUtc).ThenByDescending(x => x.Id),
                ("value" or "estimatedtotal", true) => filtered.OrderByDescending(x => values[x.Id].HasValue)
                    .ThenByDescending(x => values[x.Id]).ThenByDescending(x => x.CreatedAtUtc).ThenByDescending(x => x.Id),
                ("value" or "estimatedtotal", false) => filtered.OrderByDescending(x => values[x.Id].HasValue)
                    .ThenBy(x => values[x.Id]).ThenBy(x => x.CreatedAtUtc).ThenBy(x => x.Id),
                ("customer", true) => filtered.OrderByDescending(x => x.CustomerId.HasValue
                        ? customerNames.GetValueOrDefault(x.CustomerId.Value) : null)
                    .ThenByDescending(x => x.CreatedAtUtc).ThenByDescending(x => x.Id),
                ("customer", false) => filtered.OrderBy(x => x.CustomerId.HasValue
                        ? customerNames.GetValueOrDefault(x.CustomerId.Value) : null)
                    .ThenBy(x => x.CreatedAtUtc).ThenBy(x => x.Id),
                ("employee", true) => filtered.OrderByDescending(x => employeeNames.GetValueOrDefault(x.CreatedByUserId))
                    .ThenByDescending(x => x.CreatedAtUtc).ThenByDescending(x => x.Id),
                ("employee", false) => filtered.OrderBy(x => employeeNames.GetValueOrDefault(x.CreatedByUserId))
                    .ThenBy(x => x.CreatedAtUtc).ThenBy(x => x.Id),
                (_, true) => filtered.OrderByDescending(x => x.CreatedAtUtc).ThenByDescending(x => x.Id),
                _ => filtered.OrderBy(x => x.CreatedAtUtc).ThenBy(x => x.Id),
            };
            var items = ordered.Skip(page.Skip).Take(page.PageSize).Select(item => new HeldSaleRow(
                item.Id, item.CreatedAtUtc, item.UpdatedAtUtc, item.Status.ToString(),
                item.StoreLocationId, storeNames.GetValueOrDefault(item.StoreLocationId, ""),
                query.IncludeCustomerIdentity ? item.CustomerId : null,
                !query.IncludeCustomerIdentity ? null
                    : item.CustomerId.HasValue ? customerNames.GetValueOrDefault(item.CustomerId.Value, "عميل غير مرتبط")
                    : "بدون عميل مسجل",
                query.IncludeEmployeeIdentity ? item.CreatedByUserId : null,
                query.IncludeEmployeeIdentity ? employeeNames.GetValueOrDefault(item.CreatedByUserId, "غير محدد") : null,
                item.Lines.Count, values[item.Id], item.PaymentMethod, item.Notes,
                item.CompletedSaleDocumentId,
                item.CompletedSaleDocumentId.HasValue
                    ? completedNumbers.GetValueOrDefault(item.CompletedSaleDocumentId.Value) : null,
                item.CompletedAtUtc, item.CancelledAtUtc)).ToArray();
            var currentlyHeld = cohort.Where(x => x.Status == HeldSaleStatus.Held).ToArray();
            var heldValues = currentlyHeld.Select(SalesMoneyMath.EstimatedHeldTotal).ToArray();
            var completed = cohort.Count(x => x.Status == HeldSaleStatus.Completed);
            var totals = new HeldSalesTotals(currentlyHeld.Length,
                heldValues.Where(x => x.HasValue).Sum(x => x!.Value), heldValues.Count(x => !x.HasValue),
                currentlyHeld.OrderBy(x => x.CreatedAtUtc).FirstOrDefault()?.CreatedAtUtc,
                cohort.Length, completed, cohort.Count(x => x.Status == HeldSaleStatus.Cancelled),
                currentlyHeld.Length,
                cohort.Length == 0 ? null : Math.Round(completed * 100m / cohort.Length, 2, MidpointRounding.AwayFromZero));
            await CommitSnapshotAsync(snapshot, cancellationToken);
            return new(items, page.Page, page.PageSize, filtered.Length, totals);
        }
        catch
        {
            snapshot?.Dispose();
            throw;
        }
    }
}
