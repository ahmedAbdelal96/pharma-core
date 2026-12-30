using System.ComponentModel.DataAnnotations;

namespace PharmaCore.Api.Modules.SystemSettings.DTOs;

public sealed record PharmacyProfileResponse(
    Guid Id,
    string NameAr,
    string? NameEn,
    string? OwnerName,
    string? ManagerName,
    string? Phone,
    string? Address,
    DateTimeOffset UpdatedAtUtc,
    uint ConcurrencyToken);

public sealed record UpdatePharmacyProfileRequest(
    [param: Required, StringLength(200)] string NameAr,
    [param: StringLength(200)] string? NameEn,
    [param: StringLength(200)] string? OwnerName,
    [param: StringLength(200)] string? ManagerName,
    [param: StringLength(50)] string? Phone,
    [param: StringLength(500)] string? Address,
    uint? ConcurrencyToken);

public sealed record ReceiptPrintConfigResponse(
    Guid Id,
    string? ReceiptPharmacyName,
    string? ReceiptPharmacyPhone,
    string? HeaderText,
    string? FooterText,
    int CopiesPerTransaction,
    DateTimeOffset UpdatedAtUtc,
    uint ConcurrencyToken,
    bool PrintSalesInvoices = false);

public sealed record UpdateReceiptPrintConfigRequest(
    [param: StringLength(200)] string? ReceiptPharmacyName,
    [param: StringLength(50)] string? ReceiptPharmacyPhone,
    [param: StringLength(200)] string? HeaderText,
    [param: StringLength(200)] string? FooterText,
    [param: Range(1, 5)] int CopiesPerTransaction,
    uint? ConcurrencyToken,
    bool? PrintSalesInvoices = null);

public sealed record BarcodeLabelFieldLayout(
    string Key,
    bool Visible,
    string Zone,
    string Align,
    int Order);

public sealed record BarcodeLabelLayout(
    int WidthMm,
    int HeightMm,
    int FontScalePercent,
    int BarcodeHeightMm,
    string MedicineNameLanguage,
    IReadOnlyList<BarcodeLabelFieldLayout> Fields);

public sealed record BarcodeLabelConfigResponse(
    Guid Id,
    string? LabelPharmacyName,
    string? LabelPharmacyPhone,
    DateTimeOffset UpdatedAtUtc,
    uint ConcurrencyToken,
    BarcodeLabelLayout? Layout = null);

public sealed record UpdateBarcodeLabelConfigRequest(
    [param: StringLength(200)] string? LabelPharmacyName,
    [param: StringLength(50)] string? LabelPharmacyPhone,
    uint? ConcurrencyToken,
    BarcodeLabelLayout? Layout = null);

public sealed record SystemSettingsSummaryResponse(
    string PharmacyNameAr,
    string? PharmacyNameEn,
    string? PharmacyPhone,
    string? ReceiptHeader,
    string? ReceiptFooter,
    int CopiesPerTransaction,
    bool PrintSalesInvoices = false);

public sealed record ReceiptTemplateSnapshot(
    string? PharmacyName,
    string? PharmacyPhone,
    string? HeaderText,
    string? FooterText,
    int CopiesPerTransaction,
    DateTimeOffset CapturedAtUtc,
    bool PrintSalesInvoices = false);
