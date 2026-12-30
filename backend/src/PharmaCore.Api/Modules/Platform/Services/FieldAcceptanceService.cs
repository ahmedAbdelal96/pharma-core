using Microsoft.EntityFrameworkCore;
using PharmaCore.Api.Common.Auditing;
using PharmaCore.Api.Common.Exceptions;
using PharmaCore.Api.Common.Time;
using PharmaCore.Api.Infrastructure.Database;
using PharmaCore.Api.Modules.Identity.Entities;
using PharmaCore.Api.Modules.Identity.Interfaces;
using PharmaCore.Api.Modules.LegacyImport.Interfaces;
using PharmaCore.Api.Modules.Platform.DTOs;
using PharmaCore.Api.Modules.Platform.Entities;
using PharmaCore.Api.Modules.Platform.Interfaces;

namespace PharmaCore.Api.Modules.Platform.Services;

public sealed class FieldAcceptanceService(
    PharmaCoreDbContext db,
    IBackupStatusReader backupReader,
    ILegacyImportReportingReader legacyReader,
    ICurrentUserContext currentUser,
    IAuditService audit,
    IClock clock,
    IPharmacyCalendar calendar,
    IConfiguration configuration) : IFieldAcceptanceService
{
    private sealed record Definition(string Code, string Title, string Description, string? Href, bool RequiresAttestation);
    private static readonly Definition[] Definitions =
    [
        new("database-business-time", "قاعدة البيانات وتاريخ الشغل", "الاتصال بقاعدة PostgreSQL ومنطقة Africa/Cairo وتاريخ يوم الصيدلية.", "/platform/logs", false),
        new("backup-offsite", "النسخ اليومي والنسخة الخارجية", "دليل آخر نسخة ناجحة حديثة ومعها نسخة بره جهاز الصيدلية.", null, false),
        new("restore-drill", "تجربة استرجاع النسخة", "استرجاع نسخة خارجية على قاعدة معزولة والتحقق منها، مش على قاعدة الشغل.", null, true),
        new("legacy-rehearsal", "تجربة نقل e-stock والمطابقة", "نقل نسخة معزولة من e-stock ومطابقة عينات الأصناف والأرصدة والحسابات وتوقيع النتيجة.", "/legacy-import", true),
        new("role-review", "مراجعة المستخدمين والصلاحيات", "مراجعة مالك النظام والصلاحيات الحساسة والتجاوزات المباشرة والأدوار الخاصة.", "/identity/users", true),
        new("receipt-printer", "طابعة فواتير البيع", "طباعة فاتورة حقيقية على طابعة الصيدلية والتأكد من المقاس والقص والوضوح.", "/settings/printing", true),
        new("label-printer", "طابعة الليبل والباركود", "طباعة ليبل صنف حقيقي ومسحه والتأكد أنه بيفتح الصنف الصح.", "/settings/barcode", true),
        new("barcode-scanner", "قارئ الباركود", "مسح علبة حقيقية في البيع والمشتريات والجرد من غير كتابة يدوية.", "/settings/scanner", true),
        new("parallel-run", "التشغيل الموازي مع e-stock", "يومان متتاليان من غير فروق نقدية أو مخزون أو حسابات غير مفسرة، وموظف يقدر يبيع ويستلم ويجرد لوحده.", null, true),
        new("go-no-go", "قرار الاعتماد النهائي Go / No-Go", "اعتماد المالك بعد اكتمال كل البنود، مع معرفة خطة الرجوع ووقت التوقف المتفق عليه.", null, true),
    ];

    public async Task<FieldAcceptanceResponse> GetAsync(CancellationToken cancellationToken = default)
    {
        Require("platform.acceptance.view");
        return await GetCoreAsync(cancellationToken);
    }

    private async Task<FieldAcceptanceResponse> GetCoreAsync(CancellationToken cancellationToken)
    {
        var installation = await RequireInstallationAsync(cancellationToken);
        var attestations = await db.FieldAcceptanceAttestations.AsNoTracking()
            .Where(x => x.PlatformInstallationId == installation.Id)
            .ToDictionaryAsync(x => x.ItemCode, StringComparer.Ordinal, cancellationToken);
        var backup = backupReader.Read();
        var legacy = await legacyReader.ReadReportingSnapshotAsync(cancellationToken);
        var now = clock.UtcNow;
        var businessDate = calendar.GetBusinessDate(now);
        var staleHours = Math.Clamp(configuration.GetValue("Platform:BackupStaleHours", 36), 1, 24 * 30);
        var backupFresh = backup.FinishedAtUtc.HasValue && now - backup.FinishedAtUtc.Value <= TimeSpan.FromHours(staleHours);
        var backupStatus = backup.State == "Succeeded" && backup.OffsiteConfigured && backupFresh ? "Pass"
            : backup.State == "Failed" || (backup.IsReadable && backup.State == "Succeeded" && (!backup.OffsiteConfigured || !backupFresh)) ? "Fail" : "Unknown";
        var backupEvidence = backup.MessageAr + (backup.FinishedAtUtc.HasValue ? $" آخر انتهاء مسجل: {backup.FinishedAtUtc.Value:yyyy-MM-dd HH:mm} UTC." : string.Empty)
            + (backup.State == "Succeeded" && !backupFresh ? $" النسخة أقدم من {staleHours} ساعة." : string.Empty);

        var activeOwners = await (from userRole in db.UserRoles.AsNoTracking()
            join role in db.Roles.AsNoTracking() on userRole.RoleId equals role.Id
            join user in db.UserAccounts.AsNoTracking() on userRole.UserAccountId equals user.Id
            where role.Code == "OWNER" && role.IsActive && user.Status == AccountStatus.Active
            select user.Id).Distinct().CountAsync(cancellationToken);
        var mustChange = await db.UserCredentials.AsNoTracking().CountAsync(x => x.MustChangeOnNextLogin, cancellationToken);
        var overrides = await db.UserPermissionOverrides.AsNoTracking().CountAsync(cancellationToken);
        var customRoles = await db.Roles.AsNoTracking().CountAsync(x => !x.IsSystemRole && x.IsActive, cancellationToken);
        var sensitiveCodes = new[] { "sales.return.others", "identity.permissions.assign", "settings.admin.manage", "reports.export.sensitive", "cash.owner-capital.manage", "legacy.cutover.authorize", "duplicates.merge", "platform.acceptance.manage", "reports.owner-alerts.view" };
        var sensitiveRoleHolders = await (from rp in db.RolePermissions.AsNoTracking()
            join permission in db.Permissions.AsNoTracking() on rp.PermissionId equals permission.Id
            join role in db.Roles.AsNoTracking() on rp.RoleId equals role.Id
            join userRole in db.UserRoles.AsNoTracking() on role.Id equals userRole.RoleId
            join user in db.UserAccounts.AsNoTracking() on userRole.UserAccountId equals user.Id
            where sensitiveCodes.Contains(permission.Code) && permission.IsActive && role.IsActive && user.Status == AccountStatus.Active
            select user.Id).Distinct().CountAsync(cancellationToken);
        var sensitiveDirectHolders = await (from item in db.UserPermissionOverrides.AsNoTracking()
            join permission in db.Permissions.AsNoTracking() on item.PermissionId equals permission.Id
            join user in db.UserAccounts.AsNoTracking() on item.UserAccountId equals user.Id
            where sensitiveCodes.Contains(permission.Code) && permission.IsActive && item.IsGranted && user.Status == AccountStatus.Active
            select user.Id).Distinct().CountAsync(cancellationToken);

        var legacyEvidence = $"وضع النقل: {legacy.Mode}. آخر تحديث ناجح: {(legacy.LastSuccessfulRefreshUtc?.ToString("yyyy-MM-dd HH:mm") ?? "غير مسجل")} UTC. "
            + $"أحدث محاولة: {legacy.LatestRefreshStatus ?? "غير مسجلة"}{(legacy.LatestRefreshFailureCode is null ? string.Empty : $" ({legacy.LatestRefreshFailureCode})")}. "
            + $"خط الأساس الحالي: {(legacy.HasCurrentBaseline ? "موجود" : "غير موجود")}، قراءة فقط موثقة: {(legacy.CurrentBaselineReadOnlyVerified ? "نعم" : "لا")}، "
            + $"بنود مالية محتاجة مراجعة: {legacy.FinancialItemsNeedingReview}. الدليل ده لا يغني عن مطابقة عينات نسختك الحقيقية وتوقيعها.";
        var roleEvidence = $"مالكون نشطون: {activeOwners}. مستخدمون لازم يغيروا كلمة المرور: {mustChange}. تجاوزات صلاحيات مباشرة: {overrides}. أدوار خاصة نشطة: {customRoles}. "
            + $"أشخاص عندهم صلاحيات حساسة من دور: {sensitiveRoleHolders}، ومنح مباشر حساس: {sensitiveDirectHolders}. راجع الأسماء نفسها قبل التوقيع.";

        var automated = new Dictionary<string, (string Status, string Evidence)>(StringComparer.Ordinal)
        {
            ["database-business-time"] = (calendar.TimeZoneId == "Africa/Cairo" ? "Pass" : "Fail",
                $"قاعدة البيانات متصلة. المنطقة المضبوطة: {calendar.TimeZoneId}. تاريخ الشغل الحالي: {businessDate:yyyy-MM-dd}."),
            ["backup-offsite"] = (backupStatus, backupEvidence),
            ["legacy-rehearsal"] = ("ManualPending", legacyEvidence),
            ["role-review"] = (activeOwners == 0 ? "Fail" : "ManualPending", roleEvidence),
        };

        var items = Definitions.Select(definition =>
        {
            attestations.TryGetValue(definition.Code, out var attestation);
            var (status, evidence) = automated.TryGetValue(definition.Code, out var auto)
                ? auto
                : ("ManualPending", "البند ده ميداني على جهاز الصيدلية أو نسختها الحقيقية؛ النظام لا يدّعي إنه اتعمل من نفسه.");
            if (definition.RequiresAttestation && attestation is not null && status != "Fail")
            {
                status = attestation.Result switch { "Passed" => "Pass", "Failed" => "Fail", _ => "ManualPending" };
                evidence += $" آخر اعتماد مسجل: {attestation.Result} في {attestation.AttestedAtUtc:yyyy-MM-dd HH:mm} UTC.";
            }
            return new FieldAcceptanceItemResponse(definition.Code, definition.Title, definition.Description, status, evidence,
                definition.Href, definition.RequiresAttestation, attestation?.Result, attestation?.Note,
                attestation?.AttestedByUserId, attestation?.AttestedAtUtc);
        }).ToList();

        var passed = items.Count(x => x.Status == "Pass");
        var failed = items.Count(x => x.Status == "Fail");
        var unknown = items.Count(x => x.Status == "Unknown");
        var pending = items.Count(x => x.Status == "ManualPending");
        var go = passed == items.Count;
        return new FieldAcceptanceResponse(businessDate, calendar.TimeZoneId, go ? "Go" : "NoGo",
            go ? "كل بنود القبول مكتملة؛ القرار Go." : "لسه No-Go: لا تعتمد النظام اعتماد كامل قبل إكمال البنود الناقصة أو الفاشلة.",
            passed, failed, unknown, pending, backup, items);
    }

    public async Task<FieldAcceptanceResponse> AttestAsync(string itemCode, FieldAcceptanceAttestationRequest request, CancellationToken cancellationToken = default)
    {
        Require("platform.acceptance.manage");
        var definition = Definitions.SingleOrDefault(x => x.Code == itemCode)
            ?? throw new ApplicationNotFoundException("بند القبول غير موجود.");
        if (!definition.RequiresAttestation)
            throw new ApplicationConflictException("البند ده دليله آلي من النظام ولا يقبل اعتمادًا يدويًا يخفي حالته الحقيقية.");
        var result = request.Result.Trim();
        if (result is not ("Passed" or "Failed" or "Pending"))
            throw new ApplicationValidationException(new Dictionary<string, string[]> { ["result"] = ["اختر ناجح أو فاشل أو لسه منتظر."] });
        if (result != "Pending" && string.IsNullOrWhiteSpace(request.Note))
            throw new ApplicationValidationException(new Dictionary<string, string[]> { ["note"] = ["اكتب ملحوظة قصيرة: جربت إيه والنتيجة كانت إيه."] });
        var installation = await RequireInstallationAsync(cancellationToken);
        await using var tx = await db.Database.BeginTransactionAsync(cancellationToken);
        await db.Database.ExecuteSqlInterpolatedAsync($"SELECT pg_advisory_xact_lock(hashtextextended({$"field-acceptance:{installation.Id:N}:{itemCode}"}, 0))", cancellationToken);
        var existing = await db.FieldAcceptanceAttestations.SingleOrDefaultAsync(
            x => x.PlatformInstallationId == installation.Id && x.ItemCode == itemCode, cancellationToken);
        var before = existing is null ? null : AuditEvidence.Fields(("result", existing.Result), ("note", existing.Note));
        var now = clock.UtcNow;
        if (existing is null)
        {
            existing = new FieldAcceptanceAttestation
            {
                Id = Guid.NewGuid(), PlatformInstallationId = installation.Id, ItemCode = itemCode,
                Result = result, Note = Clean(request.Note), AttestedByUserId = currentUser.UserId!.Value,
                AttestedAtUtc = now, UpdatedAtUtc = now
            };
            db.FieldAcceptanceAttestations.Add(existing);
        }
        else
        {
            existing.Result = result;
            existing.Note = Clean(request.Note);
            existing.AttestedByUserId = currentUser.UserId!.Value;
            existing.AttestedAtUtc = now;
            existing.UpdatedAtUtc = now;
        }
        audit.Record(new AuditEventData("FIELD_ACCEPTANCE_ATTESTED", "platform", "field_acceptance_attest", "SUCCESS",
            ActorUserId: currentUser.UserId, ResourceType: "field_acceptance_item", ResourceId: itemCode,
            Reason: existing.Note, Before: before,
            After: AuditEvidence.Fields(("result", result), ("note", existing.Note))));
        await db.SaveChangesAsync(cancellationToken);
        await tx.CommitAsync(cancellationToken);
        return await GetCoreAsync(cancellationToken);
    }

    private async Task<PlatformInstallation> RequireInstallationAsync(CancellationToken ct)
    {
        var rows = await db.PlatformInstallations.AsNoTracking().OrderBy(x => x.Id).Take(2).ToListAsync(ct);
        if (rows.Count != 1) throw new ApplicationDataIntegrityException("بيانات تثبيت النظام غير مكتملة أو مكررة.");
        return rows[0];
    }

    private void Require(string permission)
    {
        if (!currentUser.HasPermission(permission)) throw new ApplicationForbiddenException();
    }
    private static string? Clean(string? value) => string.IsNullOrWhiteSpace(value) ? null : value.Trim();
}
