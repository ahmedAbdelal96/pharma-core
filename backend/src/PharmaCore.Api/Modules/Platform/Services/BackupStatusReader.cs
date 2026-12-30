using System.Text.Json;
using PharmaCore.Api.Modules.Platform.DTOs;
using PharmaCore.Api.Modules.Platform.Interfaces;

namespace PharmaCore.Api.Modules.Platform.Services;

public sealed class PlatformOptions
{
    public const string SectionName = "Platform";
    /// <summary>Path to backup-status.json written by Invoke-PharmaCoreBackup.ps1. Empty means no trustworthy in-app backup evidence.</summary>
    public string? BackupStatusPath { get; set; }
    public int BackupStaleHours { get; set; } = 36;
    public int HeldInvoiceAlertHours { get; set; } = 24;
    public decimal LargeDiscountAmountThreshold { get; set; } = 100m;
    public decimal LargeReturnAmountThreshold { get; set; } = 500m;
}

public sealed class BackupStatusReader(IConfiguration configuration) : IBackupStatusReader
{
    public BackupStatusEvidence Read()
    {
        var path = configuration[$"{PlatformOptions.SectionName}:BackupStatusPath"]?.Trim();
        if (string.IsNullOrWhiteSpace(path))
            return new(false, false, null, null, null, false, null, "مسار دليل النسخ الاحتياطي غير مضبوط في تشغيل النظام؛ لا نعتبر النسخ ناجحًا من غير دليل.");
        try
        {
            if (!File.Exists(path))
                return new(true, false, null, null, null, false, "BACKUP-STATUS-MISSING", "ملف حالة النسخ الاحتياطي المضبوط غير موجود؛ شغّل النسخ اليومي وراجع مجلد البيانات.");
            using var stream = File.OpenRead(path);
            using var doc = JsonDocument.Parse(stream);
            var root = doc.RootElement;
            string? Get(string name) => root.TryGetProperty(name, out var value) && value.ValueKind == JsonValueKind.String ? value.GetString() : null;
            DateTimeOffset? GetTime(string name) => DateTimeOffset.TryParse(Get(name), out var parsed) ? parsed.ToUniversalTime() : null;
            var state = Get("State");
            var offsite = !string.IsNullOrWhiteSpace(Get("OffsitePath"));
            var error = Get("ErrorCode");
            var message = state switch
            {
                "Succeeded" when offsite => "آخر نسخ احتياطي مسجل ناجح ومعه نسخة خارجية.",
                "Succeeded" => "آخر نسخ احتياطي مسجل ناجح، لكن لا توجد نسخة خارجية مسجلة.",
                "Failed" => "آخر محاولة نسخ احتياطي مسجلة فاشلة؛ راجع سجل النسخ قبل الاعتماد.",
                _ => "حالة النسخ الاحتياطي المسجلة غير مفهومة؛ لا تُحتسب دليل نجاح."
            };
            // Never expose BackupPath/OffsitePath/Sha256 through the API.
            return new(true, true, state, GetTime("StartedAtUtc"), GetTime("FinishedAtUtc"), offsite, error, message);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or JsonException)
        {
            return new(true, false, null, null, null, false, "BACKUP-STATUS-UNREADABLE", "تعذر قراءة دليل النسخ الاحتياطي؛ لا تُحتسب النسخة ناجحة حتى يتصلح الدليل.");
        }
    }
}
