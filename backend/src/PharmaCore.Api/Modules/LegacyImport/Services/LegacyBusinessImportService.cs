using System.Data;
using System.Globalization;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using PharmaCore.Api.Common.Auditing;
using PharmaCore.Api.Common.Exceptions;
using PharmaCore.Api.Infrastructure.Database;
using PharmaCore.Api.Modules.Customers.DTOs;
using PharmaCore.Api.Modules.Customers.Interfaces;
using PharmaCore.Api.Modules.Identity.Interfaces;
using PharmaCore.Api.Modules.LegacyImport.DTOs;
using PharmaCore.Api.Modules.LegacyImport.Entities;
using PharmaCore.Api.Modules.LegacyImport.Interfaces;
using PharmaCore.Api.Modules.SuppliersPurchases.DTOs;
using PharmaCore.Api.Modules.SuppliersPurchases.Interfaces;
using PharmaCore.Api.Modules.Sales.DTOs;
using PharmaCore.Api.Modules.Sales.Interfaces;
using PharmaCore.Api.Modules.CashFinancial.Interfaces;

namespace PharmaCore.Api.Modules.LegacyImport.Services;

public sealed class LegacyBusinessImportService(
    PharmaCoreDbContext db,
    ILegacyCustomerImporter customerImporter,
    ILegacySupplierImporter supplierImporter,
    ICurrentUserContext user,
    IAuditService audit,
    ILegacyPurchaseImporter purchaseImporter,
    ILegacySalesArchive salesArchive,
    ILegacyFinancialArchive financialArchive) : ILegacyBusinessImportService
{
    public Task<LegacyBusinessImportResponse> PreviewAsync(Guid runId, CancellationToken cancellationToken = default)
    {
        Require("legacy.staging.view");
        return BuildAsync(runId, false, cancellationToken);
    }

    public Task<LegacyBusinessImportResponse> ImportAsync(Guid runId, CancellationToken cancellationToken = default)
    {
        Require("legacy.import.initiate");
        return BuildAsync(runId, true, cancellationToken);
    }

    private async Task<LegacyBusinessImportResponse> BuildAsync(Guid runId, bool apply, CancellationToken cancellationToken)
    {
        var initial = await db.LegacyImportSourceSnapshots.AsNoTracking().Include(item => item.Run).SingleOrDefaultAsync(item => item.RunId == runId, cancellationToken)
            ?? throw new ApplicationNotFoundException("عملية فحص النسخة غير موجودة.");
        await using var transaction = apply ? await db.Database.BeginTransactionAsync(IsolationLevel.ReadCommitted, cancellationToken) : null;
        if (apply) await db.Database.ExecuteSqlInterpolatedAsync($"SELECT pg_advisory_xact_lock(hashtextextended({initial.SourceLineageId}, 0));", cancellationToken);
        var snapshot = apply
            ? await db.LegacyImportSourceSnapshots.Include(item => item.Run).SingleAsync(item => item.RunId == runId, cancellationToken)
            : initial;
        if (snapshot.Run.Status != LegacyImportRunStatus.Completed || !snapshot.IsReadOnlyVerified)
            throw new ApplicationConflictException("لا يمكن ترحيل بيانات من فحص غير مكتمل أو نسخة لم يثبت أنها للقراءة فقط.");
        if (apply && !snapshot.IsCurrentBaseline)
            throw new ApplicationConflictException("النسخة أقدم من أحدث baseline؛ افحص النسخة الحالية قبل ترحيل العملاء والموردين.");

        var rows = await db.LegacyBusinessObservations.AsNoTracking().Where(item => item.SourceSnapshotId == snapshot.Id).ToListAsync(cancellationToken);
        var customers = rows.Where(item => item.SourceTable == "Customer").Select(item => ToCustomer(snapshot.SourceLineageId, item)).ToList();
        var suppliers = rows.Where(item => item.SourceTable == "Vendor").Select(item => ToSupplier(snapshot.SourceLineageId, item)).ToList();
        var productSourceIds = rows.Where(item => item.SourceTable == "Product_Vendor").Select(item => Read(item.RawDataJson, "product_id")).Where(item => item is not null).Distinct(StringComparer.Ordinal).ToArray();
        var productMappings = productSourceIds.Length == 0 ? new Dictionary<string, Guid>(StringComparer.Ordinal) : await db.LegacyProductMappings.AsNoTracking()
            .Where(item => item.SourceLineageId == snapshot.SourceLineageId && item.SourceTable == "Products" && item.TargetProductId.HasValue && productSourceIds.Contains(item.SourceRecordId))
            .ToDictionaryAsync(item => item.SourceRecordId, item => item.TargetProductId!.Value, StringComparer.Ordinal, cancellationToken);
        var productSuppliers = rows.Where(item => item.SourceTable == "Product_Vendor")
            .Select(item => ToProductSupplier(snapshot.SourceLineageId, item, productMappings)).ToList();

        var customerResult = await customerImporter.ImportAsync(customers, apply, cancellationToken);
        var supplierResult = await supplierImporter.ImportAsync(suppliers, productSuppliers, apply, cancellationToken);
        var purchaseResult = await purchaseImporter.ImportAsync(snapshot.SourceLineageId, rows, apply, cancellationToken);
        var salesResult = await salesArchive.ImportAsync(snapshot.SourceLineageId, rows, apply, cancellationToken);
        var financialResult = await financialArchive.ImportAsync(snapshot.SourceLineageId, rows, apply, cancellationToken);
        var exceptions = customerResult.Exceptions.Select(item => new LegacyBusinessImportException("Customer", item.SourceRecordId, item.Reason))
            .Concat(supplierResult.Exceptions.Select(item => new LegacyBusinessImportException(item.SourceTable, item.SourceRecordId, item.Reason)))
            .Concat(salesResult.ExceptionDetails.Select(item => new LegacyBusinessImportException(item.SourceTable, item.SourceRecordId, item.Reason)))
            .Concat(financialResult.Exceptions.Select(reason => new LegacyBusinessImportException("Gedo_Financial", "reconciliation", reason)))
            .OrderBy(item => item.SourceTable, StringComparer.Ordinal).ThenBy(item => item.SourceRecordId, StringComparer.Ordinal).ToList();
        var companyCount = rows.Count(item => item.SourceTable == "Companys");
        var financialCount = rows.Count(item => item.SourceTable is "Gedo_customers" or "Gedo_Vendors" or "Gedo_Financial" or "Account_Tree" or "Cash_depots" or "Co_bank" or "Tuning_accounts_reason");
        if (apply)
        {
            audit.Record(new AuditEventData("LEGACY_PURCHASE_EVIDENCE_IMPORTED", "legacy-import", "business_import", "SUCCESS", ResourceType: "legacy_import_run", ResourceId: runId.ToString(), Reason: "Imported historical purchase evidence without posting stock or financial effects", After: AuditEvidence.Fields(("purchaseDocuments", purchaseResult.PurchaseDocuments), ("returnDocuments", purchaseResult.ReturnDocuments), ("lines", purchaseResult.LinesImported), ("exceptions", purchaseResult.Exceptions))));
            audit.Record(new AuditEventData("LEGACY_SALES_EVIDENCE_IMPORTED", "legacy-import", "business_import", "SUCCESS", ResourceType: "legacy_import_run", ResourceId: runId.ToString(), Reason: "Imported historical sale and return evidence without stock or financial postings", After: AuditEvidence.Fields(("saleDocuments", salesResult.SaleDocuments), ("returnDocuments", salesResult.ReturnDocuments), ("lines", salesResult.LinesImported), ("exceptions", salesResult.Exceptions))));
            audit.Record(new AuditEventData("LEGACY_CUSTOMERS_SUPPLIERS_IMPORTED", "legacy-import", "business_import", "SUCCESS", ResourceType: "legacy_import_run", ResourceId: runId.ToString(), Reason: "Imported source identities without posting legacy balances or effects", After: AuditEvidence.Fields(("customerRows", customers.Count), ("supplierRows", suppliers.Count), ("productSupplierRows", productSuppliers.Count), ("companyReferences", companyCount), ("financialEvidenceRows", financialCount), ("exceptions", exceptions.Count))));
            await db.SaveChangesAsync(cancellationToken);
            await transaction!.CommitAsync(cancellationToken);
        }
        return new(runId, apply, companyCount, financialCount, customerResult, supplierResult, exceptions.Count, exceptions, purchaseResult, salesResult, financialResult);
    }

    private static LegacyCustomerImportRow ToCustomer(string lineage, LegacyBusinessObservation row) => new(
        lineage, row.SourceRecordId, row.RowFingerprint, Read(row.RawDataJson, "customer_code"), Read(row.RawDataJson, "customer_name_ar"),
        Read(row.RawDataJson, "customer_name_en"), Read(row.RawDataJson, "mobile"), Read(row.RawDataJson, "tel"), Read(row.RawDataJson, "address"),
        Read(row.RawDataJson, "active"), Read(row.RawDataJson, "deleted"), ParseInt(Read(row.RawDataJson, "legacy_sales_header_count")));

    private static LegacySupplierImportRow ToSupplier(string lineage, LegacyBusinessObservation row) => new(
        lineage, row.SourceRecordId, row.RowFingerprint, Read(row.RawDataJson, "vendor_code"), Read(row.RawDataJson, "vendor_name_ar"),
        Read(row.RawDataJson, "vendor_name_en"), Read(row.RawDataJson, "mobile"), Read(row.RawDataJson, "tel"), Read(row.RawDataJson, "address"),
        Read(row.RawDataJson, "company_code"), Read(row.RawDataJson, "active"), Read(row.RawDataJson, "deleted"), ParseInt(Read(row.RawDataJson, "legacy_purchase_header_count")));

    private static LegacySupplierProductImportRow ToProductSupplier(string lineage, LegacyBusinessObservation row, IReadOnlyDictionary<string, Guid> products)
    {
        var raw = row.RawDataJson;
        var productId = Read(raw, "product_id");
        return new LegacySupplierProductImportRow(lineage, row.SourceRecordId, row.RowFingerprint, Read(raw, "vendor_id") ?? string.Empty,
            productId is not null && products.TryGetValue(productId, out var targetProductId) ? targetProductId : null,
            Read(raw, "PV_code"), Read(raw, "buy_price"), Read(raw, "tax_price"), Read(raw, "sell_price"),
            Read(raw, "product_disc1"), Read(raw, "product_disc2"), Read(raw, "product_disc3"));
    }

    private static string? Read(string json, string propertyName)
    {
        try
        {
            using var document = JsonDocument.Parse(json);
            foreach (var property in document.RootElement.EnumerateObject())
                if (string.Equals(property.Name, propertyName, StringComparison.OrdinalIgnoreCase))
                    return property.Value.ValueKind is JsonValueKind.Null or JsonValueKind.Undefined ? null : property.Value.GetString();
        }
        catch (JsonException) { }
        return null;
    }

    private static int ParseInt(string? value) => int.TryParse(value, NumberStyles.Integer, CultureInfo.InvariantCulture, out var parsed) ? parsed : 0;

    private void Require(string permission) { if (!user.HasPermission(permission)) throw new ApplicationForbiddenException(); }
}
