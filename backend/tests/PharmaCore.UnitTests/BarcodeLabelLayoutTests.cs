using PharmaCore.Api.Common.Exceptions;
using PharmaCore.Api.Modules.SystemSettings.DTOs;
using PharmaCore.Api.Modules.SystemSettings.Entities;
using PharmaCore.Api.Modules.SystemSettings.Services;

namespace PharmaCore.UnitTests;

public sealed class BarcodeLabelLayoutTests
{
    [Fact]
    public void Defaults_match_owner_label_and_keep_codes_separate_from_barcode()
    {
        var layout = BarcodeLabelLayoutDefaults.Default;
        Assert.Equal(58, layout.WidthMm);
        Assert.Equal(25, layout.HeightMm);
        Assert.Equal("Arabic", layout.MedicineNameLanguage);
        Assert.Equal(("Top", "Left"), ZoneAlign(layout, "pharmacyPhone"));
        Assert.Equal(("Top", "Right"), ZoneAlign(layout, "pharmacyName"));
        Assert.Equal(("Middle", "Center"), ZoneAlign(layout, "barcode"));
        Assert.True(layout.Fields.Single(x => x.Key == "supplierCode").Visible);
        Assert.True(layout.Fields.Single(x => x.Key == "itemCode").Visible);
        Assert.False(layout.Fields.Single(x => x.Key == "barcodeText").Visible);
        Assert.Equal(12, layout.Fields.Count);
    }

    [Theory]
    [InlineData("Arabic")]
    [InlineData("English")]
    [InlineData("Both")]
    public void Medicine_name_language_round_trips(string language)
    {
        var config = new BarcodeLabelConfig();
        BarcodeLabelLayoutDefaults.Apply(config, BarcodeLabelLayoutDefaults.Default with { MedicineNameLanguage = language });
        Assert.Equal(language, BarcodeLabelLayoutDefaults.FromEntity(config).MedicineNameLanguage);
    }

    [Fact]
    public void Invalid_size_language_or_duplicate_order_is_rejected_in_arabic()
    {
        Assert.Throws<ApplicationValidationException>(() =>
            BarcodeLabelLayoutDefaults.Validate(BarcodeLabelLayoutDefaults.Default with { WidthMm = 80 }));
        Assert.Throws<ApplicationValidationException>(() =>
            BarcodeLabelLayoutDefaults.Validate(BarcodeLabelLayoutDefaults.Default with { MedicineNameLanguage = "French" }));
        var duplicateOrder = BarcodeLabelLayoutDefaults.Default.Fields
            .Select(x => x.Key == "itemCode" ? x with { Order = 1 } : x).ToList();
        Assert.Throws<ApplicationValidationException>(() =>
            BarcodeLabelLayoutDefaults.Validate(BarcodeLabelLayoutDefaults.Default with { Fields = duplicateOrder }));
    }

    [Fact]
    public void Existing_config_without_layout_json_gets_safe_defaults()
    {
        var layout = BarcodeLabelLayoutDefaults.FromEntity(new BarcodeLabelConfig { LayoutFieldsJson = "not-json" });
        Assert.Equal(58, layout.WidthMm);
        Assert.Equal(12, layout.Fields.Count);
    }

    private static (string, string) ZoneAlign(BarcodeLabelLayout layout, string key)
    {
        var field = layout.Fields.Single(x => x.Key == key);
        return (field.Zone, field.Align);
    }
}
