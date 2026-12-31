// SQL fragments below are compile-time constants or allowlisted sort/group expressions;
// every user value travels as an NpgsqlParameter.
#pragma warning disable EF1003
using Microsoft.EntityFrameworkCore;
using Npgsql;
using PharmaCore.Api.Common.Exceptions;
using PharmaCore.Api.Common.Pagination;
using PharmaCore.Api.Modules.Sales.Interfaces;

namespace PharmaCore.Api.Modules.Sales.Services;

/// <summary>R9 returns: commercial value, refund cash, customer credit and cost
/// reversal are four distinct measurements and are never substituted.</summary>
public sealed partial class SalesReportingReader
{
    private sealed class ReturnLineSqlRow
    {
        public Guid ReturnId { get; set; } public Guid LineId { get; set; }
        public Guid? OriginalSaleLineId { get; set; } public Guid? ProductId { get; set; }
        public string? ProductNameAr { get; set; } public Guid? UnitId { get; set; }
        public string? UnitNameAr { get; set; } public string QuantityText { get; set; } = "";
        public string Disposition { get; set; } = ""; public decimal? CommercialValue { get; set; }
        public string? RefundAmountText { get; set; } public bool NoRefund { get; set; }
        public decimal? CostReversal { get; set; } public string CostStatus { get; set; } = "";
    }

    private sealed class ReturnDocSqlRow
    {
        public Guid Id { get; set; } public long DocumentNumber { get; set; }
        public DateTimeOffset CreatedAtUtc { get; set; } public Guid? OriginalSaleId { get; set; }
        public long? OriginalInvoiceNumber { get; set; } public Guid? StoreId { get; set; }
        public string? StoreNameAr { get; set; } public Guid? CustomerId { get; set; }
        public string? CustomerNameAr { get; set; } public Guid? EmployeeUserId { get; set; }
        public string? EmployeeName { get; set; } public string Reason { get; set; } = "";
        public string? RefundMethod { get; set; } public decimal TotalRefundAmount { get; set; }
        public int TotalCount { get; set; }
    }

    private sealed class ReturnsTotalsSqlRow
    {
        public int ReturnCount { get; set; } public int LineCount { get; set; }
        public int WithInvoiceCount { get; set; } public int WithoutInvoiceCount { get; set; }
        public decimal CommercialValue { get; set; } public int UnknownCommercialLineCount { get; set; }
        public decimal RefundAmount { get; set; } public decimal CashRefundAmount { get; set; }
        public decimal CustomerCreditAmount { get; set; } public int NoRefundCount { get; set; }
        public decimal CostReversal { get; set; } public int UnknownCostLineCount { get; set; }
        public int AvailableLineCount { get; set; } public int QuarantineLineCount { get; set; }
        public int RejectedLineCount { get; set; }
    }

