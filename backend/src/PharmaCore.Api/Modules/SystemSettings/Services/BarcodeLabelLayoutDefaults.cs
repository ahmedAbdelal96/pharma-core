using System.Text.Json;
using PharmaCore.Api.Common.Exceptions;
using PharmaCore.Api.Modules.SystemSettings.DTOs;
using PharmaCore.Api.Modules.SystemSettings.Entities;

namespace PharmaCore.Api.Modules.SystemSettings.Services;

/// <summary>
/// Ahmed's «التسطيرة»: what shows where on the pharmacy label. Defaults mirror
/// his real XP-235B label; the roll size itself is editable, never assumed.
/// Item code and supplier code are reference codes, never the barcode value.
/// </summary>
public static class BarcodeLabelLayoutDefaults
{
    public static readonly string[] FieldKeys =
    [
        "pharmacyName", "pharmacyPhone", "barcode", "barcodeText", "supplierCode",
        "itemCode", "productNameAr", "productNameEn", "unit", "publicPrice", "expiry", "batch"
    ];

    public static BarcodeLabelLayout Default => new(58, 25, 100, 10, "Arabic",
    [
        new("pharmacyPhone", true, "Top", "Left", 1),
        new("pharmacyName", true, "Top", "Right", 2),
        new("barcode", true, "Middle", "Center", 1),
        new("barcodeText", false, "Middle", "Center", 2),
        new("supplierCode", true, "Bottom", "Left", 1),
        new("itemCode", true, "Bottom", "Left", 2),
        new("productNameAr", true, "Bottom", "Center", 3),
        new("productNameEn", true, "Bottom", "Center", 4),
        new("unit", false, "Bottom", "Center", 5),
        new("expiry", true, "Bottom", "Right", 6),
        new("publicPrice", true, "Bottom", "Right", 7),
        new("batch", false, "Bottom", "Right", 8),
    ]);

    public static BarcodeLabelLayout FromEntity(BarcodeLabelConfig? config)
    {
        if (config is null) return Default;
        IReadOnlyList<BarcodeLabelFieldLayout> fields = Default.Fields;
        if (!string.IsNullOrWhiteSpace(config.LayoutFieldsJson))
        {
            try
            {
                var parsed = JsonSerializer.Deserialize<List<BarcodeLabelFieldLayout>>(config.LayoutFieldsJson,
                    new JsonSerializerOptions { PropertyNameCaseInsensitive = true });
                if (parsed is { Count: > 0 }) fields = MergeWithDefaults(parsed);
            }
            catch (JsonException) { /* Stored layout unreadable: safe defaults, never a broken label. */ }
        }
        return new BarcodeLabelLayout(
            Clamp(config.LabelWidthMm, 20, 60, 58),
            Clamp(config.LabelHeightMm, 15, 100, 25),
            Clamp(config.FontScalePercent, 70, 160, 100),
            Clamp(config.BarcodeHeightMm, 5, 40, 10),
            NormalizeLanguage(config.MedicineNameLanguage),
            fields);
    }

    public static void Apply(BarcodeLabelConfig config, BarcodeLabelLayout layout)
    {
        Validate(layout);
        config.LabelWidthMm = layout.WidthMm;
        config.LabelHeightMm = layout.HeightMm;
        config.FontScalePercent = layout.FontScalePercent;
        config.BarcodeHeightMm = layout.BarcodeHeightMm;
        config.MedicineNameLanguage = NormalizeLanguage(layout.MedicineNameLanguage);
        config.LayoutFieldsJson = JsonSerializer.Serialize(MergeWithDefaults(layout.Fields));
    }

    public static void Validate(BarcodeLabelLayout? layout)
    {
        if (layout is null) return;
        var errors = new Dictionary<string, string[]>();
        if (layout.WidthMm is < 20 or > 60) errors["layout.widthMm"] = ["عرض الليبل لازم يكون من 20 إلى 60 مم (حد طابعة XP-235B)."];
        if (layout.HeightMm is < 15 or > 100) errors["layout.heightMm"] = ["طول الليبل لازم يكون من 15 إلى 100 مم."];
        if (layout.FontScalePercent is < 70 or > 160) errors["layout.fontScalePercent"] = ["حجم الخط لازم يكون من 70٪ إلى 160٪."];
        if (layout.BarcodeHeightMm is < 5 or > 40) errors["layout.barcodeHeightMm"] = ["ارتفاع الباركود لازم يكون من 5 إلى 40 مم."];
        else if (layout.BarcodeHeightMm >= layout.HeightMm) errors["layout.barcodeHeightMm"] = ["ارتفاع الباركود لازم يكون أصغر من طول الليبل نفسه."];
        if (NormalizeLanguage(layout.MedicineNameLanguage, strict: true) is null)
            errors["layout.medicineNameLanguage"] = ["اختار لغة اسم الدواء: عربي أو إنجليزي أو الاتنين."];
        var fields = layout.Fields ?? [];
        if (fields.Count != FieldKeys.Length || fields.Select(x => x.Key).Distinct(StringComparer.Ordinal).Count() != FieldKeys.Length
            || fields.Any(x => !FieldKeys.Contains(x.Key, StringComparer.Ordinal)))
            errors["layout.fields"] = ["تسطيرة الليبل ناقصة أو فيها عنصر مكرر؛ حدّث الصفحة وراجع العناصر."];
        else if (fields.Any(x => x.Zone is not ("Top" or "Middle" or "Bottom") || x.Align is not ("Left" or "Center" or "Right") || x.Order is < 1 or > 99))
            errors["layout.fields"] = ["مكان أو ترتيب عنصر في الليبل غير صالح؛ راجع التسطيرة."];
        else if (fields.GroupBy(x => (x.Zone, x.Order)).Any(g => g.Count() > 1))
            errors["layout.fields"] = ["في عنصرين بنفس الترتيب في نفس منطقة الليبل؛ غيّر ترتيب واحد منهم."];
        if (errors.Count > 0) throw new ApplicationValidationException(errors);
    }

    private static IReadOnlyList<BarcodeLabelFieldLayout> MergeWithDefaults(IReadOnlyList<BarcodeLabelFieldLayout> fields)
    {
        var byKey = fields.Where(x => FieldKeys.Contains(x.Key, StringComparer.Ordinal))
            .GroupBy(x => x.Key, StringComparer.Ordinal).ToDictionary(g => g.Key, g => g.First(), StringComparer.Ordinal);
        return Default.Fields.Select(d => byKey.TryGetValue(d.Key, out var f)
            ? new BarcodeLabelFieldLayout(d.Key, f.Visible,
                f.Zone is "Top" or "Middle" or "Bottom" ? f.Zone : d.Zone,
                f.Align is "Left" or "Center" or "Right" ? f.Align : d.Align,
                f.Order is >= 1 and <= 99 ? f.Order : d.Order)
            : d).ToList();
    }

    private static string NormalizeLanguage(string? value) => NormalizeLanguage(value, strict: false) ?? "Arabic";
    private static string? NormalizeLanguage(string? value, bool strict) => value?.Trim() switch
    {
        "Arabic" => "Arabic",
        "English" => "English",
        "Both" => "Both",
        _ => strict ? null : "Arabic",
    };

    private static int Clamp(int value, int min, int max, int fallback) => value is >= 1 && value >= min && value <= max ? value : fallback;
}
