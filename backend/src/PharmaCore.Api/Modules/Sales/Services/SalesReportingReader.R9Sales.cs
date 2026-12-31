// SQL fragments below are compile-time constants or allowlisted sort/group expressions;
// every user value travels as an NpgsqlParameter.
#pragma warning disable EF1003
using System.Data;
using Microsoft.EntityFrameworkCore;
using Npgsql;
using PharmaCore.Api.Common.Exceptions;
using PharmaCore.Api.Common.Pagination;
using PharmaCore.Api.Modules.Sales.Entities;
using PharmaCore.Api.Modules.Sales.Interfaces;

namespace PharmaCore.Api.Modules.Sales.Services;

/// <summary>R9: sales detail and returns. Definitions in metric dictionary §9.</summary>
public sealed partial class SalesReportingReader
{
    private static (string Sort, bool Descending) R9Sort(string? sortBy, string? direction, string fallback, string[] allowed)
    {
        var descending = !string.Equals(direction, "asc", StringComparison.OrdinalIgnoreCase);
        if (!string.IsNullOrWhiteSpace(direction)
            && !string.Equals(direction, "asc", StringComparison.OrdinalIgnoreCase)
            && !string.Equals(direction, "desc", StringComparison.OrdinalIgnoreCase))
            throw new ApplicationValidationException(new Dictionary<string, string[]> { ["sortDirection"] = ["اتجاه الترتيب تصاعدي أو تنازلي فقط."] });
        var sort = string.IsNullOrWhiteSpace(sortBy) ? fallback : sortBy.Trim().ToLowerInvariant();
        if (!allowed.Contains(sort))
            throw new ApplicationValidationException(new Dictionary<string, string[]> { ["sortBy"] = ["عمود الترتيب غير مدعوم في التقرير ده."] });
        return (sort, descending);
    }

    private async Task<IDisposable?> R9SnapshotAsync(CancellationToken ct)
        => db.Database.CurrentTransaction is null
            ? await db.Database.BeginTransactionAsync(IsolationLevel.RepeatableRead, ct)
            : null;

    private static async Task CommitSnapshotAsync(IDisposable? snapshot, CancellationToken ct)
    {
        if (snapshot is Microsoft.EntityFrameworkCore.Storage.IDbContextTransaction tx)
            await tx.CommitAsync(ct);
        snapshot?.Dispose();
    }

    // Commercial return value per return line: cumulative allocation of the original
    // line net total, exactly as ReadOperatingActivityAsync defines it. A return line
    // without an original sale-line link has NO row here: unknown, never invented.
    private const string CommercialReturnCte = """
        commercial_cumulative AS (
            SELECT return_line.id AS return_line_id, return_document.id AS return_id,
                   return_document.created_at_utc, return_document.document_number,
                   return_line.original_sale_line_id, original.sale_document_id AS original_sale_id,
                   round(original.line_total *
                       sum(return_line.exact_quantity_numerator::numeric / return_line.exact_quantity_denominator::numeric)
                           OVER (PARTITION BY return_line.original_sale_line_id
                                 ORDER BY return_document.created_at_utc, return_document.document_number, return_line.id)
                       / nullif(original.exact_quantity_numerator::numeric / original.exact_quantity_denominator::numeric, 0), 4) AS cumulative_net_value
            FROM sale_return_lines return_line
            JOIN sale_returns return_document ON return_document.id = return_line.sale_return_id AND return_document.status = 'Posted'
            JOIN sale_lines original ON original.id = return_line.original_sale_line_id
        ), commercial_values AS (
            SELECT return_line_id, return_id, created_at_utc, original_sale_id,
                   cumulative_net_value - coalesce(lag(cumulative_net_value) OVER (
                       PARTITION BY original_sale_line_id ORDER BY created_at_utc, document_number, return_line_id), 0)::numeric AS commercial_value
            FROM commercial_cumulative
        )
        """;

