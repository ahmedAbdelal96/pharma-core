namespace PharmaCore.Api.Modules.Customers.DTOs;

public sealed record LegacyCustomerImportRow(
    string SourceLineageId,
    string SourceRecordId,
    string RowFingerprint,
    string? Code,
    string? NameAr,
    string? NameEn,
    string? Mobile,
    string? Telephone,
    string? Address,
    string? ActiveRaw,
    string? DeletedRaw,
    int LegacySalesHeaderCount = 0);

public sealed record LegacyCustomerImportException(string SourceRecordId, string Reason);

public sealed record LegacyCustomerImportResult(
    int SourceRows,
    int ReadyRows,
    int ImportedRows,
    int UpdatedRows,
    int UnchangedRows,
    int ReviewRows,
    IReadOnlyList<LegacyCustomerImportException> Exceptions);
