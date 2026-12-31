namespace PharmaCore.Api.Modules.Reports.DTOs;

/// <summary>
/// Dedicated expiry report (INV-002). Bucket: All | Expired | NearExpiry | UnknownExpiry | Valid.
/// HorizonDays is measured from the pharmacy business date (default 180 = six months);
/// ExpiryFrom/ExpiryTo is the owner's explicit inclusive period and overrides the horizon end.
/// </summary>
public sealed record ExpiryReportRequest(
    string? Search, Guid? StoreId, string? Bucket, int? HorizonDays,
    DateOnly? ExpiryFrom, DateOnly? ExpiryTo, bool IncludeZero = false,
    string? SortBy = null, string? SortDirection = null, int Page = 1, int PageSize = 25);

public sealed record ExpiryReportRow(
    Guid StockIdentityId, Guid ProductId, string ProductNameAr, string? ProductNameEn,
    Guid StoreId, string StoreNameAr, Guid UnitId, string UnitNameAr,
    string? QuantityText, string? ExactNumerator, string? ExactDenominator,
    DateOnly? ExpiryDate, int? DaysRemaining, string Bucket,
    string? BatchReference, string BatchStatus, string StockStatus,
    bool Sellable, string? NonSellableReason,
    // Permission-gated: null unless the caller holds reports.cost.view / suppliers.view.
    string? CostStatus, string? KnownCostValueText,
    Guid? SupplierId, string? SupplierNameAr, int? SupplierCount,
    IReadOnlyList<R13ActionDto>? Actions = null);

public sealed record ExpiryReportSummary(
    int TotalCount, int ExpiredCount, int NearExpiryCount, int UnknownExpiryCount, int ValidCount,
    string? KnownCostValueText, int? KnownCostCount, int? PartialCostCount, int? UnknownCostCount);

public sealed record ExpiryReportResponse(
    IReadOnlyList<ExpiryReportRow> Items, int Page, int PageSize,
    DateOnly BusinessDate, DateOnly HorizonEndDate, string TimeZoneId,
    bool CostIncluded, bool SupplierIncluded,
    ExpiryReportSummary Summary, DateTimeOffset GeneratedAtUtc);
