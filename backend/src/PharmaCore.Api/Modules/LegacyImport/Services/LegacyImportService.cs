using System.Globalization;
using System.IO;
using System.Text.RegularExpressions;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using PharmaCore.Api.Common.Auditing;
using PharmaCore.Api.Common.Exceptions;
using PharmaCore.Api.Common.Pagination;
using PharmaCore.Api.Common.Time;
using PharmaCore.Api.Infrastructure.Database;
using PharmaCore.Api.Modules.Identity.Interfaces;
using PharmaCore.Api.Modules.LegacyImport.DTOs;
using PharmaCore.Api.Modules.LegacyImport.Entities;
using PharmaCore.Api.Modules.LegacyImport.Interfaces;

namespace PharmaCore.Api.Modules.LegacyImport.Services;

public sealed class LegacyImportService(
    PharmaCoreDbContext db,
    ICurrentUserContext user,
    IAuditService audit,
    IClock clock,
    ILegacySourceReader sourceReader,
    IOptions<LegacyImportOptions> options) : ILegacyImportService
{
    public Task<IReadOnlyList<LegacyBackupResponse>> GetBackupsAsync(CancellationToken cancellationToken = default)
    {
        Require("legacy.staging.view");
        var root = GetBackupDirectory();
        if (!Directory.Exists(root)) return Task.FromResult<IReadOnlyList<LegacyBackupResponse>>([]);
        var backups = Directory.EnumerateFiles(root, "*.bak", SearchOption.TopDirectoryOnly)
            .Select(path => new FileInfo(path))
            .OrderByDescending(file => file.LastWriteTimeUtc)
            .Select(file => new LegacyBackupResponse(file.Name, file.Length, new DateTimeOffset(file.LastWriteTimeUtc, TimeSpan.Zero)))
            .ToList();
        return Task.FromResult<IReadOnlyList<LegacyBackupResponse>>(backups);
    }

    public async Task<LegacyBackupResponse> UploadBackupAsync(IFormFile file, CancellationToken cancellationToken = default)
    {
        Require("legacy.import.initiate");
        if (file is null || file.Length <= 0) throw new ApplicationValidationException(new Dictionary<string, string[]> { ["file"] = ["اختار ملف backup صالح وغير فاضي."] });
        var maxBytes = options.Value.MaxUploadBytes;
        if (maxBytes <= 0 || file.Length > maxBytes) throw new ApplicationValidationException(new Dictionary<string, string[]> { ["file"] = [$"حجم ملف النسخة أكبر من الحد المسموح ({maxBytes / 1024 / 1024:N0} MB)."] });
        var originalName = Path.GetFileName(file.FileName ?? string.Empty);
        if (string.IsNullOrWhiteSpace(originalName) || !originalName.EndsWith(".bak", StringComparison.OrdinalIgnoreCase) || Regex.IsMatch(originalName, "[<>:\"|?*]"))
            throw new ApplicationValidationException(new Dictionary<string, string[]> { ["file"] = ["اختار ملف SQL Server بصيغة .bak واسمه يكون آمن."] });

        var root = GetBackupDirectory();
        Directory.CreateDirectory(root);
        var driveRoot = Path.GetPathRoot(root);
        if (driveRoot is null || !new DriveInfo(driveRoot).IsReady || new DriveInfo(driveRoot).AvailableFreeSpace < file.Length)
            throw new ApplicationValidationException(new Dictionary<string, string[]> { ["file"] = ["المساحة المتاحة على جهاز الـ API مش كفاية لحفظ النسخة."] });

        var stem = Regex.Replace(Path.GetFileNameWithoutExtension(originalName), @"[^\p{L}\p{N}_-]", "-").Trim('-');
        if (string.IsNullOrWhiteSpace(stem)) stem = "legacy-backup";
        stem = stem.Length > 80 ? stem[..80] : stem;
        var storedName = $"{stem}-{Guid.NewGuid():N}.bak";
        var destination = Path.Combine(root, storedName);
        var partial = destination + ".uploading";
        try
        {
            await using (var input = file.OpenReadStream())
            await using (var output = new FileStream(partial, FileMode.CreateNew, FileAccess.Write, FileShare.None, 1024 * 1024, FileOptions.Asynchronous | FileOptions.SequentialScan))
            {
                await input.CopyToAsync(output, cancellationToken);
            }
            var saved = new FileInfo(partial);
            if (saved.Length <= 0 || saved.Length > maxBytes) throw new ApplicationValidationException(new Dictionary<string, string[]> { ["file"] = ["النسخة المرفوعة أكبر من الحد المسموح أو غير صالحة."] });
            File.Move(partial, destination, overwrite: false);
            return new LegacyBackupResponse(storedName, saved.Length, new DateTimeOffset(File.GetLastWriteTimeUtc(destination), TimeSpan.Zero), originalName);
        }
        catch (IOException)
        {
            throw new ApplicationValidationException(new Dictionary<string, string[]> { ["file"] = ["تعذر حفظ النسخة؛ راجع المساحة وصلاحيات مجلد الاستيراد."] });
        }
        finally
        {
            if (File.Exists(partial)) File.Delete(partial);
        }
    }

    public async Task<LegacyImportRunResponse> RefreshAsync(RefreshLegacyBackupRequest request, CancellationToken cancellationToken = default)
    {
        Require("legacy.import.initiate");
        var backupPath = ResolveBackupPath(request.BackupFileName);
        var source = await sourceReader.ReadBackupAsync(backupPath, cancellationToken);
        var now = clock.UtcNow;
        var mappingVersion = Clean(request.MappingVersion) ?? "legacy-products-inventory-v1";

        await using var transaction = await db.Database.BeginTransactionAsync(cancellationToken);
        // Serialize the whole source lineage. Different fingerprints must not calculate
        // their baselines concurrently or allow an older backup to overwrite a newer one.
        var lockKey = source.SourceLineageId;
        await db.Database.ExecuteSqlInterpolatedAsync($"SELECT pg_advisory_xact_lock(hashtextextended({lockKey}, 0));", cancellationToken);
        var existing = await db.LegacyImportSourceSnapshots.AsNoTracking().Include(item => item.Run).SingleOrDefaultAsync(item => item.SourceLineageId == source.SourceLineageId && item.BackupFingerprint == source.BackupFingerprint, cancellationToken);
        if (existing is not null)
        {
            if (!string.Equals(existing.Run.MappingVersion, mappingVersion, StringComparison.Ordinal))
                throw new ApplicationConflictException("النسخة دي اتفحصت بإصدار mapping مختلف؛ استخدم إصدارًا جديدًا للمصدر بدل تغيير نتيجة snapshot ثابتة.");
            await transaction.CommitAsync(cancellationToken);
            return Map(existing.Run, source.BackupFingerprint, true);
        }

        var currentBaseline = await db.LegacyImportSourceSnapshots.Where(item => item.SourceLineageId == source.SourceLineageId && item.IsCurrentBaseline).SingleOrDefaultAsync(cancellationToken);
        var comparisonBaseline = currentBaseline is not null
            ? currentBaseline
            : await db.LegacyImportSourceSnapshots.AsNoTracking().Where(item => item.SourceLineageId == source.SourceLineageId)
                .OrderByDescending(item => item.BackupStartedAtUtc.HasValue).ThenByDescending(item => item.BackupStartedAtUtc).ThenByDescending(item => item.CapturedAtUtc).FirstOrDefaultAsync(cancellationToken);
        if (comparisonBaseline?.BackupStartedAtUtc is not null && source.BackupStartedAtUtc is not null && source.BackupStartedAtUtc == comparisonBaseline.BackupStartedAtUtc && !string.Equals(source.BackupFingerprint, comparisonBaseline.BackupFingerprint, StringComparison.Ordinal))
            throw new ApplicationConflictException("النسخة لها نفس وقت إنشاء النسخة الحالية لكن fingerprint مختلف؛ تم إيقافها للمراجعة بدل تغيير baseline بشكل ملتبس.");
        var isCurrentBaseline = ShouldBecomeBaseline(comparisonBaseline is not null, source.BackupStartedAtUtc, comparisonBaseline?.BackupStartedAtUtc);
        if (isCurrentBaseline && currentBaseline is not null) currentBaseline.IsCurrentBaseline = false;
        var previousProducts = comparisonBaseline is null ? new Dictionary<string, LegacyProductObservation>() : await db.LegacyProductObservations.AsNoTracking().Where(item => item.SourceSnapshotId == comparisonBaseline.Id).ToDictionaryAsync(item => item.SourceRecordId, StringComparer.Ordinal, cancellationToken);
        var previousInventory = comparisonBaseline is null ? new Dictionary<string, LegacyInventoryObservation>() : await db.LegacyInventoryObservations.AsNoTracking().Where(item => item.SourceSnapshotId == comparisonBaseline.Id).ToDictionaryAsync(item => item.SourceRecordId, StringComparer.Ordinal, cancellationToken);

        var run = new LegacyImportRun
        {
            Id = Guid.NewGuid(), BackupFileName = source.BackupFileName, SourceLineageId = source.SourceLineageId,
            SourceDatabaseName = source.SourceDatabaseName, BackupFingerprint = source.BackupFingerprint, MappingVersion = mappingVersion,
            Status = LegacyImportRunStatus.Processing, CreatedByUserId = user.UserId, StartedAtUtc = now, UpdatedAtUtc = now
        };
        var snapshot = new LegacyImportSourceSnapshot
        {
            Id = Guid.NewGuid(), RunId = run.Id, SourceLineageId = source.SourceLineageId, SourceDatabaseName = source.SourceDatabaseName,
            BackupFileName = source.BackupFileName, BackupFingerprint = source.BackupFingerprint, AnalysisDatabaseName = source.AnalysisDatabaseName,
            SchemaFingerprint = source.SchemaFingerprint, IsReadOnlyVerified = source.IsReadOnlyVerified, BackupSetPosition = source.BackupSetPosition, BackupStartedAtUtc = source.BackupStartedAtUtc,
            IsCurrentBaseline = isCurrentBaseline,
            CapturedAtUtc = now, Run = run
        };
        run.Snapshot = snapshot;
        db.LegacyImportRuns.Add(run);
        db.LegacyImportSourceSnapshots.Add(snapshot);

        var products = BuildProductObservations(source.Products, snapshot.Id, previousProducts, now);
        var inventory = BuildInventoryObservations(source.Inventory, snapshot.Id, previousInventory, now);
        var productReviewKeys = products.Where(item => item.ChangeKind == LegacyImportChangeKind.NeedsReview).Select(item => item.SourceRecordId).ToHashSet(StringComparer.Ordinal);
        MarkAmbiguousBarcodes(products, productReviewKeys);
        var changes = BuildChanges(run.Id, products, inventory, previousProducts, previousInventory, now);
        var productSourceIds = products.Select(row => row.SourceRecordId).ToHashSet(StringComparer.Ordinal);
        var mappings = productSourceIds.Count == 0
            ? new List<LegacyProductMapping>()
            : await db.LegacyProductMappings.Where(item => item.SourceLineageId == source.SourceLineageId && productSourceIds.Contains(item.SourceRecordId)).ToListAsync(cancellationToken);
        var mappingsByKey = mappings.ToDictionary(item => item.SourceRecordId, StringComparer.Ordinal);
        foreach (var product in products)
        {
            var isNewMapping = false;
            if (!mappingsByKey.TryGetValue(product.SourceRecordId, out var mapping))
            {
                mapping = new LegacyProductMapping { Id = Guid.NewGuid(), SourceLineageId = source.SourceLineageId, SourceTable = "Products", SourceRecordId = product.SourceRecordId, CreatedAtUtc = now, UpdatedAtUtc = now };
                db.LegacyProductMappings.Add(mapping);
                isNewMapping = true;
            }
            if (isCurrentBaseline || isNewMapping)
            {
                mapping.Status = product.ChangeKind == LegacyImportChangeKind.NeedsReview ? LegacyMappingStatus.Ambiguous : LegacyMappingStatus.PendingReview;
                mapping.CurrentFingerprint = product.RowFingerprint;
                mapping.LastObservedSnapshotId = snapshot.Id;
                mapping.UpdatedAtUtc = now;
            }
        }

        db.LegacyProductObservations.AddRange(products);
        db.LegacyInventoryObservations.AddRange(inventory);
        db.LegacyImportChanges.AddRange(changes);
        run.ProductRowCount = products.Count;
        run.InventoryRowCount = inventory.Count;
        run.NewCount = changes.Count(item => item.ChangeKind == LegacyImportChangeKind.New);
        run.ChangedCount = changes.Count(item => item.ChangeKind == LegacyImportChangeKind.Changed);
        run.UnchangedCount = changes.Count(item => item.ChangeKind == LegacyImportChangeKind.Unchanged);
        run.ReviewCount = changes.Count(item => item.ChangeKind == LegacyImportChangeKind.NeedsReview);
        run.MissingCount = changes.Count(item => item.ChangeKind == LegacyImportChangeKind.MissingFromLatestSnapshot);
        run.Status = LegacyImportRunStatus.Completed;
        run.CompletedAtUtc = clock.UtcNow;
        run.UpdatedAtUtc = run.CompletedAtUtc.Value;
        audit.Record(new AuditEventData("LEGACY_IMPORT_REFRESHED", "legacy-import", "backup_refresh", "SUCCESS", ResourceType: "legacy_import_run", ResourceId: run.Id.ToString(), Reason: "Repeated backup refresh; staging only", After: AuditEvidence.Fields(("backupFileName", source.BackupFileName), ("snapshotFingerprint", source.BackupFingerprint), ("productRows", run.ProductRowCount), ("inventoryRows", run.InventoryRowCount), ("reviewCount", run.ReviewCount))));
        await db.SaveChangesAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);
        return Map(run, source.BackupFingerprint, false);
    }

    public async Task<LegacyImportRunResponse> GetLatestRunAsync(CancellationToken cancellationToken = default)
    {
        Require("legacy.staging.view");
        var run = await db.LegacyImportRuns.AsNoTracking().Include(item => item.Snapshot).Where(item => item.Snapshot.IsCurrentBaseline).OrderByDescending(item => item.Snapshot.BackupStartedAtUtc).ThenByDescending(item => item.Snapshot.CapturedAtUtc).FirstOrDefaultAsync(cancellationToken)
            ?? await db.LegacyImportRuns.AsNoTracking().Include(item => item.Snapshot).OrderByDescending(item => item.StartedAtUtc).FirstOrDefaultAsync(cancellationToken)
            ?? throw new ApplicationNotFoundException("لسه مفيش نسخة احتياطية اتفحصت.");
        return Map(run, run.BackupFingerprint, false);
    }

    public async Task<PagedResult<LegacyImportChangeResponse>> GetChangesAsync(Guid runId, QueryLegacyImportChangesRequest request, CancellationToken cancellationToken = default)
    {
        Require("legacy.staging.view");
        var page = new PageRequest(request.Page, request.PageSize);
        var query = db.LegacyImportChanges.AsNoTracking().Where(item => item.RunId == runId);
        var domain = Clean(request.Domain);
        var kind = Clean(request.ChangeKind);
        if (domain is not null) query = query.Where(item => item.Domain == domain);
        if (kind is not null && Enum.TryParse<LegacyImportChangeKind>(kind, true, out var parsed)) query = query.Where(item => item.ChangeKind == parsed);
        var total = await query.CountAsync(cancellationToken);
        var items = await query.OrderByDescending(item => item.ChangeKind == LegacyImportChangeKind.NeedsReview).ThenBy(item => item.Domain).ThenBy(item => item.SourceRecordId).Skip(page.Skip).Take(page.PageSize).ToListAsync(cancellationToken);
        return new PagedResult<LegacyImportChangeResponse>(items.Select(Map).ToList(), page.Page, page.PageSize, total);
    }

    private List<LegacyProductObservation> BuildProductObservations(IReadOnlyList<LegacyProductSourceRow> rows, Guid snapshotId, IReadOnlyDictionary<string, LegacyProductObservation> previous, DateTimeOffset now)
        => rows.Select(row => new LegacyProductObservation
        {
            Id = Guid.NewGuid(), SourceSnapshotId = snapshotId, SourceRecordId = row.SourceRecordId, CanonicalSourceKeyJson = row.CanonicalSourceKeyJson,
            RowFingerprint = row.RowFingerprint, NameAr = row.NameAr, NameEn = row.NameEn, ScientificName = row.ScientificName, ProductCode = row.ProductCode,
            FastCode = row.FastCode, InternalCode = row.InternalCode, Barcode = row.Barcode, CompanyId = row.CompanyId, GroupId = row.GroupId,
            DescriptionId = row.DescriptionId, SiteId = row.SiteId, Unit1Raw = row.Unit1Raw, Unit2Raw = row.Unit2Raw, Unit3Raw = row.Unit3Raw,
            Unit1Part2Raw = row.Unit1Part2Raw, Unit1Part3Raw = row.Unit1Part3Raw, SaleUnitRaw = row.SaleUnitRaw, SellPriceText = row.SellPriceText,
            BuyPriceText = row.BuyPriceText, TaxPriceText = row.TaxPriceText, ActiveRaw = row.ActiveRaw, DeletedRaw = row.DeletedRaw,
            HasExpiryRaw = row.HasExpiryRaw, ReviewReason = string.IsNullOrWhiteSpace(row.NameAr) && string.IsNullOrWhiteSpace(row.NameEn) ? "MissingProductName" : string.Empty,
            ChangeKind = GetKind(row.RowFingerprint, previous.TryGetValue(row.SourceRecordId, out var old) ? old.RowFingerprint : null, string.IsNullOrWhiteSpace(row.NameAr) && string.IsNullOrWhiteSpace(row.NameEn)), CreatedAtUtc = now
        }).ToList();

    private List<LegacyInventoryObservation> BuildInventoryObservations(IReadOnlyList<LegacyInventorySourceRow> rows, Guid snapshotId, IReadOnlyDictionary<string, LegacyInventoryObservation> previous, DateTimeOffset now)
        => rows.Select(row =>
        {
            var review = string.IsNullOrWhiteSpace(row.RawQuantityText) || !decimal.TryParse(row.RawQuantityText, NumberStyles.Float, CultureInfo.InvariantCulture, out _)
                ? "InvalidQuantity" : string.Empty;
            return new LegacyInventoryObservation
            {
                Id = Guid.NewGuid(), SourceSnapshotId = snapshotId, SourceRecordId = row.SourceRecordId, CanonicalSourceKeyJson = row.CanonicalSourceKeyJson,
                RowFingerprint = row.RowFingerprint, LegacyStoreId = row.LegacyStoreId, LegacyProductId = row.LegacyProductId, LegacyCounterId = row.LegacyCounterId,
                LegacyVendorId = row.LegacyVendorId, RawQuantityText = row.RawQuantityText, RawBuyPriceText = row.RawBuyPriceText, RawSellPriceText = row.RawSellPriceText,
                RawTaxPriceText = row.RawTaxPriceText, RawExpiryText = row.RawExpiryText, RawInsertDateText = row.RawInsertDateText, RawUpdateDateText = row.RawUpdateDateText,
                ReviewReason = review, ChangeKind = GetKind(row.RowFingerprint, previous.TryGetValue(row.SourceRecordId, out var old) ? old.RowFingerprint : null, review.Length > 0), CreatedAtUtc = now
            };
        }).ToList();

    private static void MarkAmbiguousBarcodes(List<LegacyProductObservation> products, HashSet<string> reviewKeys)
    {
        foreach (var group in products.Where(item => !string.IsNullOrWhiteSpace(item.Barcode)).GroupBy(item => item.Barcode!.Trim(), StringComparer.OrdinalIgnoreCase).Where(group => group.Count() > 1))
            foreach (var product in group)
            {
                product.ReviewReason = string.IsNullOrWhiteSpace(product.ReviewReason) ? "AmbiguousBarcode" : product.ReviewReason + ";AmbiguousBarcode";
                product.ChangeKind = LegacyImportChangeKind.NeedsReview;
                reviewKeys.Add(product.SourceRecordId);
            }
    }

    private static List<LegacyImportChange> BuildChanges(Guid runId, List<LegacyProductObservation> products, List<LegacyInventoryObservation> inventory, IReadOnlyDictionary<string, LegacyProductObservation> previousProducts, IReadOnlyDictionary<string, LegacyInventoryObservation> previousInventory, DateTimeOffset now)
    {
        var currentProductIds = products.Select(item => item.SourceRecordId).ToHashSet(StringComparer.Ordinal);
        var currentInventoryIds = inventory.Select(item => item.SourceRecordId).ToHashSet(StringComparer.Ordinal);
        var changes = products.Select(item => new LegacyImportChange { Id = Guid.NewGuid(), RunId = runId, Domain = "ProductsCatalog", SourceTable = item.SourceTable, SourceRecordId = item.SourceRecordId, DisplayName = item.NameAr ?? item.NameEn, ChangeKind = item.ChangeKind, PreviousFingerprint = previousProducts.TryGetValue(item.SourceRecordId, out var old) ? old.RowFingerprint : null, CurrentFingerprint = item.RowFingerprint, ReviewReason = item.ReviewReason, CreatedAtUtc = now }).ToList();
        changes.AddRange(inventory.Select(item => new LegacyImportChange { Id = Guid.NewGuid(), RunId = runId, Domain = "Inventory", SourceTable = item.SourceTable, SourceRecordId = item.SourceRecordId, ChangeKind = item.ChangeKind, PreviousFingerprint = previousInventory.TryGetValue(item.SourceRecordId, out var old) ? old.RowFingerprint : null, CurrentFingerprint = item.RowFingerprint, ReviewReason = item.ReviewReason, CreatedAtUtc = now }));
        changes.AddRange(previousProducts.Where(item => !currentProductIds.Contains(item.Key)).Select(item => new LegacyImportChange { Id = Guid.NewGuid(), RunId = runId, Domain = "ProductsCatalog", SourceTable = item.Value.SourceTable, SourceRecordId = item.Key, DisplayName = item.Value.NameAr ?? item.Value.NameEn, ChangeKind = LegacyImportChangeKind.MissingFromLatestSnapshot, PreviousFingerprint = item.Value.RowFingerprint, ReviewReason = "MissingFromLatestSnapshot", CreatedAtUtc = now }));
        changes.AddRange(previousInventory.Where(item => !currentInventoryIds.Contains(item.Key)).Select(item => new LegacyImportChange { Id = Guid.NewGuid(), RunId = runId, Domain = "Inventory", SourceTable = item.Value.SourceTable, SourceRecordId = item.Key, ChangeKind = LegacyImportChangeKind.MissingFromLatestSnapshot, PreviousFingerprint = item.Value.RowFingerprint, ReviewReason = "MissingFromLatestSnapshot", CreatedAtUtc = now }));
        return changes;
    }

    private static bool ShouldBecomeBaseline(bool hasBaseline, DateTimeOffset? candidate, DateTimeOffset? baseline)
        => !hasBaseline || baseline is null ? candidate is not null || !hasBaseline : candidate is not null && candidate > baseline;
    private static LegacyImportChangeKind GetKind(string current, string? previous, bool needsReview) => needsReview ? LegacyImportChangeKind.NeedsReview : previous is null ? LegacyImportChangeKind.New : string.Equals(current, previous, StringComparison.Ordinal) ? LegacyImportChangeKind.Unchanged : LegacyImportChangeKind.Changed;
    private LegacyImportRunResponse Map(LegacyImportRun run, string fingerprint, bool alreadyProcessed) => new(run.Id, run.Status.ToString(), run.BackupFileName, run.SourceDatabaseName, fingerprint, run.Snapshot?.BackupSetPosition ?? 0, run.Snapshot?.BackupStartedAtUtc, run.Snapshot?.CapturedAtUtc ?? run.StartedAtUtc, run.Snapshot?.IsCurrentBaseline ?? false, run.MappingVersion, run.ProductRowCount, run.InventoryRowCount, run.NewCount, run.ChangedCount, run.UnchangedCount, run.ReviewCount, run.MissingCount, run.StartedAtUtc, run.CompletedAtUtc, run.FailureReason, alreadyProcessed);
    private static LegacyImportChangeResponse Map(LegacyImportChange item) => new(item.Id, item.Domain, item.SourceTable, item.SourceRecordId, item.DisplayName, item.ChangeKind.ToString(), item.PreviousFingerprint, item.CurrentFingerprint, item.ReviewReason, item.CreatedAtUtc);
    private void Require(string permission) { if (!user.HasPermission(permission)) throw new ApplicationForbiddenException(); }
    private string GetBackupDirectory() => Path.GetFullPath(options.Value.BackupDirectory);
    private string ResolveBackupPath(string name)
    {
        var clean = Clean(name);
        if (clean is null || !string.Equals(Path.GetFileName(clean), clean, StringComparison.Ordinal) || !clean.EndsWith(".bak", StringComparison.OrdinalIgnoreCase) || Regex.IsMatch(clean, "[<>:\"|?*]")) throw new ApplicationValidationException(new Dictionary<string, string[]> { ["backupFileName"] = ["اختار ملف .bak من مجلد النسخ الاحتياطية المسموح فقط."] });
        var root = GetBackupDirectory();
        var full = Path.GetFullPath(Path.Combine(root, clean));
        if (!full.StartsWith(root.TrimEnd(Path.DirectorySeparatorChar) + Path.DirectorySeparatorChar, StringComparison.OrdinalIgnoreCase) || !File.Exists(full)) throw new ApplicationNotFoundException("ملف النسخة الاحتياطية غير موجود في مجلد الاستيراد المسموح.");
        return full;
    }
    private static string? Clean(string? value) => string.IsNullOrWhiteSpace(value) ? null : value.Trim();
}
