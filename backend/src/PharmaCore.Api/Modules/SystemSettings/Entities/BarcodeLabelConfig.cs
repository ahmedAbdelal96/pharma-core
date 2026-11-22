namespace PharmaCore.Api.Modules.SystemSettings.Entities;

public sealed class BarcodeLabelConfig
{
    public Guid Id { get; set; }

    public Guid PlatformInstallationId { get; set; }

    public string? LabelPharmacyName { get; set; }

    public string? LabelPharmacyPhone { get; set; }

    public DateTimeOffset CreatedAtUtc { get; set; }

    public DateTimeOffset UpdatedAtUtc { get; set; }
}