    private sealed class SalesDetailSqlRow
    {
        public Guid Id { get; set; } public long DocumentNumber { get; set; }
        public DateTimeOffset PostedAtUtc { get; set; } public Guid StoreId { get; set; }
        public string StoreNameAr { get; set; } = ""; public Guid? CustomerId { get; set; }
        public string? CustomerNameAr { get; set; } public Guid? EmployeeUserId { get; set; }
        public string? EmployeeName { get; set; } public int LineCount { get; set; }
        public decimal GrossProductValue { get; set; } public decimal LineDiscount { get; set; }
        public decimal InvoiceDiscount { get; set; } public decimal DiscountTotal { get; set; }
        public decimal ProductNetValue { get; set; } public decimal ServiceIncome { get; set; }
        public decimal InvoiceTotal { get; set; } public string SettlementKind { get; set; } = "";
        public decimal SettledNowAmount { get; set; } public decimal CreditAmount { get; set; }
        public decimal ReturnsAgainstInvoice { get; set; } public int ReturnDocumentCount { get; set; }
        public int TotalCount { get; set; }
    }

    private sealed class SalesDetailTotalsSqlRow
    {
        public int InvoiceCount { get; set; } public int LineCount { get; set; }
        public decimal GrossProductValue { get; set; } public decimal LineDiscount { get; set; }
        public decimal InvoiceDiscount { get; set; } public decimal DiscountTotal { get; set; }
        public decimal ProductNetValue { get; set; } public decimal ServiceIncome { get; set; }
        public decimal GrossInvoiceValue { get; set; } public decimal SettledNowAmount { get; set; }
        public decimal CreditAmount { get; set; } public int CashInvoiceCount { get; set; }
        public int CreditInvoiceCount { get; set; } public int MixedInvoiceCount { get; set; }
        public int UnknownSettlementCount { get; set; }
        public decimal ReturnsAgainstFilteredInvoices { get; set; }
        public int ReturnsAgainstFilteredInvoiceCount { get; set; }
    }

    private sealed class SalesDetailBucketSqlRow
    {
        public int Key { get; set; } public int InvoiceCount { get; set; } public decimal InvoiceTotal { get; set; }
    }

