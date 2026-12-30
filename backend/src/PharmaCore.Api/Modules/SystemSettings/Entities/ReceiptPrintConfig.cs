namespace PharmaCore.Api.Modules.SystemSettings.Entities;

public sealed class ReceiptPrintConfig
{
    public Guid Id { get; set; }

    public Guid PlatformInstallationId { get; set; }

    public string? ReceiptPharmacyName { get; set; }

    public string? ReceiptPharmacyPhone { get; set; }

    public string? HeaderText { get; set; }

    public string? FooterText { get; set; }

    public int CopiesPerTransaction { get; set; }

    public bool PrintSalesInvoices { get; set; }

    public DateTimeOffset CreatedAtUtc { get; set; }

    public DateTimeOffset UpdatedAtUtc { get; set; }
}