    // Line grain with commercial value and cost reversal. Cost reversal comes from
    // SaleReturnRestore cost movements on every stock movement of the return line
    // (source_line_id), not only the first slice linked on the line. Rejected stock
    // restores nothing: known zero. Anything else without verified restore evidence
    // is unknown, never zero.
    private const string ReturnLinesCte = """
        return_lines AS (
            SELECT rl.id AS line_id, rl.sale_return_id AS return_id, rl.original_sale_line_id,
                   coalesce(rl.catalog_product_id, original.catalog_product_id) AS product_id,
                   coalesce(original.product_name_ar_snapshot, product.name_ar) AS product_name,
                   coalesce(rl.unit_definition_id, original.unit_definition_id) AS unit_id,
                   coalesce(original.unit_name_ar_snapshot, unit.name_ar) AS unit_name,
                   rl.quantity_text, rl.disposition::text AS disposition,
                   rl.refund_amount_text, rl.no_refund,
                   value.commercial_value,
                   CASE WHEN rl.disposition::text = 'Rejected' THEN 0::numeric
                        WHEN cost.restore_count > 0 AND cost.unknown_count = 0 THEN cost.known_amount
                        ELSE NULL END AS cost_reversal,
                   CASE WHEN rl.disposition::text = 'Rejected' THEN 'RejectedNoRestore'
                        WHEN cost.restore_count > 0 AND cost.unknown_count = 0 THEN 'Verified'
                        WHEN cost.restore_count > 0 THEN 'Partial'
                        ELSE 'Unknown' END AS cost_status
            FROM sale_return_lines rl
            LEFT JOIN sale_lines original ON original.id = rl.original_sale_line_id
            LEFT JOIN catalog_products product ON product.id = rl.catalog_product_id
            LEFT JOIN unit_definitions unit ON unit.id = rl.unit_definition_id
            LEFT JOIN commercial_values value ON value.return_line_id = rl.id
            LEFT JOIN LATERAL (
                SELECT count(*)::int AS restore_count,
                       count(*) FILTER (WHERE cm.amount IS NULL OR cm.status NOT IN ('Verified', 'VerifiedZero'))::int AS unknown_count,
                       coalesce(sum(cm.amount) FILTER (WHERE cm.amount IS NOT NULL AND cm.status IN ('Verified', 'VerifiedZero')), 0)::numeric AS known_amount
                FROM inventory_cost_movements cm
                JOIN stock_movements sm ON sm.id = cm.stock_movement_id
                WHERE cm.kind = 'SaleReturnRestore'
                  AND (sm.source_line_id = rl.id::text OR sm.id = rl.inventory_movement_id)
            ) cost ON true
        )
        """;