    public async Task<SalesDetailReadResult> ReadSalesDetailAsync(SalesDetailReadQuery query, CancellationToken cancellationToken = default)
    {
        var bounds = ResolveBounds(query.From, query.To);
        var page = PageRequest.ForReportExport(query.Page, query.PageSize);
        var (sort, descending) = R9Sort(query.SortBy, query.SortDirection, "postedatutc",
            ["postedatutc", "number", "total", "discount", "customer", "employee"]);
        var settlement = (query.Settlement ?? "").Trim().ToLowerInvariant();
        if (settlement is not ("" or "settled" or "credit" or "mixed"))
            throw new ApplicationValidationException(new Dictionary<string, string[]> { ["settlement"] = ["اختار مسدد أو آجل أو مختلط."] });
        var search = NormalizeSearch(query.Search) ?? string.Empty;
        var method = (query.PaymentMethod ?? string.Empty).Trim();
        var snapshot = await R9SnapshotAsync(cancellationToken);
        try
        {
            var parameters = new[]
            {
                new NpgsqlParameter("from_utc", bounds.StartUtc), new NpgsqlParameter("until_utc", bounds.EndUtc),
                new NpgsqlParameter("store_id", query.StoreId?.ToString("D") ?? string.Empty),
                new NpgsqlParameter("customer_id", query.CustomerId?.ToString("D") ?? string.Empty),
                new NpgsqlParameter("employee_id", query.EmployeeUserId?.ToString("D") ?? string.Empty),
                new NpgsqlParameter("account_id", query.AccountId?.ToString("D") ?? string.Empty),
                new NpgsqlParameter("settlement", settlement), new NpgsqlParameter("method", method),
                new NpgsqlParameter("search", search),
                new NpgsqlParameter("include_customer", query.IncludeCustomerIdentity),
                new NpgsqlParameter("include_employee", query.IncludeEmployeeIdentity),
            };
            var scopedCte = "WITH " + CommercialReturnCte + """
                , invoice_returns AS (
                    SELECT original_sale_id, coalesce(sum(commercial_value), 0)::numeric AS returns_value,
                           count(DISTINCT return_id)::int AS return_documents
                    FROM commercial_values GROUP BY original_sale_id
                ), scoped AS (
                    SELECT sale.id, sale.document_number, sale.posted_at_utc, sale.store_location_id,
                           sale.customer_id, sale.actor_user_id, sale.subtotal, sale.line_discount_total,
                           sale.invoice_discount_amount, sale.additional_charge_total, sale.total,
                           coalesce(lines.line_count, 0)::int AS line_count,
                           coalesce(lines.gross_product, 0)::numeric AS gross_product,
                           coalesce(lines.discount_total, 0)::numeric AS discount_total,
                           coalesce(pay.settled_now, 0)::numeric AS settled_now,
                           coalesce(pay.credit, 0)::numeric AS credit,
                           coalesce(pay.allocation_count, 0)::int AS allocation_count,
                           CASE WHEN coalesce(pay.allocation_count, 0) = 0 THEN 'unknown'
                                WHEN coalesce(pay.credit, 0) > 0 AND coalesce(pay.settled_now, 0) > 0 THEN 'mixed'
                                WHEN coalesce(pay.credit, 0) > 0 THEN 'credit' ELSE 'settled' END AS settlement_kind,
                           coalesce(ret.returns_value, 0)::numeric AS returns_against_invoice,
                           coalesce(ret.return_documents, 0)::int AS return_documents
                    FROM sale_documents sale
                    LEFT JOIN (SELECT sale_document_id, count(*)::int AS line_count,
                                      sum(gross_amount)::numeric AS gross_product,
                                      sum(gross_amount - line_total)::numeric AS discount_total
                               FROM sale_lines GROUP BY sale_document_id) lines ON lines.sale_document_id = sale.id
                    LEFT JOIN (SELECT sale_document_id, count(*)::int AS allocation_count,
                                      coalesce(sum(amount) FILTER (WHERE method <> 'Credit'), 0)::numeric AS settled_now,
                                      coalesce(sum(amount) FILTER (WHERE method = 'Credit'), 0)::numeric AS credit
                               FROM sale_payment_allocations GROUP BY sale_document_id) pay ON pay.sale_document_id = sale.id
                    LEFT JOIN invoice_returns ret ON ret.original_sale_id = sale.id
                    WHERE sale.status = 'Posted' AND sale.posted_at_utc >= @from_utc AND sale.posted_at_utc < @until_utc
                      AND (NULLIF(@store_id, '') IS NULL OR sale.store_location_id = CAST(NULLIF(@store_id, '') AS uuid))
                      AND (NULLIF(@customer_id, '') IS NULL OR sale.customer_id = CAST(NULLIF(@customer_id, '') AS uuid))
                      AND (NULLIF(@employee_id, '') IS NULL OR sale.actor_user_id = CAST(NULLIF(@employee_id, '') AS uuid))
                      AND (@method = '' OR EXISTS (SELECT 1 FROM sale_payment_allocations p
                            WHERE p.sale_document_id = sale.id AND p.method = @method
                              AND (NULLIF(@account_id, '') IS NULL OR p.account_id = CAST(NULLIF(@account_id, '') AS uuid))))
                      AND (NULLIF(@account_id, '') IS NULL OR @method <> '' OR EXISTS (SELECT 1 FROM sale_payment_allocations p
                            WHERE p.sale_document_id = sale.id AND p.account_id = CAST(NULLIF(@account_id, '') AS uuid)))
                      AND (@search = '' OR strpos(lower(sale.document_number::text), lower(@search)) > 0
                           OR (@include_customer AND EXISTS (SELECT 1 FROM customers c WHERE c.id = sale.customer_id
                                AND strpos(lower(c.name_ar), lower(@search)) > 0))
                           OR (@include_employee AND EXISTS (SELECT 1 FROM user_accounts u WHERE u.id = sale.actor_user_id
                                AND strpos(lower(u.display_name), lower(@search)) > 0))
                           OR EXISTS (SELECT 1 FROM sale_lines l WHERE l.sale_document_id = sale.id
                                AND strpos(lower(l.product_name_ar_snapshot), lower(@search)) > 0))
                ), filtered AS (
                    SELECT * FROM scoped WHERE @settlement = '' OR settlement_kind = @settlement
                )
                """;
            var orderBy = sort switch
            {
                "number" => descending ? "document_number DESC, id DESC" : "document_number ASC, id ASC",
                "total" => descending ? "total DESC, posted_at_utc DESC, document_number DESC, id DESC" : "total ASC, posted_at_utc ASC, document_number ASC, id ASC",
                "discount" => descending ? "discount_total DESC, posted_at_utc DESC, document_number DESC, id DESC" : "discount_total ASC, posted_at_utc ASC, document_number ASC, id ASC",
                "customer" => descending ? "customer_name DESC NULLS LAST, posted_at_utc DESC, document_number DESC" : "customer_name ASC NULLS LAST, posted_at_utc ASC, document_number ASC",
                "employee" => descending ? "employee_name DESC NULLS LAST, posted_at_utc DESC, document_number DESC" : "employee_name ASC NULLS LAST, posted_at_utc ASC, document_number ASC",
                _ => descending ? "posted_at_utc DESC, document_number DESC, id DESC" : "posted_at_utc ASC, document_number ASC, id ASC",
            };
            var rows = await db.Database.SqlQueryRaw<SalesDetailSqlRow>(scopedCte + $"""
                , named AS (
                    SELECT filtered.*, store.name_ar AS store_name,
                           CASE WHEN NOT @include_customer THEN NULL
                                WHEN filtered.customer_id IS NULL THEN 'بدون عميل مسجل'
                                ELSE coalesce(customer.name_ar, 'عميل غير مرتبط') END AS customer_name,
                           CASE WHEN NOT @include_employee THEN NULL
                                ELSE coalesce(actor.display_name, 'غير محدد') END AS employee_name
                    FROM filtered
                    JOIN store_locations store ON store.id = filtered.store_location_id
                    LEFT JOIN customers customer ON customer.id = filtered.customer_id
                    LEFT JOIN user_accounts actor ON actor.id = filtered.actor_user_id
                )
                SELECT id AS "Id", document_number AS "DocumentNumber", posted_at_utc AS "PostedAtUtc",
                       store_location_id AS "StoreId", store_name AS "StoreNameAr",
                       CASE WHEN @include_customer THEN customer_id END AS "CustomerId", customer_name AS "CustomerNameAr",
                       CASE WHEN @include_employee THEN actor_user_id END AS "EmployeeUserId", employee_name AS "EmployeeName",
                       line_count AS "LineCount", gross_product AS "GrossProductValue",
                       line_discount_total AS "LineDiscount", invoice_discount_amount AS "InvoiceDiscount",
                       discount_total AS "DiscountTotal", (total - additional_charge_total)::numeric AS "ProductNetValue",
                       additional_charge_total AS "ServiceIncome", total AS "InvoiceTotal",
                       settlement_kind AS "SettlementKind", settled_now AS "SettledNowAmount", credit AS "CreditAmount",
                       returns_against_invoice AS "ReturnsAgainstInvoice", return_documents AS "ReturnDocumentCount",
                       count(*) OVER()::int AS "TotalCount"
                FROM named ORDER BY {orderBy} OFFSET @skip LIMIT @take
                """, parameters.Concat([new NpgsqlParameter("skip", page.Skip), new NpgsqlParameter("take", page.PageSize)]).ToArray())
                .ToListAsync(cancellationToken);
            var totalsRow = await db.Database.SqlQueryRaw<SalesDetailTotalsSqlRow>(scopedCte + """
                SELECT count(*)::int AS "InvoiceCount", coalesce(sum(line_count), 0)::int AS "LineCount",
                       coalesce(sum(gross_product), 0)::numeric AS "GrossProductValue",
                       coalesce(sum(line_discount_total), 0)::numeric AS "LineDiscount",
                       coalesce(sum(invoice_discount_amount), 0)::numeric AS "InvoiceDiscount",
                       coalesce(sum(discount_total), 0)::numeric AS "DiscountTotal",
                       coalesce(sum(total - additional_charge_total), 0)::numeric AS "ProductNetValue",
                       coalesce(sum(additional_charge_total), 0)::numeric AS "ServiceIncome",
                       coalesce(sum(total), 0)::numeric AS "GrossInvoiceValue",
                       coalesce(sum(settled_now), 0)::numeric AS "SettledNowAmount",
                       coalesce(sum(credit), 0)::numeric AS "CreditAmount",
                       count(*) FILTER (WHERE settlement_kind = 'settled')::int AS "CashInvoiceCount",
                       count(*) FILTER (WHERE settlement_kind = 'credit')::int AS "CreditInvoiceCount",
                       count(*) FILTER (WHERE settlement_kind = 'mixed')::int AS "MixedInvoiceCount",
                       count(*) FILTER (WHERE settlement_kind = 'unknown')::int AS "UnknownSettlementCount",
                       coalesce(sum(returns_against_invoice), 0)::numeric AS "ReturnsAgainstFilteredInvoices",
                       coalesce(sum(return_documents), 0)::int AS "ReturnsAgainstFilteredInvoiceCount"
                FROM filtered
                """, parameters).SingleAsync(cancellationToken);
            var tz = calendar.PostgreSqlTimeZoneId;
            var byHour = await db.Database.SqlQueryRaw<SalesDetailBucketSqlRow>(scopedCte + $"""
                SELECT extract(hour FROM posted_at_utc AT TIME ZONE '{tz}')::int AS "Key",
                       count(*)::int AS "InvoiceCount", sum(total)::numeric AS "InvoiceTotal"
                FROM filtered GROUP BY 1 ORDER BY 1
                """, parameters).ToListAsync(cancellationToken);
            var byDow = await db.Database.SqlQueryRaw<SalesDetailBucketSqlRow>(scopedCte + $"""
                SELECT extract(isodow FROM posted_at_utc AT TIME ZONE '{tz}')::int AS "Key",
                       count(*)::int AS "InvoiceCount", sum(total)::numeric AS "InvoiceTotal"
                FROM filtered GROUP BY 1 ORDER BY 1
                """, parameters).ToListAsync(cancellationToken);

            // Period-basis returns (return-event date) reconcile to the R8 dashboard only
            // when every filter can be applied to returns the same way.
            decimal? periodReturns = null; int? periodReturnDocs = null; int? unresolved = null;
            string? netUnavailable = null;
            if (settlement.Length > 0 || method.Length > 0 || query.AccountId.HasValue || search.Length > 0)
            {
                netUnavailable = "صافي المبيعات بأساس مرتجعات الفترة غير متاح مع فلتر التسوية أو الدفع أو البحث، لأن المرتجع لا يحمل نفس الفلتر. شيل الفلتر ده عشان يظهر الرقم المطابق للوحة.";
            }
            else
            {
                var operating = await ReadOperatingActivityAsync(bounds.StartUtc, bounds.EndUtc, cancellationToken);
                if (!query.StoreId.HasValue && !query.CustomerId.HasValue && !query.EmployeeUserId.HasValue)
                {
                    periodReturns = operating.CommercialReturns;
                    unresolved = operating.UnresolvedReturnCount;
                    periodReturnDocs = await db.SaleReturns.AsNoTracking().CountAsync(x =>
                        x.Status == SaleReturnStatus.Posted && x.CreatedAtUtc >= bounds.StartUtc && x.CreatedAtUtc < bounds.EndUtc,
                        cancellationToken);
                }
                else
                {
                    var ret = await ReadPeriodReturnsFilteredAsync(bounds.StartUtc, bounds.EndUtc,
                        query.StoreId, query.CustomerId, query.EmployeeUserId, cancellationToken);
                    periodReturns = ret.Value; periodReturnDocs = ret.Documents; unresolved = ret.Unresolved;
                }
                if (unresolved > 0)
                    netUnavailable = "في مرتجعات في الفترة بدون ربط بسطر البيع الأصلي، فقيمتها التجارية غير محسومة وصافي المبيعات غير متاح بدل رقم ناقص.";
            }
            var paymentsBySale = new Dictionary<Guid, List<SalesDetailPayment>>();
            if (query.IncludePayments && rows.Count > 0)
            {
                var ids = rows.Select(x => x.Id).ToArray();
                var allocations = await db.SalePaymentAllocations.AsNoTracking()
                    .Where(x => ids.Contains(x.SaleDocumentId))
                    .OrderBy(x => x.SaleDocumentId).ThenBy(x => x.AllocationIndex)
                    .Select(x => new
                    {
                        x.SaleDocumentId, x.Method, x.AccountId, x.Amount, x.CustomerFeeAmount, x.PharmacyFeeAmount,
                        AccountName = x.AccountId.HasValue
                            ? db.FinancialAccounts.Where(a => a.Id == x.AccountId.Value).Select(a => a.Name).FirstOrDefault()
                            : null,
                    }).ToListAsync(cancellationToken);
                foreach (var allocation in allocations)
                {
                    if (!paymentsBySale.TryGetValue(allocation.SaleDocumentId, out var list))
                        paymentsBySale[allocation.SaleDocumentId] = list = [];
                    list.Add(new(allocation.Method, allocation.AccountId, allocation.AccountName,
                        allocation.Amount, allocation.CustomerFeeAmount, allocation.PharmacyFeeAmount));
                }
            }
            var items = rows.Select(row => new SalesDetailRow(row.Id, row.DocumentNumber, row.PostedAtUtc,
                row.StoreId, row.StoreNameAr, row.CustomerId, row.CustomerNameAr, row.EmployeeUserId, row.EmployeeName,
                row.LineCount, row.GrossProductValue, row.LineDiscount, row.InvoiceDiscount, row.DiscountTotal,
                row.ProductNetValue, row.ServiceIncome, row.InvoiceTotal, row.SettlementKind,
                row.SettledNowAmount, row.CreditAmount, row.ReturnsAgainstInvoice, row.ReturnDocumentCount,
                row.InvoiceTotal - row.ReturnsAgainstInvoice,
                query.IncludePayments ? paymentsBySale.GetValueOrDefault(row.Id) ?? [] : null)).ToArray();
            var totals = new SalesDetailTotals(totalsRow.InvoiceCount, totalsRow.LineCount, totalsRow.GrossProductValue,
                totalsRow.LineDiscount, totalsRow.InvoiceDiscount, totalsRow.DiscountTotal, totalsRow.ProductNetValue,
                totalsRow.ServiceIncome, totalsRow.GrossInvoiceValue, totalsRow.SettledNowAmount, totalsRow.CreditAmount,
                totalsRow.CashInvoiceCount, totalsRow.CreditInvoiceCount, totalsRow.MixedInvoiceCount,
                totalsRow.UnknownSettlementCount, totalsRow.ReturnsAgainstFilteredInvoices,
                totalsRow.ReturnsAgainstFilteredInvoiceCount, periodReturns, periodReturnDocs, unresolved,
                periodReturns.HasValue && unresolved == 0 ? totalsRow.GrossInvoiceValue - periodReturns.Value : null,
                netUnavailable);
            var totalCount = rows.FirstOrDefault()?.TotalCount ?? totalsRow.InvoiceCount;
            await CommitSnapshotAsync(snapshot, cancellationToken);
            return new(items, page.Page, page.PageSize, totalCount, totals,
                byHour.Select(x => new SalesDetailBucket(x.Key, x.InvoiceCount, x.InvoiceTotal)).ToArray(),
                byDow.Select(x => new SalesDetailBucket(x.Key, x.InvoiceCount, x.InvoiceTotal)).ToArray());
        }
        catch
        {
            snapshot?.Dispose();
            throw;
        }
    }

