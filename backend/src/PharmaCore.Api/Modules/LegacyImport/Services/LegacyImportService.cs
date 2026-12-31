using System.Globalization;
using System.IO;
using System.Diagnostics;
using System.Data;
using System.Text.Json;
using System.Text.RegularExpressions;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using Npgsql;
using PharmaCore.Api.Common.Auditing;
using PharmaCore.Api.Common.Exceptions;
using PharmaCore.Api.Common.Pagination;
using PharmaCore.Api.Common.Time;
using PharmaCore.Api.Infrastructure.Database;
using PharmaCore.Api.Modules.Identity.Interfaces;
using PharmaCore.Api.Modules.LegacyImport.DTOs;
using PharmaCore.Api.Modules.LegacyImport.Entities;
using PharmaCore.Api.Modules.LegacyImport.Interfaces;
using PharmaCore.Api.Modules.ProductsCatalog.DTOs;
using PharmaCore.Api.Modules.ProductsCatalog.Entities;
using PharmaCore.Api.Modules.ProductsCatalog.Interfaces;

namespace PharmaCore.Api.Modules.LegacyImport.Services;

public sealed class LegacyImportService(
    PharmaCoreDbContext db,
    ICurrentUserContext user,
    IAuditService audit,
    IClock clock,
    ILegacySourceReader sourceReader,
    IOptions<LegacyImportOptions> options,
    IProductPackagingService packagingService) : ILegacyImportService
{
    public Task<IReadOnlyList<LegacyBackupResponse>> GetBackupsAsync(CancellationToken cancellationToken = default)
    {
        Require("legacy.staging.view");
        var root = GetBackupDirectory();
        if (!Directory.Exists(root)) return Task.FromResult<IReadOnlyList<LegacyBackupResponse>>([]);
        CleanupExpiredUploads(root);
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
        CleanupExpiredUploads(root);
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
        await using var transaction = await db.Database.BeginTransactionAsync(cancellationToken);
        await db.Database.ExecuteSqlRawAsync("SELECT pg_advisory_xact_lock(hashtextextended('pharmacore_legacy_snapshot_baseline', 0));", cancellationToken);
        var acceptedLineage = await db.LegacyImportSourceSnapshots.AsNoTracking().Where(item => item.IsCurrentBaseline)
            .OrderByDescending(item => item.CapturedAtUtc).Select(item => item.SourceLineageId).FirstOrDefaultAsync(cancellationToken);
        if (acceptedLineage is not null && !string.IsNullOrWhiteSpace(request.ExpectedSourceLineageId) && !string.Equals(acceptedLineage, request.ExpectedSourceLineageId, StringComparison.Ordinal))
            throw new ApplicationConflictException("هوية النسخة المتوقعة لا تطابق خط المصدر المقبول؛ لم يتم تغيير خط الأساس.");
        if (acceptedLineage is not null && !string.Equals(acceptedLineage, source.SourceLineageId, StringComparison.Ordinal))
            throw new ApplicationConflictException("النسخة من خط مصدر مختلف؛ لم يتم تغيير خط الأساس.");
        var now = clock.UtcNow;
        var mappingVersion = Clean(request.MappingVersion) ?? "legacy-products-operational-v2";

        // Serialize the whole source lineage. Different fingerprints must not calculate
        // their baselines concurrently or allow an older backup to overwrite a newer one.
        var lockKey = source.SourceLineageId;
        await db.Database.ExecuteSqlInterpolatedAsync($"SELECT pg_advisory_xact_lock(hashtextextended({lockKey}, 0));", cancellationToken);
        var existing = await db.LegacyImportSourceSnapshots.AsNoTracking().Include(item => item.Run).SingleOrDefaultAsync(item => item.SourceLineageId == source.SourceLineageId && item.BackupFingerprint == source.BackupFingerprint && item.BackupSetPosition == source.BackupSetPosition && item.MappingVersion == mappingVersion, cancellationToken);
        if (existing is not null)
        {
            var backfilled = false;
            // A newer importer may add source domains to an already captured fingerprint.
            // Backfill missing store evidence without creating another snapshot/run.
            if (source.Stores.Count > 0 && !await db.LegacyStoreObservations.AnyAsync(item => item.SourceSnapshotId == existing.Id, cancellationToken))
            {
                db.LegacyStoreObservations.AddRange(BuildStoreObservations(source.Stores, existing.Id, clock.UtcNow));
                backfilled = true;
            }
            var observedTables = await db.LegacyBusinessObservations.Where(item => item.SourceSnapshotId == existing.Id).Select(item => item.SourceTable).Distinct().ToListAsync(cancellationToken);
            if (backfilled) await db.SaveChangesAsync(cancellationToken);
            var businessCounts = await StageBusinessRowsAsync(source, existing.Id, null, null, observedTables.ToHashSet(StringComparer.Ordinal), clock.UtcNow, cancellationToken);
            await PersistCompleteArchiveAsync(existing.Id, source, now, cancellationToken);
            var existingRun = await db.LegacyImportRuns.Include(row => row.Snapshot).SingleAsync(row => row.Id == existing.Run.Id, cancellationToken);
            ApplyBusinessCounts(existingRun, businessCounts);
            SetArchiveCounts(existingRun, source);
            await db.SaveChangesAsync(cancellationToken);
            await transaction.CommitAsync(cancellationToken);
            return Map(existingRun, source.BackupFingerprint, true);
        }

        var currentBaseline = await db.LegacyImportSourceSnapshots.Where(item => item.SourceLineageId == source.SourceLineageId && item.IsCurrentBaseline).SingleOrDefaultAsync(cancellationToken);
        var comparisonBaseline = currentBaseline is not null
            ? currentBaseline
            : await db.LegacyImportSourceSnapshots.AsNoTracking().Where(item => item.SourceLineageId == source.SourceLineageId)
                .OrderByDescending(item => item.BackupStartedAtUtc.HasValue).ThenByDescending(item => item.BackupStartedAtUtc).ThenByDescending(item => item.CapturedAtUtc).FirstOrDefaultAsync(cancellationToken);
        if (comparisonBaseline?.BackupStartedAtUtc is not null && source.BackupStartedAtUtc is not null && source.BackupStartedAtUtc == comparisonBaseline.BackupStartedAtUtc && !string.Equals(source.BackupFingerprint, comparisonBaseline.BackupFingerprint, StringComparison.Ordinal))
            throw new ApplicationConflictException("النسخة لها نفس وقت إنشاء النسخة الحالية لكن fingerprint مختلف؛ تم إيقافها للمراجعة بدل تغيير baseline بشكل ملتبس.");
        var isCurrentBaseline = comparisonBaseline is null || ShouldBecomeBaseline(true, source.BackupStartedAtUtc, comparisonBaseline.BackupStartedAtUtc);
        if (isCurrentBaseline && currentBaseline is not null) currentBaseline.IsCurrentBaseline = false;
        var previousProducts = comparisonBaseline is null ? new Dictionary<string, LegacyProductObservation>() : await db.LegacyProductObservations.AsNoTracking().Where(item => item.SourceSnapshotId == comparisonBaseline.Id).ToDictionaryAsync(item => item.SourceRecordId, StringComparer.Ordinal, cancellationToken);
        var previousInventory = comparisonBaseline is null ? new Dictionary<string, LegacyInventoryObservation>() : await db.LegacyInventoryObservations.AsNoTracking().Where(item => item.SourceSnapshotId == comparisonBaseline.Id).ToDictionaryAsync(item => item.SourceRecordId, StringComparer.Ordinal, cancellationToken);
        var previousBusinessRows = comparisonBaseline is null ? [] : await db.LegacyBusinessObservations.AsNoTracking().Where(item => item.SourceSnapshotId == comparisonBaseline.Id).Select(item => new PreviousBusinessRow(item.SourceTable, item.SourceRecordId, item.DisplayName, item.RowFingerprint)).ToListAsync(cancellationToken);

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
            MappingVersion = mappingVersion,
            SchemaFingerprint = source.SchemaFingerprint, IsReadOnlyVerified = source.IsReadOnlyVerified, BackupSetPosition = source.BackupSetPosition, BackupStartedAtUtc = source.BackupStartedAtUtc,
            IsCurrentBaseline = isCurrentBaseline,
            CapturedAtUtc = now, Run = run
        };
        run.Snapshot = snapshot;
        db.LegacyImportRuns.Add(run);
        db.LegacyImportSourceSnapshots.Add(snapshot);

        await SyncUnitReferenceCandidatesAsync(source, now, cancellationToken);

        var products = BuildProductObservations(source.Products, snapshot.Id, previousProducts, now);
        var inventory = BuildInventoryObservations(source.Inventory, snapshot.Id, previousInventory, now);
        var stores = BuildStoreObservations(source.Stores, snapshot.Id, now);
        var productReviewKeys = products.Where(item => item.ChangeKind == LegacyImportChangeKind.NeedsReview).Select(item => item.SourceRecordId).ToHashSet(StringComparer.Ordinal);
        MarkAmbiguousIdentifiers(products, productReviewKeys);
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
                if (mapping.TargetProductId is null)
                    mapping.Status = product.ChangeKind == LegacyImportChangeKind.NeedsReview ? LegacyMappingStatus.Ambiguous : LegacyMappingStatus.PendingReview;
                mapping.CurrentFingerprint = product.RowFingerprint;
                mapping.LastObservedSnapshotId = snapshot.Id;
                mapping.UpdatedAtUtc = now;
            }
        }

        run.ProductRowCount = products.Count;
        run.InventoryRowCount = inventory.Count;
        SetArchiveCounts(run, source);
        run.NewCount = changes.Count(item => item.ChangeKind == LegacyImportChangeKind.New);
        run.ChangedCount = changes.Count(item => item.ChangeKind == LegacyImportChangeKind.Changed);
        run.UnchangedCount = changes.Count(item => item.ChangeKind == LegacyImportChangeKind.Unchanged);
        run.ReviewCount = changes.Count(item => item.ChangeKind == LegacyImportChangeKind.NeedsReview);
        run.MissingCount = changes.Count(item => item.ChangeKind == LegacyImportChangeKind.MissingFromLatestSnapshot);
        // Persist principals before the dependent rows, then keep EF's tracker bounded.
        // All batches remain inside the transaction above and roll back together.
        await db.SaveChangesAsync(cancellationToken);
        foreach (var entry in db.ChangeTracker.Entries<LegacyProductMapping>().ToArray()) entry.State = EntityState.Detached;
        await SaveObservationBatchesAsync(products, cancellationToken);
        await SaveObservationBatchesAsync(inventory, cancellationToken);
        await SaveObservationBatchesAsync(stores, cancellationToken);
        await SaveObservationBatchesAsync(changes, cancellationToken);
        var stagedBusiness = await StageBusinessRowsAsync(source, snapshot.Id, run, previousBusinessRows, null, now, cancellationToken);
        ApplyBusinessCounts(run, stagedBusiness);
        run.Status = LegacyImportRunStatus.Completed;
        run.CompletedAtUtc = clock.UtcNow;
        run.UpdatedAtUtc = run.CompletedAtUtc.Value;
        audit.Record(new AuditEventData("LEGACY_IMPORT_REFRESHED", "legacy-import", "backup_refresh", "SUCCESS", ResourceType: "legacy_import_run", ResourceId: run.Id.ToString(), Reason: "Repeated backup refresh; staging only", After: AuditEvidence.Fields(("backupFileName", source.BackupFileName), ("snapshotFingerprint", source.BackupFingerprint), ("productRows", run.ProductRowCount), ("inventoryRows", run.InventoryRowCount), ("reviewCount", run.ReviewCount))));
        await db.SaveChangesAsync(cancellationToken);
        await PersistCompleteArchiveAsync(snapshot.Id, source, now, cancellationToken);
        await transaction.CommitAsync(cancellationToken);
        return Map(run, source.BackupFingerprint, false);
    }

    private async Task SaveObservationBatchesAsync<TEntity>(IEnumerable<TEntity> rows, CancellationToken cancellationToken) where TEntity : class
    {
        var autoDetectChanges = db.ChangeTracker.AutoDetectChangesEnabled;
        db.ChangeTracker.AutoDetectChangesEnabled = false;
        try
        {
            foreach (var batch in rows.Chunk(500))
            {
                db.Set<TEntity>().AddRange(batch);
                await db.SaveChangesAsync(cancellationToken);
                foreach (var row in batch) db.Entry(row).State = EntityState.Detached;
            }
        }
        finally { db.ChangeTracker.AutoDetectChangesEnabled = autoDetectChanges; }
    }

    private sealed record PreviousBusinessRow(string SourceTable, string SourceRecordId, string? DisplayName, string RowFingerprint);

    private async Task<Dictionary<string, int>> StageBusinessRowsAsync(
        LegacySourceSnapshotData source, Guid snapshotId, LegacyImportRun? run,
        IReadOnlyList<PreviousBusinessRow>? previousRows, HashSet<string>? existingTables,
        DateTimeOffset now, CancellationToken cancellationToken)
    {
        var counts = new Dictionary<string, int>(StringComparer.Ordinal);
        var previous = (previousRows ?? []).ToDictionary(row => (row.SourceTable, row.SourceRecordId));
        var observations = new List<LegacyBusinessObservation>(500);
        var changes = new List<LegacyImportChange>(500);
        async Task FlushAsync()
        {
            await SaveObservationBatchesAsync(observations, cancellationToken);
            await SaveObservationBatchesAsync(changes, cancellationToken);
            observations.Clear();
            changes.Clear();
        }
        async Task AddAsync(LegacyBusinessSourceRow row)
        {
            counts[row.SourceTable] = counts.GetValueOrDefault(row.SourceTable) + 1;
            if (existingTables?.Contains(row.SourceTable) == true) return;
            previous.Remove((row.SourceTable, row.SourceRecordId), out var old);
            var kind = GetKind(row.RowFingerprint, old?.RowFingerprint, false);
            observations.Add(new LegacyBusinessObservation
            {
                Id = Guid.NewGuid(), SourceSnapshotId = snapshotId, SourceTable = row.SourceTable, SourceRecordId = row.SourceRecordId,
                CanonicalSourceKeyJson = row.CanonicalSourceKeyJson, RowFingerprint = row.RowFingerprint, DisplayName = row.DisplayName,
                RawDataJson = row.RawDataJson, ChangeKind = kind, ReviewReason = string.Empty, CreatedAtUtc = now
            });
            if (run is not null)
            {
                changes.Add(new LegacyImportChange { Id = Guid.NewGuid(), RunId = run.Id, Domain = BusinessDomain(row.SourceTable), SourceTable = row.SourceTable, SourceRecordId = row.SourceRecordId, DisplayName = row.DisplayName, ChangeKind = kind, PreviousFingerprint = old?.RowFingerprint, CurrentFingerprint = row.RowFingerprint, ReviewReason = string.Empty, CreatedAtUtc = now });
                if (kind == LegacyImportChangeKind.New) run.NewCount++;
                else if (kind == LegacyImportChangeKind.Changed) run.ChangedCount++;
                else if (kind == LegacyImportChangeKind.Unchanged) run.UnchangedCount++;
            }
            if (observations.Count >= 500) await FlushAsync();
        }
        if (source.BusinessStreamFactory is not null)
            await foreach (var row in source.BusinessStreamFactory(cancellationToken).WithCancellation(cancellationToken)) await AddAsync(row);
        else
            foreach (var row in source.BusinessRows) await AddAsync(row);
        if (run is not null)
        {
            foreach (var old in previous.Values)
            {
                changes.Add(new LegacyImportChange { Id = Guid.NewGuid(), RunId = run.Id, Domain = BusinessDomain(old.SourceTable), SourceTable = old.SourceTable, SourceRecordId = old.SourceRecordId, DisplayName = old.DisplayName, ChangeKind = LegacyImportChangeKind.MissingFromLatestSnapshot, PreviousFingerprint = old.RowFingerprint, ReviewReason = "MissingFromLatestSnapshot", CreatedAtUtc = now });
                run.MissingCount++;
                if (changes.Count >= 500) await FlushAsync();
            }
        }
        await FlushAsync();
        return counts;
    }

    private static void ApplyBusinessCounts(LegacyImportRun run, IReadOnlyDictionary<string, int> counts)
    {
        run.CustomerRowCount = counts.GetValueOrDefault("Customer");
        run.SupplierRowCount = counts.GetValueOrDefault("Vendor");
        run.CompanyRowCount = counts.GetValueOrDefault("Companys");
        run.ProductSupplierRowCount = counts.GetValueOrDefault("Product_Vendor");
        run.FinancialEvidenceRowCount = new[] { "Gedo_customers", "Gedo_Vendors", "Gedo_Financial", "Account_Tree", "Cash_depots", "Co_bank", "Tuning_accounts_reason" }.Sum(counts.GetValueOrDefault);
    }

    private static void SetArchiveCounts(LegacyImportRun run, LegacySourceSnapshotData source)
    {
        run.ArchivedTableCount = source.ArchiveTables.Count;
        run.ArchivedRowCount = source.ArchiveTables.Sum(table => table.RowCount);
        run.ExcludedSensitiveColumnCount = source.ArchiveTables.Sum(table => table.ExcludedSensitiveColumns.Count);
    }

    private async Task PersistCompleteArchiveAsync(Guid snapshotId, LegacySourceSnapshotData source, DateTimeOffset capturedAtUtc, CancellationToken cancellationToken)
    {
        var existingTables = await db.LegacyArchiveTables.AsNoTracking().Where(row => row.SourceSnapshotId == snapshotId)
            .ToDictionaryAsync(row => row.SourceTable, StringComparer.OrdinalIgnoreCase, cancellationToken);
        var newTables = source.ArchiveTables.Where(table => !existingTables.ContainsKey(table.TableName)).ToArray();
        foreach (var table in source.ArchiveTables.Where(table => existingTables.ContainsKey(table.TableName)))
        {
            var saved = existingTables[table.TableName];
            if (saved.SourceRowCount != table.RowCount)
                throw new InvalidOperationException($"Complete legacy archive reconciliation failed for dbo.{table.TableName}: expected {table.RowCount}, stored {saved.SourceRowCount}.");
        }

        if (newTables.Length == 0)
        {
            var storedRows = await db.LegacyArchiveRows.CountAsync(row => row.SourceSnapshotId == snapshotId, cancellationToken);
            var expectedRows = source.ArchiveTables.Sum(table => table.RowCount);
            if (storedRows != expectedRows)
                throw new InvalidOperationException($"Complete legacy archive reconciliation failed: expected {expectedRows} rows, stored {storedRows}.");
            return;
        }

        var newTableNames = newTables.Select(table => table.TableName).ToHashSet(StringComparer.OrdinalIgnoreCase);
        db.LegacyArchiveTables.AddRange(newTables.Select(table => new LegacyArchiveTable
        {
            Id = Guid.NewGuid(), SourceSnapshotId = snapshotId, SourceTable = table.TableName, SchemaJson = table.SchemaJson,
            SourceRowCount = table.RowCount, ExcludedSensitiveColumnsJson = JsonSerializer.Serialize(table.ExcludedSensitiveColumns), CapturedAtUtc = capturedAtUtc
        }));
        await db.SaveChangesAsync(cancellationToken);
        db.ChangeTracker.Clear();

        var counts = newTables.ToDictionary(table => table.TableName, _ => 0L, StringComparer.OrdinalIgnoreCase);
        var connection = (NpgsqlConnection)db.Database.GetDbConnection();
        await using var writer = await connection.BeginBinaryImportAsync(
            "COPY legacy_archive_rows (id, source_snapshot_id, source_table, row_ordinal, source_key_json, row_fingerprint, data_json) FROM STDIN (FORMAT BINARY)", cancellationToken);
        async Task SaveRowAsync(LegacyArchiveRowSource row)
        {
            if (!newTableNames.Contains(row.TableName)) return;
            counts[row.TableName]++;
            await writer.StartRowAsync(cancellationToken);
            await writer.WriteAsync(Guid.NewGuid(), NpgsqlTypes.NpgsqlDbType.Uuid, cancellationToken);
            await writer.WriteAsync(snapshotId, NpgsqlTypes.NpgsqlDbType.Uuid, cancellationToken);
            await writer.WriteAsync(row.TableName, NpgsqlTypes.NpgsqlDbType.Varchar, cancellationToken);
            await writer.WriteAsync(row.RowOrdinal, NpgsqlTypes.NpgsqlDbType.Bigint, cancellationToken);
            if (row.SourceKeyJson is null) await writer.WriteNullAsync(cancellationToken);
            else await writer.WriteAsync(row.SourceKeyJson, NpgsqlTypes.NpgsqlDbType.Jsonb, cancellationToken);
            await writer.WriteAsync(row.RowFingerprint, NpgsqlTypes.NpgsqlDbType.Varchar, cancellationToken);
            await writer.WriteAsync(row.DataJson, NpgsqlTypes.NpgsqlDbType.Jsonb, cancellationToken);
        }
        if (source.ArchiveStreamFactory is not null)
            await foreach (var row in source.ArchiveStreamFactory(cancellationToken).WithCancellation(cancellationToken))
                await SaveRowAsync(row);
        else
            foreach (var row in source.ArchiveRows) await SaveRowAsync(row);
        if (newTables.Any(table => counts[table.TableName] != table.RowCount))
            throw new InvalidOperationException("The SQL Server source archive row counts do not match the extracted row count; the snapshot was not marked complete.");
        await writer.CompleteAsync(cancellationToken);
    }

    public async Task<LegacyImportRunResponse?> GetLatestRunAsync(CancellationToken cancellationToken = default)
    {
        Require("legacy.staging.view");
        var run = await db.LegacyImportRuns.AsNoTracking().Include(item => item.Snapshot).Where(item => item.Snapshot.IsCurrentBaseline).OrderByDescending(item => item.Snapshot.BackupStartedAtUtc).ThenByDescending(item => item.Snapshot.CapturedAtUtc).FirstOrDefaultAsync(cancellationToken)
            ?? await db.LegacyImportRuns.AsNoTracking().Include(item => item.Snapshot).OrderByDescending(item => item.StartedAtUtc).FirstOrDefaultAsync(cancellationToken);
        if (run is null) return null;
        return Map(run, run.BackupFingerprint, false);
    }

    private async Task SyncUnitReferenceCandidatesAsync(LegacySourceSnapshotData source, DateTimeOffset now, CancellationToken cancellationToken)
    {
        var existing = await db.LegacyCatalogReferenceCandidates
            .Where(item => item.SourceLineageId == source.SourceLineageId && item.SourceTable == "Product_units")
            .ToDictionaryAsync(item => item.SourceRecordId, StringComparer.Ordinal, cancellationToken);
        foreach (var unit in source.Units)
        {
            var fingerprintInput = JsonSerializer.Serialize(new { unit.NameAr, unit.NameEn, unit.DeletedRaw });
            var fingerprint = Convert.ToHexString(System.Security.Cryptography.SHA256.HashData(System.Text.Encoding.UTF8.GetBytes(fingerprintInput))).ToLowerInvariant();
            var hasName = !string.IsNullOrWhiteSpace(unit.NameAr) || !string.IsNullOrWhiteSpace(unit.NameEn);
            if (!existing.TryGetValue(unit.SourceRecordId, out var mapping))
            {
                mapping = new LegacyCatalogReferenceCandidate
                {
                    Id = Guid.NewGuid(), SourceLineageId = source.SourceLineageId, ReferenceKind = "Unit", SourceTable = "Product_units",
                    SourceRecordId = unit.SourceRecordId, NameAr = unit.NameAr, NameEn = unit.NameEn, SourceStatusRaw = unit.DeletedRaw,
                    RowFingerprint = fingerprint, ReviewState = hasName ? "APPROVED" : "UNREVIEWED", CreatedAtUtc = now, UpdatedAtUtc = now
                };
                db.LegacyCatalogReferenceCandidates.Add(mapping);
                existing.Add(unit.SourceRecordId, mapping);
                continue;
            }

            if (!string.Equals(mapping.RowFingerprint, fingerprint, StringComparison.Ordinal))
            {
                if (mapping.ReviewState == "APPROVED") mapping.ReviewState = "CONFLICT";
                else
                {
                    mapping.NameAr = unit.NameAr;
                    mapping.NameEn = unit.NameEn;
                    mapping.SourceStatusRaw = unit.DeletedRaw;
                    mapping.ReviewState = hasName ? "APPROVED" : "UNREVIEWED";
                }
                mapping.RowFingerprint = fingerprint;
                mapping.UpdatedAtUtc = now;
            }
            else if (hasName && mapping.ReviewState == "UNREVIEWED")
            {
                mapping.ReviewState = "APPROVED";
                mapping.UpdatedAtUtc = now;
            }
        }
    }

    public async Task<LegacyProductPromotionResponse> PromoteProductsAsync(Guid runId, CancellationToken cancellationToken = default)
    {
        Require("legacy.import.initiate");
        var stopwatch = Stopwatch.StartNew();
        var run = await db.LegacyImportRuns.AsNoTracking().Include(item => item.Snapshot).SingleOrDefaultAsync(item => item.Id == runId, cancellationToken)
            ?? throw new ApplicationNotFoundException("عملية فحص النسخة غير موجودة.");
        if (run.Status != LegacyImportRunStatus.Completed || !run.Snapshot.IsReadOnlyVerified)
            throw new ApplicationConflictException("لا يمكن إدخال أصناف من فحص غير مكتمل أو نسخة لم يثبت أنها للقراءة فقط.");
        if (!run.Snapshot.IsCurrentBaseline)
            throw new ApplicationConflictException("لا يمكن لنسخة أقدم تحديث دليل الأصناف الحالي.");

        var observations = await db.LegacyProductObservations.AsNoTracking().Where(item => item.SourceSnapshotId == run.Snapshot.Id).OrderBy(item => item.SourceRecordId).ToListAsync(cancellationToken);
        var mappings = await db.LegacyProductMappings.Where(item => item.SourceLineageId == run.SourceLineageId && item.SourceTable == "Products").ToDictionaryAsync(item => item.SourceRecordId, StringComparer.Ordinal, cancellationToken);
        var candidatesByProduct = observations.ToDictionary(item => item.SourceRecordId, ReadIdentifierCandidates, StringComparer.Ordinal);
        var identifierOccurrences = candidatesByProduct.SelectMany(product => product.Value.Select(candidate => new { product.Key, Candidate = candidate }))
            .GroupBy(item => IdentifierKey(item.Candidate.Kind, NormalizeIdentifier(item.Candidate.RawValue)), StringComparer.Ordinal)
            .ToDictionary(group => group.Key, group => group.Select(item => item.Key).Distinct(StringComparer.Ordinal).Count(), StringComparer.Ordinal);
        var ambiguousSourceIdentifiers = candidatesByProduct.SelectMany(product => product.Value.Select(candidate => new { ProductId = product.Key, candidate.Kind, Normalized = NormalizeIdentifier(candidate.RawValue) }))
            .Where(item => identifierOccurrences.GetValueOrDefault(IdentifierKey(item.Kind, item.Normalized)) > 1).ToList();
        var ambiguousSourceProductCount = ambiguousSourceIdentifiers.Select(item => item.ProductId).Distinct(StringComparer.Ordinal).Count();
        var mappedIds = mappings.Values.Where(item => item.TargetProductId.HasValue).Select(item => item.TargetProductId!.Value).ToArray();
        var targets = mappedIds.Length == 0 ? new Dictionary<Guid, CatalogProduct>() : await db.CatalogProducts.Where(item => mappedIds.Contains(item.Id)).ToDictionaryAsync(item => item.Id, cancellationToken);
        var identifiersByProduct = mappedIds.Length == 0 ? [] : await db.ProductIdentifiers.Where(item => mappedIds.Contains(item.CatalogProductId)).ToListAsync(cancellationToken);
        var existingIdentifiers = identifiersByProduct.GroupBy(item => item.CatalogProductId).ToDictionary(group => group.Key, group => group.ToList());
        var imported = 0;
        var updated = 0;
        var unchanged = 0;
        var review = 0;
        var missingName = 0;
        var manualConflicts = 0;
        var identifierCount = 0;
        var identifierCollisionCount = 0;
        var referenceConflictCount = 0;
        var now = clock.UtcNow;

        await using var transaction = await db.Database.BeginTransactionAsync(cancellationToken);
        await db.Database.ExecuteSqlInterpolatedAsync($"SELECT pg_advisory_xact_lock(hashtextextended({run.SourceLineageId}, 0));", cancellationToken);
        var sourceReferences = observations.SelectMany(ReferenceCandidates)
            .Where(item => item.Kind != "Unit")
            .Where(item => !string.IsNullOrWhiteSpace(item.SourceRecordId))
            .GroupBy(item => $"{item.SourceTable}:{item.SourceRecordId}", StringComparer.Ordinal).ToList();
        var referenceMappings = await db.LegacyCatalogReferenceCandidates.Where(item => item.SourceLineageId == run.SourceLineageId)
            .ToDictionaryAsync(item => $"{item.SourceTable}:{item.SourceRecordId}", StringComparer.Ordinal, cancellationToken);
        foreach (var sourceReference in sourceReferences)
        {
            var records = sourceReference.ToList();
            var first = records[0];
            var uniqueNames = records.Select(item => $"{item.NameAr}\u001f{item.NameEn}").Distinct(StringComparer.Ordinal).ToArray();
            var conflict = uniqueNames.Length > 1;
            var hasDisplayName = !string.IsNullOrWhiteSpace(first.NameAr) || !string.IsNullOrWhiteSpace(first.NameEn);
            var fingerprint = Convert.ToHexString(System.Security.Cryptography.SHA256.HashData(System.Text.Encoding.UTF8.GetBytes(string.Join("|", uniqueNames.Order(StringComparer.Ordinal))))).ToLowerInvariant();
            if (!referenceMappings.TryGetValue(sourceReference.Key, out var reference))
            {
                reference = new LegacyCatalogReferenceCandidate
                {
                    Id = Guid.NewGuid(), SourceLineageId = run.SourceLineageId, ReferenceKind = first.Kind, SourceTable = first.SourceTable,
                    SourceRecordId = first.SourceRecordId!, NameAr = conflict ? null : first.NameAr, NameEn = conflict ? null : first.NameEn,
                    RowFingerprint = fingerprint, ReviewState = conflict ? "CONFLICT" : hasDisplayName ? "APPROVED" : "UNREVIEWED", CreatedAtUtc = now, UpdatedAtUtc = now
                };
                db.LegacyCatalogReferenceCandidates.Add(reference);
                referenceMappings.Add(sourceReference.Key, reference);
            }
            else if (!string.Equals(reference.RowFingerprint, fingerprint, StringComparison.Ordinal))
            {
                if (reference.ReviewState == "APPROVED") conflict = true;
                else
                {
                    reference.NameAr = conflict ? null : first.NameAr;
                    reference.NameEn = conflict ? null : first.NameEn;
                    reference.ReviewState = conflict ? "CONFLICT" : hasDisplayName ? "APPROVED" : "UNREVIEWED";
                }
                reference.RowFingerprint = fingerprint;
                reference.UpdatedAtUtc = now;
            }
            else if (!conflict && hasDisplayName && reference.ReviewState == "UNREVIEWED")
            {
                reference.ReviewState = "APPROVED";
                reference.UpdatedAtUtc = now;
            }
            if (conflict) referenceConflictCount++;
        }
        foreach (var observation in observations)
        {
            if (!mappings.TryGetValue(observation.SourceRecordId, out var mapping))
            {
                mapping = new LegacyProductMapping { Id = Guid.NewGuid(), SourceLineageId = run.SourceLineageId, SourceTable = "Products", SourceRecordId = observation.SourceRecordId, Status = LegacyMappingStatus.PendingReview, CreatedAtUtc = now, UpdatedAtUtc = now };
                db.LegacyProductMappings.Add(mapping);
                mappings.Add(observation.SourceRecordId, mapping);
            }
            if (string.IsNullOrWhiteSpace(observation.NameAr) && string.IsNullOrWhiteSpace(observation.NameEn))
            {
                missingName++;
                review++;
                mapping.Status = LegacyMappingStatus.Deferred;
                mapping.CurrentFingerprint = observation.RowFingerprint;
                mapping.LastObservedSnapshotId = run.Snapshot.Id;
                mapping.UpdatedAtUtc = now;
                continue;
            }

            CatalogProduct? product = null;
            var wasMapped = mapping.TargetProductId.HasValue && targets.TryGetValue(mapping.TargetProductId.Value, out product);
            if (wasMapped && product is null)
            {
                manualConflicts++;
                review++;
                mapping.Status = LegacyMappingStatus.Deferred;
                mapping.UpdatedAtUtc = now;
                continue;
            }
            if (wasMapped && (product!.UpdatedByUserId.HasValue || product.Lifecycle != ProductLifecycle.Draft))
            {
                if (mapping.LastPromotedFingerprint == observation.RowFingerprint)
                {
                    unchanged++;
                }
                else
                {
                    manualConflicts++;
                    review++;
                    mapping.CurrentFingerprint = observation.RowFingerprint;
                    mapping.LastObservedSnapshotId = run.Snapshot.Id;
                    mapping.UpdatedAtUtc = now;
                }
                continue;
            }

            var wasNew = !wasMapped;
            if (wasNew)
            {
                product = new CatalogProduct
                {
                    Id = Guid.NewGuid(), LegacySourceSystem = run.SourceLineageId, LegacySourceTable = "Products", LegacySourceId = observation.SourceRecordId,
                    NameAr = (string.IsNullOrWhiteSpace(observation.NameAr) ? observation.NameEn : observation.NameAr)!.Trim(), NameEn = observation.NameEn, Lifecycle = ProductLifecycle.Draft, UnitEvidenceStatus = UnitEvidenceStatus.Unresolved,
                    CreatedAtUtc = now, UpdatedAtUtc = now
                };
                db.CatalogProducts.Add(product);
                mapping.TargetProductId = product.Id;
                mapping.Status = LegacyMappingStatus.Mapped;
                targets.Add(product.Id, product);
                imported++;
            }
            else if (mapping.LastPromotedFingerprint == observation.RowFingerprint) unchanged++;
            else updated++;

            ApplyLegacyCatalogEvidence(product!, observation);
            var productIdentifiers = existingIdentifiers.GetValueOrDefault(product!.Id) ?? [];
            var sourceCandidates = candidatesByProduct[observation.SourceRecordId];
            foreach (var candidate in sourceCandidates)
            {
                var normalized = NormalizeIdentifier(candidate.RawValue);
                if (normalized.Length == 0 || productIdentifiers.Any(item => item.LegacySourceId == observation.SourceRecordId && item.SourceField == candidate.SourceField && item.RawValue == candidate.RawValue)) continue;
                var collision = identifierOccurrences.GetValueOrDefault(IdentifierKey(candidate.Kind, normalized)) > 1;
                db.ProductIdentifiers.Add(new ProductIdentifier
                {
                    Id = Guid.NewGuid(), CatalogProductId = product.Id, Kind = candidate.Kind, RawValue = candidate.RawValue,
                    NormalizedValue = normalized, SourceField = candidate.SourceField, Provenance = "LEGACY", ReviewState = collision ? "COLLISION" : "UNREVIEWED",
                    LegacySourceSystem = run.SourceLineageId, LegacySourceTable = "Products", LegacySourceId = observation.SourceRecordId,
                    CreatedAtUtc = now, UpdatedAtUtc = now
                });
                productIdentifiers.Add(new ProductIdentifier { Kind = candidate.Kind, NormalizedValue = normalized, SourceField = candidate.SourceField, RawValue = candidate.RawValue, LegacySourceId = observation.SourceRecordId });
                identifierCount++;
            }
            foreach (var placeholder in productIdentifiers.Where(item => item.Provenance == "LEGACY" && item.SourceField == "product_print_barcode" && item.ReviewState != "REJECTED"))
            {
                placeholder.ReviewState = "REJECTED";
                placeholder.UpdatedAtUtc = now;
            }
            mapping.Status = LegacyMappingStatus.Mapped;
            mapping.CurrentFingerprint = observation.RowFingerprint;
            mapping.LastPromotedFingerprint = observation.RowFingerprint;
            mapping.LastObservedSnapshotId = run.Snapshot.Id;
            mapping.UpdatedAtUtc = now;
            if (string.IsNullOrWhiteSpace(observation.NameAr)) product.LegacyOperationalReviewReason = "English name is used as the display fallback; no Arabic translation was inferred.";

            if ((imported + updated + unchanged) % 500 == 0)
            {
                await db.SaveChangesAsync(cancellationToken);
            }
        }

        await db.SaveChangesAsync(cancellationToken);
        var referencedUnitIds = observations.SelectMany(item => new[] { item.Unit1Raw, item.Unit2Raw, item.Unit3Raw })
            .Where(item => !string.IsNullOrWhiteSpace(item)).ToHashSet(StringComparer.Ordinal);
        var unitReferences = await db.LegacyCatalogReferenceCandidates.AsNoTracking()
            .Where(item => item.SourceLineageId == run.SourceLineageId && item.SourceTable == "Product_units")
            .ToListAsync(cancellationToken);
        var unitCandidates = unitReferences.Select(item => new LegacyCatalogUnitCandidate(item.SourceRecordId, item.NameAr, item.NameEn, item.SourceStatusRaw, referencedUnitIds.Contains(item.SourceRecordId), item.ReviewState == "APPROVED")).ToList();
        var operationalCandidates = observations.Select(observation =>
        {
            var mapping = mappings[observation.SourceRecordId];
            var uniqueCode = !string.IsNullOrWhiteSpace(observation.ProductCode) && identifierOccurrences.GetValueOrDefault(IdentifierKey("ProductCode", NormalizeIdentifier(observation.ProductCode))) == 1;
            return mapping.TargetProductId is Guid productId && mapping.LastPromotedFingerprint == observation.RowFingerprint
                ? new LegacyCatalogProductCandidate(productId, observation.SourceRecordId, uniqueCode, string.IsNullOrWhiteSpace(observation.NameAr), observation.ActiveRaw, observation.DeletedRaw,
                    observation.Unit1Raw, observation.Unit2Raw, observation.Unit3Raw, observation.Unit1Part2Raw, observation.Unit1Part3Raw,
                    observation.SellPriceText, observation.Unit2SellPriceText, observation.Unit3SellPriceText, now)
                : null;
        }).Where(item => item is not null).Cast<LegacyCatalogProductCandidate>().ToList();
        var operationalProductIds = operationalCandidates.Select(item => item.ProductId).Distinct().ToArray();
        var previouslyReadyCount = await db.CatalogProducts.AsNoTracking().CountAsync(item => operationalProductIds.Contains(item.Id)
            && item.Lifecycle == ProductLifecycle.Active && (item.LegacyOperationalStatus == "READY" || item.LegacyOperationalStatus == "MANUAL"), cancellationToken);
        var readiness = await packagingService.OperationalizeLegacyProductsAsync(unitCandidates, operationalCandidates, cancellationToken);
        identifierCollisionCount = ambiguousSourceIdentifiers.Count;
        audit.Record(new AuditEventData("LEGACY_PRODUCTS_PROMOTED", "legacy-import", "products_promote", "SUCCESS", ResourceType: "legacy_import_run", ResourceId: runId.ToString(), Reason: "Bulk legacy catalog import; primary unit and direct selling price operationalized from verified source evidence", After: AuditEvidence.Fields(("sourceProducts", observations.Count), ("imported", imported), ("updated", updated), ("unchanged", unchanged), ("review", review), ("identifiers", identifierCount), ("identifierCollisions", identifierCollisionCount), ("operationalReady", readiness.OperationalReadyCount))));
        await db.SaveChangesAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);
        stopwatch.Stop();
        var alreadyProcessed = imported == 0 && updated == 0 && readiness.OperationalChangeCount == 0
            && (operationalCandidates.Count == 0 || previouslyReadyCount >= readiness.OperationalReadyCount);
        return new LegacyProductPromotionResponse(runId, alreadyProcessed, observations.Count, imported, updated, unchanged, review + readiness.UnresolvedProductCount + ambiguousSourceProductCount, missingName, manualConflicts, identifierCount,
            identifierCollisionCount, sourceReferences.Count(item => item.First().Kind == "Company"), sourceReferences.Count(item => item.First().Kind is "Group" or "Description"),
            unitCandidates.Count, referenceConflictCount, readiness.ApprovedPackagingDefinitionCount, readiness.EffectivePriceCount, stopwatch.ElapsedMilliseconds,
            readiness.OperationalReadyCount, readiness.UnresolvedProductCount, readiness.UnitDictionaryCount, readiness.SecondaryLevelReviewCount,
            readiness.EnglishNameFallbackCount, await db.ProductIdentifiers.CountAsync(item => item.Kind == "PrintBarcode" && item.ReviewState == "COLLISION", cancellationToken),
            sourceReferences.Count + unitCandidates.Count(item => item.IsReferenced), readiness.OperationalChangeCount);
    }

    private static void ApplyLegacyCatalogEvidence(CatalogProduct product, LegacyProductObservation source)
    {
        product.NameAr = (string.IsNullOrWhiteSpace(source.NameAr) ? source.NameEn : source.NameAr)!.Trim();
        product.NameEn = source.NameEn;
        product.ScientificNameCandidate = source.ScientificName;
        product.LegacyActiveRaw = source.ActiveRaw;
        product.LegacyDeletedRaw = source.DeletedRaw;
        product.LegacyProductDrugRaw = source.DrugRaw;
        product.LegacyProductHasExpireRaw = source.HasExpiryRaw;
        product.LegacyAmountZeroRaw = source.AmountZeroRaw;
        product.LegacyProductMinusRaw = source.MinusRaw;
        product.LegacyProductMadeRaw = source.MadeRaw;
        product.LegacyPrintBarcodeFlagRaw = source.PrintBarcodeFlagRaw;
        product.LegacyUnit1Raw = source.Unit1Raw;
        product.LegacyUnit2Raw = source.Unit2Raw;
        product.LegacyUnit3Raw = source.Unit3Raw;
        product.LegacyUnit1Part2Raw = source.Unit1Part2Raw;
        product.LegacyUnit1Part3Raw = source.Unit1Part3Raw;
        product.LegacySaleUnitRaw = source.SaleUnitRaw;
        product.LegacyUnit1SaleRaw = source.Unit1SaleRaw;
        product.LegacyUnit1NameCandidate = source.Unit1NameCandidate;
        product.LegacyUnit2NameCandidate = source.Unit2NameCandidate;
        product.LegacyUnit3NameCandidate = source.Unit3NameCandidate;
        product.LegacyCompanyId = source.CompanyId;
        product.LegacyCompanyNameArCandidate = source.CompanyNameArCandidate;
        product.LegacyCompanyNameEnCandidate = source.CompanyNameEnCandidate;
        product.LegacyGroupId = source.GroupId;
        product.LegacyGroupNameArCandidate = source.GroupNameArCandidate;
        product.LegacyGroupNameEnCandidate = source.GroupNameEnCandidate;
        product.LegacyDescriptionId = source.DescriptionId;
        product.LegacyDescriptionNameArCandidate = source.DescriptionNameArCandidate;
        product.LegacyDescriptionNameEnCandidate = source.DescriptionNameEnCandidate;
        product.LegacySiteId = source.SiteId;
        product.LegacySellPriceCandidate = source.SellPriceText;
        product.LegacyUnit2SellPriceCandidate = source.Unit2SellPriceText;
        product.LegacyUnit3SellPriceCandidate = source.Unit3SellPriceText;
        product.LegacyBuyPriceCandidate = source.BuyPriceText;
        product.LegacyTaxPriceCandidate = source.TaxPriceText;
        product.UnitEvidenceStatus = UnitEvidenceStatus.Unresolved;
        product.UpdatedAtUtc = DateTimeOffset.UtcNow;
    }

    private static IReadOnlyList<LegacyIdentifierSourceValue> ReadIdentifierCandidates(LegacyProductObservation observation)
    {
        try
        {
            var values = JsonSerializer.Deserialize<List<LegacyIdentifierSourceValue>>(observation.IdentifierCandidatesJson);
            if (values is { Count: > 0 }) return values;
        }
        catch (JsonException) { }
        var fallback = new List<LegacyIdentifierSourceValue>();
        Add("ProductCode", "product_code", observation.ProductCode);
        Add("FastCode", "product_fast_code", observation.FastCode);
        Add("InternalCode", "product_int_code", observation.InternalCode);
        return fallback;
        void Add(string kind, string field, string? value, bool ignoreZero = false)
        {
            if (string.IsNullOrWhiteSpace(value) || ignoreZero && decimal.TryParse(value, NumberStyles.Number, CultureInfo.InvariantCulture, out var numeric) && numeric == 0) return;
            fallback.Add(new LegacyIdentifierSourceValue(kind, field, value.Trim()));
        }
    }

    private static string NormalizeIdentifier(string value)
        => string.Concat(value.Trim().Normalize(System.Text.NormalizationForm.FormKC).Where(char.IsLetterOrDigit)).ToUpperInvariant();

    private static string IdentifierKey(string kind, string normalized) => $"{kind}:{normalized}";

    private static IEnumerable<(string Kind, string SourceTable, string? SourceRecordId, string? NameAr, string? NameEn)> ReferenceCandidates(LegacyProductObservation source)
    {
        yield return ("Company", "Companys", source.CompanyId?.ToString(CultureInfo.InvariantCulture), source.CompanyNameArCandidate, source.CompanyNameEnCandidate);
        yield return ("Group", "Product_groups", source.GroupId?.ToString(CultureInfo.InvariantCulture), source.GroupNameArCandidate, source.GroupNameEnCandidate);
        yield return ("Description", "Product_description", source.DescriptionId?.ToString(CultureInfo.InvariantCulture), source.DescriptionNameArCandidate, source.DescriptionNameEnCandidate);
        yield return ("Unit", "Product_units", source.Unit1Raw, source.Unit1NameCandidate, null);
        yield return ("Unit", "Product_units", source.Unit2Raw, source.Unit2NameCandidate, null);
        yield return ("Unit", "Product_units", source.Unit3Raw, source.Unit3NameCandidate, null);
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

    public async Task<LegacyProductArchiveHistoryResponse> GetProductArchiveHistoryAsync(Guid productId, int page, int pageSize, CancellationToken cancellationToken = default)
    {
        Require("legacy.staging.view");
        var paging = new PageRequest(page, pageSize);
        var product = await db.CatalogProducts.AsNoTracking().SingleOrDefaultAsync(item => item.Id == productId, cancellationToken)
            ?? throw new ApplicationNotFoundException("الصنف غير موجود.");
        if (product.LegacySourceTable != "Products" || string.IsNullOrWhiteSpace(product.LegacySourceSystem) || string.IsNullOrWhiteSpace(product.LegacySourceId))
            return new LegacyProductArchiveHistoryResponse(productId, product.LegacySourceId ?? string.Empty, [], paging.Page, paging.PageSize, 0);

        // These are source records only. They are deliberately not translated into
        // operational stock movements or price changes because their semantics differ.
        var tables = new[]
        {
            "Product_Amount", "Product_amount_Change", "Product_amount_update", "Product_amount_reg_update",
            "Product_Vendor", "Purchase_details", "Back_purchase_details", "Sales_details", "Back_Sales_details"
        };
        var connection = db.Database.GetDbConnection();
        var openedHere = connection.State != ConnectionState.Open;
        if (openedHere) await connection.OpenAsync(cancellationToken);
        try
        {
            await using var countCommand = connection.CreateCommand();
            countCommand.CommandText = """
                SELECT count(*)
                FROM legacy_archive_rows r
                JOIN legacy_import_source_snapshots s ON s.id = r.source_snapshot_id
                WHERE s.source_lineage_id = @lineage AND s.is_current_baseline = TRUE
                  AND r.source_table = ANY(@tables) AND r.data_json ->> 'product_id' = @product_id
                """;
            countCommand.Parameters.Add(new NpgsqlParameter("lineage", NpgsqlTypes.NpgsqlDbType.Varchar) { Value = product.LegacySourceSystem });
            countCommand.Parameters.Add(new NpgsqlParameter("tables", NpgsqlTypes.NpgsqlDbType.Array | NpgsqlTypes.NpgsqlDbType.Varchar) { Value = tables });
            countCommand.Parameters.Add(new NpgsqlParameter("product_id", NpgsqlTypes.NpgsqlDbType.Text) { Value = product.LegacySourceId });
            var total = Convert.ToInt64(await countCommand.ExecuteScalarAsync(cancellationToken), CultureInfo.InvariantCulture);

            await using var rowsCommand = connection.CreateCommand();
            rowsCommand.CommandText = """
                SELECT r.source_table, r.row_ordinal, COALESCE(r.source_key_json, '{}'::jsonb)::text, r.data_json::text
                FROM legacy_archive_rows r
                JOIN legacy_import_source_snapshots s ON s.id = r.source_snapshot_id
                WHERE s.source_lineage_id = @lineage AND s.is_current_baseline = TRUE
                  AND r.source_table = ANY(@tables) AND r.data_json ->> 'product_id' = @product_id
                ORDER BY GREATEST(
                    NULLIF(r.data_json ->> 'insert_date', ''),
                    NULLIF(r.data_json ->> 'update_date', ''),
                    NULLIF(r.data_json ->> 'bill_date', ''),
                    NULLIF(r.data_json ->> 'purchase_date', ''),
                    NULLIF(r.data_json ->> 'sales_date', ''),
                    NULLIF(r.data_json ->> 'date', '')
                ) DESC NULLS LAST, r.source_table, r.row_ordinal DESC
                LIMIT @limit OFFSET @offset
                """;
            rowsCommand.Parameters.Add(new NpgsqlParameter("lineage", NpgsqlTypes.NpgsqlDbType.Varchar) { Value = product.LegacySourceSystem });
            rowsCommand.Parameters.Add(new NpgsqlParameter("tables", NpgsqlTypes.NpgsqlDbType.Array | NpgsqlTypes.NpgsqlDbType.Varchar) { Value = tables });
            rowsCommand.Parameters.Add(new NpgsqlParameter("product_id", NpgsqlTypes.NpgsqlDbType.Text) { Value = product.LegacySourceId });
            rowsCommand.Parameters.Add(new NpgsqlParameter("limit", NpgsqlTypes.NpgsqlDbType.Integer) { Value = paging.PageSize });
            rowsCommand.Parameters.Add(new NpgsqlParameter("offset", NpgsqlTypes.NpgsqlDbType.Integer) { Value = paging.Skip });
            var items = new List<LegacyProductArchiveRowResponse>();
            await using var reader = await rowsCommand.ExecuteReaderAsync(cancellationToken);
            while (await reader.ReadAsync(cancellationToken))
            {
                var sourceKey = ReadArchiveFields(reader.GetString(2));
                var fields = ReadArchiveFields(reader.GetString(3));
                items.Add(new LegacyProductArchiveRowResponse(reader.GetString(0), reader.GetInt64(1), sourceKey, fields));
            }
            return new LegacyProductArchiveHistoryResponse(productId, product.LegacySourceId, items, paging.Page, paging.PageSize, total);
        }
        finally
        {
            if (openedHere) await connection.CloseAsync();
        }
    }

    private static IReadOnlyDictionary<string, string?> ReadArchiveFields(string json)
    {
        using var document = JsonDocument.Parse(json);
        if (document.RootElement.ValueKind != JsonValueKind.Object) return new Dictionary<string, string?>();
        return document.RootElement.EnumerateObject().ToDictionary(
            property => property.Name,
            property => property.Value.ValueKind is JsonValueKind.Null or JsonValueKind.Undefined ? null : property.Value.ToString(),
            StringComparer.Ordinal);
    }

    public async Task<PagedResult<LegacyProductReadinessResponse>> GetProductReadinessAsync(Guid runId, int page, int pageSize, string? status, CancellationToken cancellationToken = default)
    {
        Require("legacy.staging.view");
        var run = await db.LegacyImportRuns.AsNoTracking().SingleOrDefaultAsync(item => item.Id == runId, cancellationToken)
            ?? throw new ApplicationNotFoundException("عملية فحص النسخة غير موجودة.");
        var pageRequest = new PageRequest(page, pageSize);
        var query = from mapping in db.LegacyProductMappings.AsNoTracking()
                    join product in db.CatalogProducts.AsNoTracking() on mapping.TargetProductId equals product.Id
                    where mapping.SourceLineageId == run.SourceLineageId && mapping.SourceTable == "Products"
                    select new { mapping.SourceRecordId, Product = product };
        var normalizedStatus = Clean(status)?.ToUpperInvariant();
        if (normalizedStatus is not null) query = query.Where(item => item.Product.LegacyOperationalStatus == normalizedStatus);
        var total = await query.CountAsync(cancellationToken);
        var items = await query.OrderBy(item => item.Product.LegacyOperationalStatus).ThenBy(item => item.Product.NameAr).ThenBy(item => item.SourceRecordId)
            .Skip(pageRequest.Skip).Take(pageRequest.PageSize)
            .Select(item => new LegacyProductReadinessResponse(item.Product.Id, item.SourceRecordId,
                db.ProductIdentifiers.Where(identifier => identifier.CatalogProductId == item.Product.Id && identifier.Kind == "ProductCode" && identifier.ReviewState != "REJECTED").Select(identifier => identifier.RawValue).FirstOrDefault(),
                item.Product.NameAr, item.Product.NameEn,
                item.Product.Lifecycle.ToString(), item.Product.LegacyOperationalStatus, item.Product.LegacyOperationalReviewReason,
                item.Product.LegacyUnit1Raw, item.Product.LegacyUnit1Part2Raw, item.Product.LegacyUnit1Part3Raw,
                item.Product.LegacySellPriceCandidate, item.Product.LegacyUnit2SellPriceCandidate, item.Product.LegacyUnit3SellPriceCandidate))
            .ToListAsync(cancellationToken);
        return new PagedResult<LegacyProductReadinessResponse>(items, pageRequest.Page, pageRequest.PageSize, total);
    }

    private List<LegacyProductObservation> BuildProductObservations(IReadOnlyList<LegacyProductSourceRow> rows, Guid snapshotId, IReadOnlyDictionary<string, LegacyProductObservation> previous, DateTimeOffset now)
        => rows.Select(row => new LegacyProductObservation
        {
            Id = Guid.NewGuid(), SourceSnapshotId = snapshotId, SourceRecordId = row.SourceRecordId, CanonicalSourceKeyJson = row.CanonicalSourceKeyJson,
            RowFingerprint = row.RowFingerprint, NameAr = row.NameAr, NameEn = row.NameEn, ScientificName = row.ScientificName, ProductCode = row.ProductCode,
            FastCode = row.FastCode, InternalCode = row.InternalCode, PrintBarcodeFlagRaw = row.PrintBarcodeFlagRaw, CompanyId = row.CompanyId, GroupId = row.GroupId,
            DescriptionId = row.DescriptionId, SiteId = row.SiteId, Unit1Raw = row.Unit1Raw, Unit2Raw = row.Unit2Raw, Unit3Raw = row.Unit3Raw,
            Unit1Part2Raw = row.Unit1Part2Raw, Unit1Part3Raw = row.Unit1Part3Raw, SaleUnitRaw = row.SaleUnitRaw, SellPriceText = row.SellPriceText, Unit2SellPriceText = row.Unit2SellPriceText, Unit3SellPriceText = row.Unit3SellPriceText,
            BuyPriceText = row.BuyPriceText, TaxPriceText = row.TaxPriceText, ActiveRaw = row.ActiveRaw, DeletedRaw = row.DeletedRaw,
            HasExpiryRaw = row.HasExpiryRaw, ReviewReason = string.IsNullOrWhiteSpace(row.NameAr) && string.IsNullOrWhiteSpace(row.NameEn) ? "MissingProductName" : string.Empty,
            IdentifierCandidatesJson = JsonSerializer.Serialize(row.IdentifierCandidates),
            CompanyNameArCandidate = row.CompanyNameAr, CompanyNameEnCandidate = row.CompanyNameEn,
            GroupNameArCandidate = row.GroupNameAr, GroupNameEnCandidate = row.GroupNameEn,
            DescriptionNameArCandidate = row.DescriptionNameAr, DescriptionNameEnCandidate = row.DescriptionNameEn,
            Unit1NameCandidate = row.Unit1Name, Unit2NameCandidate = row.Unit2Name, Unit3NameCandidate = row.Unit3Name,
            Unit1SaleRaw = row.Unit1SaleRaw, DrugRaw = row.DrugRaw, AmountZeroRaw = row.AmountZeroRaw, MinusRaw = row.MinusRaw, MadeRaw = row.MadeRaw,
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

    private static List<LegacyStoreObservation> BuildStoreObservations(IReadOnlyList<LegacyStoreSourceRow> rows, Guid snapshotId, DateTimeOffset now)
        => rows.Select(row => new LegacyStoreObservation
        {
            Id = Guid.NewGuid(), SourceSnapshotId = snapshotId, SourceRecordId = row.SourceRecordId,
            RowFingerprint = Convert.ToHexString(System.Security.Cryptography.SHA256.HashData(System.Text.Encoding.UTF8.GetBytes(
                string.Join("|", row.SourceRecordId, row.Code, row.NameAr, row.NameEn, row.ActiveRaw, row.InventoryRowCount, row.SalesHeaderCount, row.PurchaseHeaderCount)))).ToLowerInvariant(),
            Code = row.Code, NameAr = row.NameAr, NameEn = row.NameEn, ActiveRaw = row.ActiveRaw,
            InventoryRowCount = row.InventoryRowCount, SalesHeaderCount = row.SalesHeaderCount,
            PurchaseHeaderCount = row.PurchaseHeaderCount, CreatedAtUtc = now
        }).ToList();

    private static List<LegacyBusinessObservation> BuildBusinessObservations(IReadOnlyList<LegacyBusinessSourceRow> rows, Guid snapshotId, IReadOnlyList<LegacyBusinessObservation> previous, DateTimeOffset now)
    {
        var previousByKey = previous.ToDictionary(item => $"{item.SourceTable}:{item.SourceRecordId}", StringComparer.Ordinal);
        return rows.Select(row =>
        {
            previousByKey.TryGetValue($"{row.SourceTable}:{row.SourceRecordId}", out var old);
            return new LegacyBusinessObservation
            {
                Id = Guid.NewGuid(), SourceSnapshotId = snapshotId, SourceTable = row.SourceTable, SourceRecordId = row.SourceRecordId,
                CanonicalSourceKeyJson = row.CanonicalSourceKeyJson, RowFingerprint = row.RowFingerprint, DisplayName = row.DisplayName,
                RawDataJson = row.RawDataJson, ChangeKind = GetKind(row.RowFingerprint, old?.RowFingerprint, false), ReviewReason = string.Empty, CreatedAtUtc = now
            };
        }).ToList();
    }

    private static string BusinessDomain(string sourceTable) => sourceTable switch
    {
        "Customer" or "Gedo_customers" => "Customers",
        "Vendor" or "Gedo_Vendors" => "Suppliers",
        "Employee" => "Employees",
        "Sale_classes" => "Sales",
        "Gedo_Financial" => "CashFinancial",
        "Account_Tree" or "Cash_depots" or "Co_bank" or "Tuning_accounts_reason" => "CashFinancial",
        "Companys" => "CompanyReferences",
        "Product_Vendor" => "ProductSuppliers",
        "Purchase_header" or "Purchase_details" or "Back_purchase_header" or "Back_purchase_details" or "Temp_Purchase_header" or "Temp_Purchase_details" => "Purchases",
        "Sales_header" or "Sales_details" or "Back_sales_header" or "Back_Sales_details" => "Sales",
        "Shortcoming" => "InventoryLegacyShortageEvidence",
        _ => "LegacyBusiness"
    };

    private static void MarkAmbiguousIdentifiers(List<LegacyProductObservation> products, HashSet<string> reviewKeys)
    {
        var collisions = products.SelectMany(product => ReadIdentifierCandidates(product).Select(candidate => (Product: product, Candidate: candidate, Normalized: NormalizeIdentifier(candidate.RawValue))))
            .Where(item => item.Normalized.Length > 0)
            .GroupBy(item => IdentifierKey(item.Candidate.Kind, item.Normalized), StringComparer.Ordinal)
            .Where(group => group.Select(item => item.Product.SourceRecordId).Distinct(StringComparer.Ordinal).Count() > 1);
        foreach (var collision in collisions)
            foreach (var occurrence in collision)
            {
                var product = occurrence.Product;
                product.ReviewReason = string.IsNullOrWhiteSpace(product.ReviewReason) ? $"AmbiguousIdentifier:{occurrence.Candidate.Kind}" : product.ReviewReason + $";AmbiguousIdentifier:{occurrence.Candidate.Kind}";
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
    private LegacyImportRunResponse Map(LegacyImportRun run, string fingerprint, bool alreadyProcessed) => new(run.Id, run.Status.ToString(), run.BackupFileName, run.SourceDatabaseName, fingerprint, run.Snapshot?.BackupSetPosition ?? 0, run.Snapshot?.BackupStartedAtUtc, run.Snapshot?.CapturedAtUtc ?? run.StartedAtUtc, run.Snapshot?.IsCurrentBaseline ?? false, run.MappingVersion, run.ProductRowCount, run.InventoryRowCount, run.CustomerRowCount, run.SupplierRowCount, run.CompanyRowCount, run.ProductSupplierRowCount, run.FinancialEvidenceRowCount, run.ArchivedTableCount, run.ArchivedRowCount, run.ExcludedSensitiveColumnCount, run.NewCount, run.ChangedCount, run.UnchangedCount, run.ReviewCount, run.MissingCount, run.StartedAtUtc, run.CompletedAtUtc, run.FailureReason, alreadyProcessed);
    private static LegacyImportChangeResponse Map(LegacyImportChange item) => new(item.Id, item.Domain, item.SourceTable, item.SourceRecordId, item.DisplayName, item.ChangeKind.ToString(), item.PreviousFingerprint, item.CurrentFingerprint, item.ReviewReason, item.CreatedAtUtc);
    private void Require(string permission) { if (!user.HasPermission(permission)) throw new ApplicationForbiddenException(); }
    private string GetBackupDirectory() => Path.GetFullPath(options.Value.BackupDirectory);
    private void CleanupExpiredUploads(string root)
    {
        var retentionDays = Math.Clamp(options.Value.UploadRetentionDays, 1, 365);
        var cutoff = clock.UtcNow.AddDays(-retentionDays).UtcDateTime;
        foreach (var path in Directory.EnumerateFiles(root, "*.bak", SearchOption.TopDirectoryOnly))
        {
            var file = new FileInfo(path);
            if (Regex.IsMatch(file.Name, "-[a-f0-9]{32}\\.bak$", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant) && file.LastWriteTimeUtc < cutoff)
                file.Delete();
        }
    }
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