    public async Task<SalesReturnsReadResult> ReadSalesReturnsAsync(SalesReturnsReadQuery query, CancellationToken cancellationToken = default)
    {
        var bounds = ResolveBounds(query.From, query.To);
        var page = PageRequest.ForReportExport(query.Page, query.PageSize);
        var (sort, descending) = R9Sort(query.SortBy, query.SortDirection, "createdatutc",
            ["createdatutc", "number", "refund", "commercial", "customer", "employee"]);
        var disposition = (query.Disposition ?? string.Empty).Trim();
        if (disposition.Length > 0 && disposition is not ("Available" or "Quarantine" or "Rejected"))
            throw new ApplicationValidationException(new Dictionary<string, string[]> { ["disposition"] = ["اختار حالة مخزون المرتجع."] });
        var search = NormalizeSearch(query.Search) ?? string.Empty;
        var refundMethod = (query.RefundMethod ?? string.Empty).Trim();
        var snapshot = await R9SnapshotAsync(cancellationToken);
        try
        {
            var parameters = new[]
            {
                new NpgsqlParameter("from_utc", bounds.StartUtc), new NpgsqlParameter("until_utc", bounds.EndUtc),
                new NpgsqlParameter("store_id", query.StoreId?.ToString("D") ?? string.Empty),
                new NpgsqlParameter("customer_id", query.CustomerId?.ToString("D") ?? string.Empty),
                new NpgsqlParameter("employee_id", query.EmployeeUserId?.ToString("D") ?? string.Empty),
                new NpgsqlParameter("product_id", query.ProductId?.ToString("D") ?? string.Empty),
                new NpgsqlParameter("disposition", disposition),
                new NpgsqlParameter("refund_method", refundMethod),
                new NpgsqlParameter("has_invoice", query.HasInvoice.HasValue ? query.HasInvoice.Value.ToString() : string.Empty),
                new NpgsqlParameter("search", search),
                new NpgsqlParameter("include_customer", query.IncludeCustomerIdentity),
                new NpgsqlParameter("include_employee", query.IncludeEmployeeIdentity),
            };
            var scopedCte = "WITH " + CommercialReturnCte + ", " + ReturnLinesCte + """
                , scoped AS (
                    SELECT rd.id, rd.document_number, rd.created_at_utc, rd.original_sale_id,
                           rd.store_location_id, rd.customer_id, rd.actor_user_id, rd.reason,
                           rd.refund_method, rd.total_refund_amount
                    FROM sale_returns rd
                    WHERE rd.status = 'Posted' AND rd.created_at_utc >= @from_utc AND rd.created_at_utc < @until_utc
                      AND (NULLIF(@store_id, '') IS NULL OR rd.store_location_id = CAST(NULLIF(@store_id, '') AS uuid))
                      AND (NULLIF(@customer_id, '') IS NULL OR rd.customer_id = CAST(NULLIF(@customer_id, '') AS uuid))
                      AND (NULLIF(@employee_id, '') IS NULL OR rd.actor_user_id = CAST(NULLIF(@employee_id, '') AS uuid))
                      AND (@refund_method = '' OR rd.refund_method = @refund_method)
                      AND (@has_invoice = '' OR (@has_invoice = 'True' AND rd.original_sale_id IS NOT NULL)
                           OR (@has_invoice = 'False' AND rd.original_sale_id IS NULL))
                      AND (NULLIF(@product_id, '') IS NULL OR EXISTS (SELECT 1 FROM return_lines rl
                            WHERE rl.return_id = rd.id AND rl.product_id = CAST(NULLIF(@product_id, '') AS uuid)))
                      AND (@disposition = '' OR EXISTS (SELECT 1 FROM return_lines rl
                            WHERE rl.return_id = rd.id AND rl.disposition = @disposition))
                      AND (@search = '' OR strpos(lower(rd.document_number::text), lower(@search)) > 0
                           OR strpos(lower(rd.reason), lower(@search)) > 0
                           OR (@include_customer AND EXISTS (SELECT 1 FROM customers c WHERE c.id = rd.customer_id
                                AND strpos(lower(c.name_ar), lower(@search)) > 0))
                           OR (@include_employee AND EXISTS (SELECT 1 FROM user_accounts u WHERE u.id = rd.actor_user_id
                                AND strpos(lower(u.display_name), lower(@search)) > 0))
                           OR EXISTS (SELECT 1 FROM return_lines rl WHERE rl.return_id = rd.id
                                AND strpos(lower(coalesce(rl.product_name, '')), lower(@search)) > 0))
                ), doc_values AS (
                    SELECT scoped.id,
                           sum(rl.commercial_value)::numeric AS commercial_value,
                           count(*) FILTER (WHERE rl.commercial_value IS NULL)::int AS unknown_commercial
                    FROM scoped LEFT JOIN return_lines rl ON rl.return_id = scoped.id
                    GROUP BY scoped.id
                )
                """;
            var orderBy = sort switch
            {
                "number" => descending ? "document_number DESC, id DESC" : "document_number ASC, id ASC",
                "refund" => descending ? "total_refund_amount DESC, created_at_utc DESC, document_number DESC" : "total_refund_amount ASC, created_at_utc ASC, document_number ASC",
                "commercial" => descending ? "commercial_value DESC NULLS LAST, created_at_utc DESC, document_number DESC" : "commercial_value ASC NULLS LAST, created_at_utc ASC, document_number ASC",
                "customer" => descending ? "customer_name DESC NULLS LAST, created_at_utc DESC, document_number DESC" : "customer_name ASC NULLS LAST, created_at_utc ASC, document_number ASC",
                "employee" => descending ? "employee_name DESC NULLS LAST, created_at_utc DESC, document_number DESC" : "employee_name ASC NULLS LAST, created_at_utc ASC, document_number ASC",
                _ => descending ? "created_at_utc DESC, document_number DESC, id DESC" : "created_at_utc ASC, document_number ASC, id ASC",
            };
            var docs = await db.Database.SqlQueryRaw<ReturnDocSqlRow>(scopedCte + $"""
                , named AS (
                    SELECT scoped.*, values.commercial_value,
                           original_sale.document_number AS original_invoice_number,
                           store.name_ar AS store_name,
                           CASE WHEN NOT @include_customer THEN NULL
                                WHEN scoped.customer_id IS NULL THEN 'بدون عميل مسجل'
                                ELSE coalesce(customer.name_ar, 'عميل غير مرتبط') END AS customer_name,
                           CASE WHEN NOT @include_employee THEN NULL
                                ELSE coalesce(actor.display_name, 'غير محدد') END AS employee_name
                    FROM scoped
                    JOIN doc_values values ON values.id = scoped.id
                    LEFT JOIN sale_documents original_sale ON original_sale.id = scoped.original_sale_id
                    LEFT JOIN store_locations store ON store.id = scoped.store_location_id
                    LEFT JOIN customers customer ON customer.id = scoped.customer_id
                    LEFT JOIN user_accounts actor ON actor.id = scoped.actor_user_id
                )
                SELECT id AS "Id", document_number AS "DocumentNumber", created_at_utc AS "CreatedAtUtc",
                       original_sale_id AS "OriginalSaleId", original_invoice_number AS "OriginalInvoiceNumber",
                       store_location_id AS "StoreId", store_name AS "StoreNameAr",
                       CASE WHEN @include_customer THEN customer_id END AS "CustomerId", customer_name AS "CustomerNameAr",
                       CASE WHEN @include_employee THEN actor_user_id END AS "EmployeeUserId", employee_name AS "EmployeeName",
                       reason AS "Reason", refund_method AS "RefundMethod", total_refund_amount AS "TotalRefundAmount",
                       count(*) OVER()::int AS "TotalCount"
                FROM named ORDER BY {orderBy} OFFSET @skip LIMIT @take
                """, parameters.Concat([new NpgsqlParameter("skip", page.Skip), new NpgsqlParameter("take", page.PageSize)]).ToArray())
                .ToListAsync(cancellationToken);
            var totalsRow = await db.Database.SqlQueryRaw<ReturnsTotalsSqlRow>(scopedCte + """
                SELECT count(DISTINCT scoped.id)::int AS "ReturnCount",
                       count(rl.line_id)::int AS "LineCount",
                       count(DISTINCT scoped.id) FILTER (WHERE scoped.original_sale_id IS NOT NULL)::int AS "WithInvoiceCount",
                       count(DISTINCT scoped.id) FILTER (WHERE scoped.original_sale_id IS NULL)::int AS "WithoutInvoiceCount",
                       coalesce(sum(rl.commercial_value), 0)::numeric AS "CommercialValue",
                       count(*) FILTER (WHERE rl.line_id IS NOT NULL AND rl.commercial_value IS NULL)::int AS "UnknownCommercialLineCount",
                       coalesce((SELECT sum(total_refund_amount) FROM scoped), 0)::numeric AS "RefundAmount",
                       coalesce((SELECT sum(total_refund_amount) FROM scoped
                           WHERE refund_method IS NOT NULL AND refund_method NOT IN ('Credit', 'CustomerCredit')), 0)::numeric AS "CashRefundAmount",
                       coalesce((SELECT sum(total_refund_amount) FROM scoped
                           WHERE refund_method IN ('Credit', 'CustomerCredit')), 0)::numeric AS "CustomerCreditAmount",
                       (SELECT count(*)::int FROM scoped WHERE total_refund_amount = 0) AS "NoRefundCount",
                       coalesce(sum(rl.cost_reversal), 0)::numeric AS "CostReversal",
                       count(*) FILTER (WHERE rl.line_id IS NOT NULL AND rl.cost_reversal IS NULL)::int AS "UnknownCostLineCount",
                       count(*) FILTER (WHERE rl.disposition = 'Available')::int AS "AvailableLineCount",
                       count(*) FILTER (WHERE rl.disposition = 'Quarantine')::int AS "QuarantineLineCount",
                       count(*) FILTER (WHERE rl.disposition = 'Rejected')::int AS "RejectedLineCount"
                FROM scoped LEFT JOIN return_lines rl ON rl.return_id = scoped.id
                """, parameters).SingleAsync(cancellationToken);

            var linesByReturn = new Dictionary<Guid, List<SalesReturnLineRow>>();
            if (docs.Count > 0)
            {
                var ids = docs.Select(x => x.Id).ToArray();
                var lineRows = await db.Database.SqlQueryRaw<ReturnLineSqlRow>(
                    "WITH " + CommercialReturnCte + ", " + ReturnLinesCte + """
                    SELECT return_id AS "ReturnId", line_id AS "LineId",
                           original_sale_line_id AS "OriginalSaleLineId", product_id AS "ProductId",
                           product_name AS "ProductNameAr", unit_id AS "UnitId", unit_name AS "UnitNameAr",
                           quantity_text AS "QuantityText", disposition AS "Disposition",
                           commercial_value AS "CommercialValue", refund_amount_text AS "RefundAmountText",
                           no_refund AS "NoRefund", cost_reversal AS "CostReversal", cost_status AS "CostStatus"
                    FROM return_lines WHERE return_id = ANY(@ids) ORDER BY return_id, line_id
                    """, new NpgsqlParameter("ids", ids)).ToListAsync(cancellationToken);
                foreach (var line in lineRows)
                {
                    if (!linesByReturn.TryGetValue(line.ReturnId, out var list))
                        linesByReturn[line.ReturnId] = list = [];
                    list.Add(new(line.LineId, line.OriginalSaleLineId, line.ProductId, line.ProductNameAr,
                        line.UnitId, line.UnitNameAr, line.QuantityText, line.Disposition, line.CommercialValue,
                        query.IncludeFinancial && !line.NoRefund && line.RefundAmountText is not null
                            && decimal.TryParse(line.RefundAmountText, System.Globalization.NumberStyles.AllowDecimalPoint,
                                System.Globalization.CultureInfo.InvariantCulture, out var refund) ? refund : null,
                        line.NoRefund,
                        query.IncludeCost ? line.CostReversal : null,
                        query.IncludeCost ? line.CostStatus : "Hidden"));
                }
            }
            var items = docs.Select(doc =>
            {
                var lines = linesByReturn.GetValueOrDefault(doc.Id) ?? [];
                var unknownCommercial = lines.Count(x => x.CommercialValue is null);
                var unknownCost = lines.Count(x => x.CostReversal is null);
                var isCredit = doc.RefundMethod is "Credit" or "CustomerCredit";
                return new SalesReturnRow(doc.Id, doc.DocumentNumber, doc.CreatedAtUtc, doc.OriginalSaleId,
                    doc.OriginalInvoiceNumber, doc.StoreId, doc.StoreNameAr, doc.CustomerId, doc.CustomerNameAr,
                    doc.EmployeeUserId, doc.EmployeeName, doc.Reason,
                    query.IncludeFinancial ? doc.RefundMethod : null,
                    doc.TotalRefundAmount == 0 ? "none" : isCredit ? "customerCredit" : "cashRefund",
                    query.IncludeFinancial ? doc.TotalRefundAmount : null,
                    query.IncludeFinancial && isCredit ? doc.TotalRefundAmount : query.IncludeFinancial ? 0m : null,
                    query.IncludeFinancial && !isCredit ? doc.TotalRefundAmount : query.IncludeFinancial ? 0m : null,
                    unknownCommercial == 0 ? lines.Sum(x => x.CommercialValue ?? 0m) : null,
                    unknownCommercial,
                    query.IncludeCost && unknownCost == 0 ? lines.Sum(x => x.CostReversal ?? 0m) : null,
                    query.IncludeCost ? unknownCost : 0,
                    lines);
            }).ToArray();
            var totals = new SalesReturnsTotals(totalsRow.ReturnCount, totalsRow.LineCount,
                totalsRow.WithInvoiceCount, totalsRow.WithoutInvoiceCount,
                totalsRow.CommercialValue,
                totalsRow.UnknownCommercialLineCount,
                query.IncludeFinancial ? totalsRow.RefundAmount : null,
                query.IncludeFinancial ? totalsRow.CashRefundAmount : null,
                query.IncludeFinancial ? totalsRow.CustomerCreditAmount : null,
                totalsRow.NoRefundCount,
                query.IncludeCost ? totalsRow.CostReversal : null,
                query.IncludeCost ? totalsRow.UnknownCostLineCount : 0,
                totalsRow.AvailableLineCount, totalsRow.QuarantineLineCount, totalsRow.RejectedLineCount);
            await CommitSnapshotAsync(snapshot, cancellationToken);
            return new(items, page.Page, page.PageSize, docs.FirstOrDefault()?.TotalCount ?? totalsRow.ReturnCount, totals);
        }
        catch
        {
            snapshot?.Dispose();
            throw;
        }
    }
}
