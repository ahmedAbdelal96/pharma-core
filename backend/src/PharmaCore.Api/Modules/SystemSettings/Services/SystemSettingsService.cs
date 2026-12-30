using Microsoft.EntityFrameworkCore;
using Npgsql;
using PharmaCore.Api.Common.Auditing;
using PharmaCore.Api.Common.Exceptions;
using PharmaCore.Api.Common.Time;
using PharmaCore.Api.Infrastructure.Database;
using PharmaCore.Api.Modules.Platform.Entities;
using PharmaCore.Api.Modules.Identity.Entities;
using PharmaCore.Api.Modules.SystemSettings.DTOs;
using PharmaCore.Api.Modules.SystemSettings.Entities;
using PharmaCore.Api.Modules.SystemSettings.Interfaces;

namespace PharmaCore.Api.Modules.SystemSettings.Services;

public sealed class SystemSettingsService(
    PharmaCoreDbContext dbContext,
    IAuditService auditService,
    IClock clock) : ISystemSettingsService, IPharmacyIdentityReader, IReceiptTemplateReader, IInitialPharmacyProfileProvisioner
{
    public async Task EnsurePharmacyProfileAsync(string pharmacyNameAr, string ownerName, Guid ownerUserId, CancellationToken cancellationToken = default)
    {
        ValidateName(pharmacyNameAr);
        if (string.IsNullOrWhiteSpace(ownerName)) throw new ApplicationValidationException(new Dictionary<string, string[]> { ["ownerName"] = ["اسم المالك مطلوب."] });
        await using var transaction = await dbContext.Database.BeginTransactionAsync(System.Data.IsolationLevel.Serializable, cancellationToken);
        await dbContext.Database.ExecuteSqlRawAsync("SELECT pg_advisory_xact_lock(hashtextextended('pharmacore.first-install.profile', 0))", cancellationToken);
        var installationId = await InstallationIdAsync(cancellationToken);
        var existing = await dbContext.PharmacyProfiles.SingleOrDefaultAsync(item => item.PlatformInstallationId == installationId, cancellationToken);
        if (existing is not null)
        {
            if (!string.Equals(existing.NameAr, pharmacyNameAr.Trim(), StringComparison.Ordinal)
                || !string.Equals(existing.OwnerName, ownerName.Trim(), StringComparison.Ordinal))
                throw new ApplicationConflictException("بيانات الصيدلية موجودة بالفعل ومختلفة عن بيانات التثبيت؛ لم يتم تعديلها.");
            await transaction.CommitAsync(cancellationToken);
            return;
        }
        if (!await dbContext.UserAccounts.AnyAsync(item => item.Id == ownerUserId && item.Status == AccountStatus.Active, cancellationToken))
            throw new ApplicationConflictException("حساب مالك الصيدلية غير موجود أو غير نشط.");

        var now = clock.UtcNow;
        var profile = new PharmacyProfile
        {
            Id = Guid.NewGuid(), PlatformInstallationId = installationId, NameAr = pharmacyNameAr.Trim(),
            OwnerName = ownerName.Trim(), CreatedAtUtc = now, UpdatedAtUtc = now
        };
        dbContext.PharmacyProfiles.Add(profile);
        auditService.Record(new AuditEventData("SYSTEM_SETTINGS_PROFILE_FIRST_INSTALL_CREATED", "system-settings", "first_install_profile_create", "SUCCESS",
            ActorUserId: ownerUserId, ResourceType: "pharmacy_profile", ResourceId: profile.Id.ToString(), Reason: "FIRST_INSTALL",
            After: SafeEvidence(profile)));
        await dbContext.SaveChangesAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);
    }

    public async Task<PharmacyProfileResponse> GetProfileAsync(CancellationToken cancellationToken = default)
    {
        var profile = await ProfileQuery().SingleOrDefaultAsync(cancellationToken)
            ?? throw new ApplicationNotFoundException("بيانات الصيدلية غير مهيأة بعد.");
        return Map(profile);
    }

    public async Task<PharmacyProfileResponse> UpdateProfileAsync(UpdatePharmacyProfileRequest request, CancellationToken cancellationToken = default)
    {
        ValidateName(request.NameAr);
        var installationId = await InstallationIdAsync(cancellationToken);
        var profile = await dbContext.PharmacyProfiles.SingleOrDefaultAsync(item => item.PlatformInstallationId == installationId, cancellationToken);
        var isNew = profile is null;
        var now = clock.UtcNow;
        if (profile is null)
        {
            profile = new PharmacyProfile { Id = Guid.NewGuid(), PlatformInstallationId = installationId, NameAr = request.NameAr.Trim(), CreatedAtUtc = now, UpdatedAtUtc = now };
            dbContext.PharmacyProfiles.Add(profile);
        }
        else
        {
            SetOriginalToken(profile, request.ConcurrencyToken);
        }

        var before = isNew ? null : SafeEvidence(profile);
        profile.NameAr = request.NameAr.Trim();
        profile.NameEn = Clean(request.NameEn);
        profile.OwnerName = Clean(request.OwnerName);
        profile.ManagerName = Clean(request.ManagerName);
        profile.Phone = Clean(request.Phone);
        profile.Address = Clean(request.Address);
        profile.UpdatedAtUtc = now;
        auditService.Record(new AuditEventData("SYSTEM_SETTINGS_PROFILE_UPDATED", "system-settings", "profile_edit", "SUCCESS", ResourceType: "pharmacy_profile", ResourceId: profile.Id.ToString(), Before: before, After: SafeEvidence(profile)));
        await SaveWithConcurrencyAsync(cancellationToken);
        return Map(profile);
    }

    public async Task<ReceiptPrintConfigResponse> GetReceiptPrintConfigAsync(CancellationToken cancellationToken = default)
    {
        var installationId = await InstallationIdAsync(cancellationToken);
        var config = await dbContext.ReceiptPrintConfigs.SingleOrDefaultAsync(item => item.PlatformInstallationId == installationId, cancellationToken)
            ?? throw new ApplicationNotFoundException("إعدادات طباعة الفاتورة غير مهيأة بعد.");
        return Map(config);
    }

    public async Task<ReceiptPrintConfigResponse> UpdateReceiptPrintConfigAsync(UpdateReceiptPrintConfigRequest request, CancellationToken cancellationToken = default)
    {
        ValidateCopies(request.CopiesPerTransaction);
        var installationId = await InstallationIdAsync(cancellationToken);
        var config = await dbContext.ReceiptPrintConfigs.SingleOrDefaultAsync(item => item.PlatformInstallationId == installationId, cancellationToken);
        var isNew = config is null;
        var now = clock.UtcNow;
        if (config is null)
        {
            config = new ReceiptPrintConfig { Id = Guid.NewGuid(), PlatformInstallationId = installationId, CopiesPerTransaction = request.CopiesPerTransaction, CreatedAtUtc = now, UpdatedAtUtc = now };
            dbContext.ReceiptPrintConfigs.Add(config);
        }
        else
        {
            SetOriginalToken(config, request.ConcurrencyToken);
        }

        var before = isNew ? null : SafeEvidence(config);
        config.ReceiptPharmacyName = Clean(request.ReceiptPharmacyName);
        config.ReceiptPharmacyPhone = Clean(request.ReceiptPharmacyPhone);
        config.HeaderText = Clean(request.HeaderText);
        config.FooterText = Clean(request.FooterText);
        config.CopiesPerTransaction = request.CopiesPerTransaction;
        // Null keeps the stored choice so older clients that do not send the
        // «طباعة فواتير البيع» checkbox never silently turn it off.
        if (request.PrintSalesInvoices.HasValue) config.PrintSalesInvoices = request.PrintSalesInvoices.Value;
        config.UpdatedAtUtc = now;
        auditService.Record(new AuditEventData("SYSTEM_SETTINGS_RECEIPT_UPDATED", "system-settings", "receipt_print_edit", "SUCCESS", ResourceType: "receipt_print_config", ResourceId: config.Id.ToString(), Before: before, After: SafeEvidence(config)));
        await SaveWithConcurrencyAsync(cancellationToken);
        return Map(config);
    }

    public async Task<BarcodeLabelConfigResponse> GetBarcodeLabelConfigAsync(CancellationToken cancellationToken = default)
    {
        var installationId = await InstallationIdAsync(cancellationToken);
        var config = await dbContext.BarcodeLabelConfigs.SingleOrDefaultAsync(item => item.PlatformInstallationId == installationId, cancellationToken)
            ?? throw new ApplicationNotFoundException("إعدادات ليبل الباركود غير مهيأة بعد.");
        return Map(config);
    }

    public async Task<BarcodeLabelConfigResponse> UpdateBarcodeLabelConfigAsync(UpdateBarcodeLabelConfigRequest request, CancellationToken cancellationToken = default)
    {
        BarcodeLabelLayoutDefaults.Validate(request.Layout);
        var installationId = await InstallationIdAsync(cancellationToken);
        var config = await dbContext.BarcodeLabelConfigs.SingleOrDefaultAsync(item => item.PlatformInstallationId == installationId, cancellationToken);
        var isNew = config is null;
        var now = clock.UtcNow;
        if (config is null)
        {
            config = new BarcodeLabelConfig { Id = Guid.NewGuid(), PlatformInstallationId = installationId, CreatedAtUtc = now, UpdatedAtUtc = now };
            dbContext.BarcodeLabelConfigs.Add(config);
        }
        else
        {
            SetOriginalToken(config, request.ConcurrencyToken);
        }

        var before = isNew ? null : SafeEvidence(config);
        config.LabelPharmacyName = Clean(request.LabelPharmacyName);
        config.LabelPharmacyPhone = Clean(request.LabelPharmacyPhone);
        // Null layout keeps the stored «تسطيرة» so older clients that only
        // send name/phone never reset Ahmed's label layout.
        if (request.Layout is not null) BarcodeLabelLayoutDefaults.Apply(config, request.Layout);
        config.UpdatedAtUtc = now;
        auditService.Record(new AuditEventData("SYSTEM_SETTINGS_BARCODE_UPDATED", "system-settings", "barcode_label_edit", "SUCCESS", ResourceType: "barcode_label_config", ResourceId: config.Id.ToString(), Before: before, After: SafeEvidence(config)));
        await SaveWithConcurrencyAsync(cancellationToken);
        return Map(config);
    }

    public async Task<SystemSettingsSummaryResponse> GetSummaryAsync(CancellationToken cancellationToken = default)
    {
        var profile = await ProfileQuery().SingleOrDefaultAsync(cancellationToken)
            ?? throw new ApplicationNotFoundException("بيانات الصيدلية غير مهيأة بعد.");
        var installationId = profile.PlatformInstallationId;
        var receipt = await dbContext.ReceiptPrintConfigs.AsNoTracking().SingleOrDefaultAsync(item => item.PlatformInstallationId == installationId, cancellationToken);
        return new SystemSettingsSummaryResponse(profile.NameAr, profile.NameEn, profile.Phone, receipt?.HeaderText, receipt?.FooterText, receipt?.CopiesPerTransaction ?? 1, receipt?.PrintSalesInvoices ?? false);
    }

    public async Task<PharmacyIdentitySnapshot?> ReadAsync(CancellationToken cancellationToken = default)
    {
        var profile = await ProfileQuery().SingleOrDefaultAsync(cancellationToken);
        return profile is null ? null : new PharmacyIdentitySnapshot(profile.NameAr, profile.NameEn, profile.Phone);
    }

    async Task<ReceiptTemplateSnapshot?> IReceiptTemplateReader.ReadAsync(CancellationToken cancellationToken)
    {
        var installationId = await InstallationIdAsync(cancellationToken);
        var config = await dbContext.ReceiptPrintConfigs.AsNoTracking().SingleOrDefaultAsync(item => item.PlatformInstallationId == installationId, cancellationToken);
        return config is null ? null : new ReceiptTemplateSnapshot(config.ReceiptPharmacyName, config.ReceiptPharmacyPhone, config.HeaderText, config.FooterText, config.CopiesPerTransaction, config.UpdatedAtUtc, config.PrintSalesInvoices);
    }

    private IQueryable<PharmacyProfile> ProfileQuery() => dbContext.PharmacyProfiles;

    private async Task<Guid> InstallationIdAsync(CancellationToken cancellationToken)
        => await dbContext.PlatformInstallations.Select(item => item.Id).SingleAsync(cancellationToken);

    private static void ValidateName(string value)
    {
        if (string.IsNullOrWhiteSpace(value)) throw new ApplicationValidationException(new Dictionary<string, string[]> { ["nameAr"] = ["اسم الصيدلية بالعربي مطلوب."] });
    }

    private static void ValidateCopies(int copies)
    {
        if (copies is < 1 or > 5) throw new ApplicationValidationException(new Dictionary<string, string[]> { ["copiesPerTransaction"] = ["عدد النسخ يجب أن يكون من 1 إلى 5."] });
    }

    private static string? Clean(string? value) => string.IsNullOrWhiteSpace(value) ? null : value.Trim();

    private void SetOriginalToken(object entity, uint? token)
    {
        if (!token.HasValue) throw new ApplicationConflictException("البيانات موجودة بالفعل. أعد تحميل الإعدادات قبل الحفظ.");
        dbContext.Entry(entity).Property("xmin").OriginalValue = token.Value;
    }

    private async Task SaveWithConcurrencyAsync(CancellationToken cancellationToken)
    {
        try
        {
            await dbContext.SaveChangesAsync(cancellationToken);
        }
        catch (DbUpdateConcurrencyException)
        {
            throw new ApplicationConflictException("تم تعديل الإعدادات من جهاز آخر. أعد تحميل البيانات ثم حاول مرة أخرى.");
        }
        catch (DbUpdateException exception) when (exception.InnerException is PostgresException { SqlState: PostgresErrorCodes.UniqueViolation })
        {
            throw new ApplicationConflictException("تم إنشاء إعدادات الصيدلية من جهاز آخر. أعد تحميل الصفحة.");
        }
    }

    private PharmacyProfileResponse Map(PharmacyProfile item) => new(item.Id, item.NameAr, item.NameEn, item.OwnerName, item.ManagerName, item.Phone, item.Address, item.UpdatedAtUtc, dbContext.Entry(item).Property<uint>("xmin").CurrentValue);
    private ReceiptPrintConfigResponse Map(ReceiptPrintConfig item) => new(item.Id, item.ReceiptPharmacyName, item.ReceiptPharmacyPhone, item.HeaderText, item.FooterText, item.CopiesPerTransaction, item.UpdatedAtUtc, dbContext.Entry(item).Property<uint>("xmin").CurrentValue, item.PrintSalesInvoices);
    private BarcodeLabelConfigResponse Map(BarcodeLabelConfig item) => new(item.Id, item.LabelPharmacyName, item.LabelPharmacyPhone, item.UpdatedAtUtc, dbContext.Entry(item).Property<uint>("xmin").CurrentValue, BarcodeLabelLayoutDefaults.FromEntity(item));
    private static AuditEvidence SafeEvidence(PharmacyProfile item) => AuditEvidence.Fields(("nameAr", item.NameAr), ("nameEn", item.NameEn), ("ownerName", item.OwnerName), ("managerName", item.ManagerName), ("phone", item.Phone), ("address", item.Address));
    private static AuditEvidence SafeEvidence(ReceiptPrintConfig item) => AuditEvidence.Fields(("receiptPharmacyName", item.ReceiptPharmacyName), ("receiptPharmacyPhone", item.ReceiptPharmacyPhone), ("headerText", item.HeaderText), ("footerText", item.FooterText), ("copiesPerTransaction", item.CopiesPerTransaction), ("printSalesInvoices", item.PrintSalesInvoices));
    private static AuditEvidence SafeEvidence(BarcodeLabelConfig item) => AuditEvidence.Fields(("labelPharmacyName", item.LabelPharmacyName), ("labelPharmacyPhone", item.LabelPharmacyPhone), ("labelWidthMm", item.LabelWidthMm), ("labelHeightMm", item.LabelHeightMm), ("fontScalePercent", item.FontScalePercent), ("barcodeHeightMm", item.BarcodeHeightMm), ("medicineNameLanguage", item.MedicineNameLanguage), ("layoutFieldsJson", item.LayoutFieldsJson));
}
