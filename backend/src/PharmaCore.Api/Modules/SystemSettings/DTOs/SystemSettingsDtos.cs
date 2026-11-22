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
    [property: Required, StringLength(200)] string NameAr,
    [property: StringLength(200)] string? NameEn,
    [property: StringLength(200)] string? OwnerName,
    [property: StringLength(200)] string? ManagerName,
    [property: StringLength(50)] string? Phone,
    [property: StringLength(500)] string? Address,
    uint? ConcurrencyToken);

public sealed record ReceiptPrintConfigResponse(
    Guid Id,
    string? ReceiptPharmacyName,
    string? ReceiptPharmacyPhone,
    string? HeaderText,
    string? FooterText,
    int CopiesPerTransaction,
    DateTimeOffset UpdatedAtUtc,
    uint ConcurrencyToken);

public sealed record UpdateReceiptPrintConfigRequest(
    [property: StringLength(200)] string? ReceiptPharmacyName,
    [property: StringLength(50)] string? ReceiptPharmacyPhone,
    [property: StringLength(200)] string? HeaderText,
    [property: StringLength(200)] string? FooterText,
    [property: Range(1, 5)] int CopiesPerTransaction,
    uint? ConcurrencyToken);

public sealed record BarcodeLabelConfigResponse(
    Guid Id,
    string? LabelPharmacyName,
    string? LabelPharmacyPhone,
    DateTimeOffset UpdatedAtUtc,
    uint ConcurrencyToken);

public sealed record UpdateBarcodeLabelConfigRequest(
    [property: StringLength(200)] string? LabelPharmacyName,
    [property: StringLength(50)] string? LabelPharmacyPhone,
    uint? ConcurrencyToken);

public sealed record SystemSettingsSummaryResponse(
    string PharmacyNameAr,
    string? PharmacyNameEn,
    string? PharmacyPhone,
    string? ReceiptHeader,
    string? ReceiptFooter,
    int CopiesPerTransaction);

public sealed record ReceiptTemplateSnapshot(
    string? PharmacyName,
    string? PharmacyPhone,
    string? HeaderText,
    string? FooterText,
    int CopiesPerTransaction,
    DateTimeOffset CapturedAtUtc);