    private async Task<(decimal Value, int Documents, int Unresolved)> ReadPeriodReturnsFilteredAsync(
        DateTimeOffset fromUtc, DateTimeOffset untilUtc, Guid? storeId, Guid? customerId, Guid? employeeId,
        CancellationToken ct)
    {
        var sql = "WITH " + CommercialReturnCte + """
            SELECT coalesce(sum(value.commercial_value), 0)::numeric AS "Value",
                   (SELECT count(*)::int FROM sale_returns rd WHERE rd.status = 'Posted'
                     AND rd.created_at_utc >= @from_utc AND rd.created_at_utc < @until_utc
                     AND (NULLIF(@store_id, '') IS NULL OR rd.store_location_id = CAST(NULLIF(@store_id, '') AS uuid))
                     AND (NULLIF(@customer_id, '') IS NULL OR rd.customer_id = CAST(NULLIF(@customer_id, '') AS uuid))
                     AND (NULLIF(@employee_id, '') IS NULL OR rd.actor_user_id = CAST(NULLIF(@employee_id, '') AS uuid))) AS "Documents",
                   (SELECT count(*)::int FROM sale_return_lines rl
                     JOIN sale_returns rd ON rd.id = rl.sale_return_id AND rd.status = 'Posted'
                     WHERE rd.created_at_utc >= @from_utc AND rd.created_at_utc < @until_utc
                       AND (NULLIF(@store_id, '') IS NULL OR rd.store_location_id = CAST(NULLIF(@store_id, '') AS uuid))
                       AND (NULLIF(@customer_id, '') IS NULL OR rd.customer_id = CAST(NULLIF(@customer_id, '') AS uuid))
                       AND (NULLIF(@employee_id, '') IS NULL OR rd.actor_user_id = CAST(NULLIF(@employee_id, '') AS uuid))
                       AND NOT EXISTS (SELECT 1 FROM sale_lines sl WHERE sl.id = rl.original_sale_line_id)) AS "Unresolved"
            FROM commercial_values value
            JOIN sale_returns rd ON rd.id = value.return_id
            WHERE value.created_at_utc >= @from_utc AND value.created_at_utc < @until_utc
              AND (NULLIF(@store_id, '') IS NULL OR rd.store_location_id = CAST(NULLIF(@store_id, '') AS uuid))
              AND (NULLIF(@customer_id, '') IS NULL OR rd.customer_id = CAST(NULLIF(@customer_id, '') AS uuid))
              AND (NULLIF(@employee_id, '') IS NULL OR rd.actor_user_id = CAST(NULLIF(@employee_id, '') AS uuid))
            """;
        var row = await db.Database.SqlQueryRaw<PeriodReturnsSqlRow>(sql,
            new NpgsqlParameter("from_utc", fromUtc), new NpgsqlParameter("until_utc", untilUtc),
            new NpgsqlParameter("store_id", storeId?.ToString("D") ?? string.Empty),
            new NpgsqlParameter("customer_id", customerId?.ToString("D") ?? string.Empty),
            new NpgsqlParameter("employee_id", employeeId?.ToString("D") ?? string.Empty)).SingleAsync(ct);
        return (row.Value, row.Documents, row.Unresolved);
    }

    private sealed class PeriodReturnsSqlRow
    {
        public decimal Value { get; set; } public int Documents { get; set; } public int Unresolved { get; set; }
    }
}
