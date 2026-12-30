namespace PharmaCore.Api.Modules.SystemSettings.Entities;

public sealed class BarcodeLabelConfig
{
    public Guid Id { get; set; }

    public Guid PlatformInstallationId { get; set; }

    public string? LabelPharmacyName { get; set; }

    public string? LabelPharmacyPhone { get; set; }

    public int LabelWidthMm { get; set; } = 58;
    public int LabelHeightMm { get; set; } = 25;
    public int FontScalePercent { get; set; } = 100;
    public int BarcodeHeightMm { get; set; } = 10;
    public string MedicineNameLanguage { get; set; } = "Arabic";
    public string? LayoutFieldsJson { get; set; }

    public DateTimeOffset CreatedAtUtc { get; set; }

    public DateTimeOffset UpdatedAtUtc { get; set; }
}
