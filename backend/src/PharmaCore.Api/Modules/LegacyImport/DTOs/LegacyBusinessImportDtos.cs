using PharmaCore.Api.Modules.Customers.DTOs;
using PharmaCore.Api.Modules.SuppliersPurchases.DTOs;
using PharmaCore.Api.Modules.Sales.DTOs;
using PharmaCore.Api.Modules.CashFinancial.DTOs;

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
    LegacySalesImportResult Sales,
    LegacyFinancialImportResult Financial);

public sealed record LegacyBusinessImportException(string SourceTable, string SourceRecordId, string Reason);
