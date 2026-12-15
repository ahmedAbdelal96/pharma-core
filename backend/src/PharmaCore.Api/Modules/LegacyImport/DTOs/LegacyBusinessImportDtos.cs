using PharmaCore.Api.Modules.Customers.DTOs;
using PharmaCore.Api.Modules.SuppliersPurchases.DTOs;
using PharmaCore.Api.Modules.Sales.DTOs;

namespace PharmaCore.Api.Modules.LegacyImport.DTOs;

public sealed record LegacyBusinessImportResponse(
    Guid RunId,
    bool Applied,
    int CompanyReferencesPreserved,
    int FinancialEvidenceRowsPreserved,
    LegacyCustomerImportResult Customers,
    LegacySupplierImportResult Suppliers,
    int ExceptionCount,
    IReadOnlyList<LegacyBusinessImportException> Exceptions,
    LegacyPurchaseImportResult Purchases,
    LegacySalesImportResult Sales);

public sealed record LegacyBusinessImportException(string SourceTable, string SourceRecordId, string Reason);
