using System.Data.Common;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using PharmaCore.Api.Common.Exceptions;
using PharmaCore.Api.Common.Time;
using PharmaCore.Api.Infrastructure.Database;
using PharmaCore.Api.Modules.Identity.Interfaces;
using PharmaCore.Api.Modules.Inventory.Interfaces;
using PharmaCore.Api.Modules.LegacyImport.DTOs;
using PharmaCore.Api.Modules.LegacyImport.Entities;
using PharmaCore.Api.Modules.LegacyImport.Interfaces;
using PharmaCore.Api.Modules.Sales.Interfaces;
using PharmaCore.Api.Modules.SuppliersPurchases.Interfaces;
using PharmaCore.Api.Modules.CashFinancial.Interfaces;

namespace PharmaCore.Api.Modules.LegacyImport.Services;

public sealed class UnifiedLegacyRefreshService(
    PharmaCoreDbContext db,
    IServiceScopeFactory scopeFactory,
    ICurrentUserContext user,
    IClock clock,
    IOptions<LegacyImportOptions> options,
    ILogger<UnifiedLegacyRefreshService> logger) : IUnifiedLegacyRefreshService
{
    private const string LockSql = "SELECT pg_try_advisory_lock(hashtextextended('pharmacore_unified_legacy_refresh', 0))";
    private const string UnlockSql = "SELECT pg_advisory_unlock(hashtextextended('pharmacore_unified_legacy_refresh', 0))";
    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web);

    public LegacyRefreshModeResponse GetMode()
    {
        var mode = NormalizeMode(options.Value.Mode);
        return mode == "PreCutover"
            ? new(mode, true, "وضع ما قبل التحويل: التحديث يطبق قواعد المصدر المعتمدة ويحمي الحركات والأرصدة الحديثة.")
            : new(mode, false, "وضع PharmaCore التشغيلي: تحديثات النسخة القديمة متوقفة لحماية بيانات التشغيل.");
    }

    public async Task<UnifiedLegacyRefreshResponse> StartAsync(StartUnifiedLegacyRefreshRequest request, CancellationToken ct = default)
    {
        Require("legacy.import.initiate");
        EnsurePreCutover();
        ValidateFileName(request.BackupFileName);
        await using var advisoryLock = await AcquireLockAsync(ct);
        var backup = await WithScopeAsync((services, token) => services.GetRequiredService<ILegacyImportService>().GetBackupsAsync(token), ct);
        if (!backup.Any(file => string.Equals(file.FileName, request.BackupFileName, StringComparison.Ordinal)))
            throw new ApplicationNotFoundException("النسخة المختارة مش موجودة في مجلد النسخ المتاح.");

        var existingBaseline = await db.LegacyImportSourceSnapshots.AsNoTracking()
            .Where(snapshot => snapshot.IsCurrentBaseline)
            .OrderByDescending(snapshot => snapshot.CapturedAtUtc)
            .FirstOrDefaultAsync(ct);
        var mappingVersion = Clean(request.MappingVersion) ?? existingBaseline?.MappingVersion ?? "legacy-products-operational-v2";
        if (mappingVersion.Length > 100) throw new ApplicationValidationException(new Dictionary<string, string[]> { ["mappingVersion"] = ["نسخة قواعد التحويل غير صالحة."] });
        var execution = new UnifiedLegacyRefreshExecution
        {
            Id = Guid.NewGuid(), BackupFileName = request.BackupFileName, MappingVersion = mappingVersion,
            Status = UnifiedLegacyRefreshStatus.Running, CurrentStage = "ValidatingAndStaging", SourceStageStatus = "Running",
            CreatedByUserId = user.UserId, AttemptCount = 1, StartedAtUtc = clock.UtcNow, UpdatedAtUtc = clock.UtcNow
        };
        db.UnifiedLegacyRefreshExecutions.Add(execution);
        await db.SaveChangesAsync(ct);
        return await ExecuteLockedAsync(execution.Id, existingBaseline?.SourceLineageId, ct);
    }

    public async Task<UnifiedLegacyRefreshResponse> RetryAsync(Guid executionId, CancellationToken ct = default)
    {
        Require("legacy.import.initiate");
        EnsurePreCutover();
        await using var advisoryLock = await AcquireLockAsync(ct);
        var execution = await db.UnifiedLegacyRefreshExecutions.SingleOrDefaultAsync(row => row.Id == executionId, ct)
            ?? throw new ApplicationNotFoundException("تشغيل التحديث المطلوب مش موجود.");
        if (execution.Status == UnifiedLegacyRefreshStatus.Completed || execution.Status == UnifiedLegacyRefreshStatus.Rejected)
            return await BuildResponseAsync(execution, ct);
        execution.Status = UnifiedLegacyRefreshStatus.Running;
        execution.FailureCode = null;
        execution.AttemptCount++;
        execution.UpdatedAtUtc = clock.UtcNow;
        await db.SaveChangesAsync(ct);
        return await ExecuteLockedAsync(execution.Id, execution.SourceLineageId, ct);
    }

    public async Task<UnifiedLegacyRefreshResponse> GetAsync(Guid executionId, CancellationToken ct = default)
    {
        Require("legacy.staging.view");
        var execution = await db.UnifiedLegacyRefreshExecutions.AsNoTracking().SingleOrDefaultAsync(row => row.Id == executionId, ct)
            ?? throw new ApplicationNotFoundException("تشغيل التحديث المطلوب مش موجود.");
        return await BuildResponseAsync(execution, ct);
    }

    public async Task<UnifiedLegacyRefreshResponse?> GetLatestAsync(CancellationToken ct = default)
    {
        Require("legacy.staging.view");
        var execution = await db.UnifiedLegacyRefreshExecutions.AsNoTracking()
            .OrderByDescending(row => row.StartedAtUtc).ThenByDescending(row => row.Id).FirstOrDefaultAsync(ct);
        return execution is null ? null : await BuildResponseAsync(execution, ct);
    }

    private async Task<UnifiedLegacyRefreshResponse> ExecuteLockedAsync(Guid executionId, string? expectedLineage, CancellationToken ct)
    {
        var execution = await db.UnifiedLegacyRefreshExecutions.SingleAsync(row => row.Id == executionId, ct);
        if (execution.Status == UnifiedLegacyRefreshStatus.Completed || execution.Status == UnifiedLegacyRefreshStatus.Rejected)
            return await BuildResponseAsync(execution, ct);

        try
        {
            if (execution.LegacyImportRunId is null)
            {
                if (expectedLineage is null)
                    expectedLineage = await db.LegacyImportSourceSnapshots.AsNoTracking()
                        .Where(snapshot => snapshot.IsCurrentBaseline)
                        .OrderByDescending(snapshot => snapshot.CapturedAtUtc)
                        .Select(snapshot => snapshot.SourceLineageId)
                        .FirstOrDefaultAsync(ct);
                SetStage(execution, "ValidatingAndStaging", "Running", clock.UtcNow);
                await db.SaveChangesAsync(ct);
                var run = await WithScopeAsync((services, token) => services.GetRequiredService<ILegacyImportService>().RefreshAsync(
                    new RefreshLegacyBackupRequest(execution.BackupFileName, execution.MappingVersion, expectedLineage), token), ct);
                var snapshot = await db.LegacyImportSourceSnapshots.AsNoTracking().SingleAsync(row => row.RunId == run.Id, ct);
                // Repeat refresh of the same snapshot reuses the same run. The
                // unique run index means the duplicate execution must be removed
                // before it is ever assigned that run id; otherwise saving the
                // duplicate (or its failure state) violates the index and turns
                // an idempotent repeat into a 500.
                var existingExecutionForRun = await db.UnifiedLegacyRefreshExecutions
                    .Where(row => row.Id != execution.Id && row.LegacyImportRunId == run.Id)
                    .OrderByDescending(row => row.StartedAtUtc).FirstOrDefaultAsync(ct);
                if (existingExecutionForRun is not null)
                {
                    db.UnifiedLegacyRefreshExecutions.Remove(execution);
                    await db.SaveChangesAsync(ct);
                    if (existingExecutionForRun.Status == UnifiedLegacyRefreshStatus.Completed || existingExecutionForRun.Status == UnifiedLegacyRefreshStatus.Rejected)
                        return await BuildResponseAsync(existingExecutionForRun, ct);
                    existingExecutionForRun.Status = UnifiedLegacyRefreshStatus.Running;
                    existingExecutionForRun.AttemptCount++;
                    existingExecutionForRun.FailureCode = null;
                    existingExecutionForRun.UpdatedAtUtc = clock.UtcNow;
                    await db.SaveChangesAsync(ct);
                    execution = existingExecutionForRun;
                }
                else
                {
                execution.LegacyImportRunId = run.Id;
                execution.SourceLineageId = snapshot.SourceLineageId;
                execution.SourceDatabaseName = snapshot.SourceDatabaseName;
                execution.SnapshotFingerprint = snapshot.BackupFingerprint;
                execution.SourceBackupStartedAtUtc = snapshot.BackupStartedAtUtc;
                if (expectedLineage is not null && !string.Equals(expectedLineage, snapshot.SourceLineageId, StringComparison.Ordinal))
                {
                    execution.Status = UnifiedLegacyRefreshStatus.Rejected;
                    execution.FailureCode = "SourceIdentityChanged";
                    execution.SourceStageStatus = "Rejected";
                    execution.CompletedAtUtc = clock.UtcNow;
                    execution.UpdatedAtUtc = execution.CompletedAtUtc.Value;
                    await db.SaveChangesAsync(ct);
                    return await BuildResponseAsync(execution, ct);
                }
                if (!run.IsCurrentBaseline)
                {
                    execution.Status = UnifiedLegacyRefreshStatus.Rejected;
                    execution.FailureCode = "OlderSnapshot";
                    execution.SourceStageStatus = "Rejected";
                    execution.CompletedAtUtc = clock.UtcNow;
                    execution.UpdatedAtUtc = execution.CompletedAtUtc.Value;
                    await db.SaveChangesAsync(ct);
                    return await BuildResponseAsync(execution, ct);
                }

                var otherExecution = await db.UnifiedLegacyRefreshExecutions
                    .Where(row => row.Id != execution.Id && row.LegacyImportRunId == run.Id)
                    .OrderByDescending(row => row.StartedAtUtc).FirstOrDefaultAsync(ct);
                if (otherExecution is not null)
                {
                    db.UnifiedLegacyRefreshExecutions.Remove(execution);
                    await db.SaveChangesAsync(ct);
                    if (otherExecution.Status == UnifiedLegacyRefreshStatus.Completed || otherExecution.Status == UnifiedLegacyRefreshStatus.Rejected)
                        return await BuildResponseAsync(otherExecution, ct);
                    otherExecution.Status = UnifiedLegacyRefreshStatus.Running;
                    otherExecution.AttemptCount++;
                    otherExecution.FailureCode = null;
                    otherExecution.UpdatedAtUtc = clock.UtcNow;
                    await db.SaveChangesAsync(ct);
                    execution = otherExecution;
                }
                else
                {
                    execution.SourceStageStatus = "Completed";
                    execution.CurrentStage = "Products";
                    execution.UpdatedAtUtc = clock.UtcNow;
                    await db.SaveChangesAsync(ct);
                }
                }
            }

            if (execution.SourceStageStatus != "Completed")
            {
                var runId = execution.LegacyImportRunId!.Value;
                var run = await db.LegacyImportRuns.AsNoTracking().Include(row => row.Snapshot).SingleAsync(row => row.Id == runId, ct);
                if (!run.Snapshot.IsCurrentBaseline)
                {
                    execution.Status = UnifiedLegacyRefreshStatus.Rejected;
                    execution.SourceStageStatus = "Rejected";
                    execution.FailureCode = "OlderSnapshot";
                    execution.CompletedAtUtc = clock.UtcNow;
                    execution.UpdatedAtUtc = execution.CompletedAtUtc.Value;
                    await db.SaveChangesAsync(ct);
                    return await BuildResponseAsync(execution, ct);
                }
                execution.SourceStageStatus = "Completed";
                execution.CurrentStage = "Products";
                execution.UpdatedAtUtc = clock.UtcNow;
                await db.SaveChangesAsync(ct);
            }

            if (execution.ProductsStageStatus != "Completed")
            {
                SetStage(execution, "Products", "Running", clock.UtcNow); await db.SaveChangesAsync(ct);
                var result = await WithScopeAsync((services, token) => services.GetRequiredService<ILegacyImportService>().PromoteProductsAsync(execution.LegacyImportRunId!.Value, token), ct);
                execution.ProductsResultJson = JsonSerializer.Serialize(result, JsonOptions);
                execution.ProductsStageStatus = "Completed"; execution.CurrentStage = "Inventory"; execution.UpdatedAtUtc = clock.UtcNow;
                await db.SaveChangesAsync(ct);
            }
            if (execution.InventoryStageStatus != "Completed")
            {
                SetStage(execution, "Inventory", "Running", clock.UtcNow); await db.SaveChangesAsync(ct);
                var result = await WithScopeAsync((services, token) => services.GetRequiredService<ILegacyOpeningStockImportService>().ImportAsync(execution.LegacyImportRunId!.Value, token), ct);
                execution.InventoryResultJson = JsonSerializer.Serialize(result, JsonOptions);
                execution.InventoryStageStatus = "Completed"; execution.CurrentStage = "CustomersSuppliersPurchasesSalesFinance"; execution.UpdatedAtUtc = clock.UtcNow;
                await db.SaveChangesAsync(ct);
            }
            if (execution.BusinessStageStatus != "Completed")
            {
                SetStage(execution, "CustomersSuppliersPurchasesSalesFinance", "Running", clock.UtcNow); await db.SaveChangesAsync(ct);
                var result = await WithScopeAsync((services, token) => services.GetRequiredService<ILegacyBusinessImportService>().ImportAsync(execution.LegacyImportRunId!.Value, token), ct);
                execution.BusinessResultJson = JsonSerializer.Serialize(result, JsonOptions);
                execution.BusinessStageStatus = "Completed"; execution.CurrentStage = "Reconciliation"; execution.UpdatedAtUtc = clock.UtcNow;
                await db.SaveChangesAsync(ct);
            }

            execution.CurrentStage = "Completed";
            execution.Status = UnifiedLegacyRefreshStatus.Completed;
            execution.FailureCode = null;
            execution.CompletedAtUtc = clock.UtcNow;
            execution.UpdatedAtUtc = execution.CompletedAtUtc.Value;
            await db.SaveChangesAsync(ct);
        }
        catch (Exception exception)
        {
            logger.LogError("Unified legacy refresh {ExecutionId} stopped during {Stage} ({ExceptionType}).", execution.Id, execution.CurrentStage, exception.GetType().Name);
            execution.Status = UnifiedLegacyRefreshStatus.Failed;
            execution.FailureCode = execution.CurrentStage switch
            {
                "ValidatingAndStaging" => "SourceStageFailed",
                "Products" => "ProductsStageFailed",
                "Inventory" => "InventoryStageFailed",
                "CustomersSuppliersPurchasesSalesFinance" => "BusinessStageFailed",
                _ => "ReconciliationStageFailed"
            };
            SetStageStatus(execution, execution.CurrentStage, "Failed");
            execution.UpdatedAtUtc = clock.UtcNow;
            try
            {
                await db.SaveChangesAsync(CancellationToken.None);
            }
            catch (DbUpdateException) when (execution.LegacyImportRunId.HasValue)
            {
                // A duplicate execution for the same run already exists; the
                // failure state cannot also claim that run id. Detach the
                // duplicate and return the surviving execution instead of 500.
                var duplicateRunId = execution.LegacyImportRunId.Value;
                var duplicateExecutionId = execution.Id;
                db.Entry(execution).State = EntityState.Detached;
                await db.UnifiedLegacyRefreshExecutions.Where(row => row.Id == duplicateExecutionId).ExecuteDeleteAsync(CancellationToken.None);
                var surviving = await db.UnifiedLegacyRefreshExecutions.AsNoTracking()
                    .Where(row => row.Id != execution.Id && row.LegacyImportRunId == duplicateRunId)
                    .OrderByDescending(row => row.StartedAtUtc).FirstOrDefaultAsync(CancellationToken.None);
                if (surviving is not null) return await BuildResponseAsync(surviving, CancellationToken.None);
                throw;
            }
        }
        return await BuildResponseAsync(execution, CancellationToken.None);
    }

    private async Task<UnifiedLegacyRefreshResponse> BuildResponseAsync(UnifiedLegacyRefreshExecution execution, CancellationToken ct)
    {
        var source = execution.LegacyImportRunId is Guid runId
            ? await db.LegacyImportRuns.AsNoTracking().Include(row => row.Snapshot).SingleOrDefaultAsync(row => row.Id == runId, ct)
            : null;
        var lastSuccessful = await db.UnifiedLegacyRefreshExecutions.AsNoTracking()
            .Where(row => row.Status == UnifiedLegacyRefreshStatus.Completed)
            .MaxAsync(row => (DateTimeOffset?)row.CompletedAtUtc, ct);
        return new(execution.Id, execution.LegacyImportRunId, execution.BackupFileName, execution.MappingVersion,
            execution.Status.ToString(), execution.CurrentStage, execution.SourceStageStatus, execution.ProductsStageStatus,
            execution.InventoryStageStatus, execution.BusinessStageStatus, execution.FailureCode,
            execution.SourceLineageId, execution.SourceDatabaseName, execution.SnapshotFingerprint,
            execution.SourceBackupStartedAtUtc, source?.Snapshot.CapturedAtUtc, source?.Snapshot.IsCurrentBaseline ?? false,
            source?.ProductRowCount ?? 0, source?.InventoryRowCount ?? 0, source?.CustomerRowCount ?? 0,
            source?.SupplierRowCount ?? 0, source?.ProductSupplierRowCount ?? 0, source?.FinancialEvidenceRowCount ?? 0,
            Json(execution.ProductsResultJson), Json(execution.InventoryResultJson), Json(execution.BusinessResultJson),
            execution.AttemptCount, execution.StartedAtUtc, execution.UpdatedAtUtc, execution.CompletedAtUtc, lastSuccessful);
    }

    private async Task<T> WithScopeAsync<T>(Func<IServiceProvider, CancellationToken, Task<T>> action, CancellationToken ct)
    {
        await using var scope = scopeFactory.CreateAsyncScope();
        return await action(scope.ServiceProvider, ct);
    }

    private async Task<AdvisoryLock> AcquireLockAsync(CancellationToken ct)
    {
        await db.Database.OpenConnectionAsync(ct);
        var connection = db.Database.GetDbConnection();
        await using var command = connection.CreateCommand();
        command.CommandText = LockSql;
        if (!Convert.ToBoolean(await command.ExecuteScalarAsync(ct)))
        {
            await db.Database.CloseConnectionAsync();
            throw new ApplicationConflictException("يوجد تحديث موحد شغال بالفعل. راجع حالة التشغيل الحالية واستأنفها بعد انتهائها.");
        }
        return new AdvisoryLock(db, UnlockSql);
    }

    private void EnsurePreCutover()
    {
        if (GetMode().CanUpdateAll) return;
        throw new ApplicationBlockedException("تحديث النسخ القديمة متوقف في وضع PharmaCore التشغيلي لحماية البيانات الحديثة.", ["LEGACY_REFRESH_DISABLED_AFTER_CUTOVER"]);
    }

    private void Require(string permission)
    {
        if (!user.HasPermission(permission)) throw new ApplicationForbiddenException();
    }

    private static void ValidateFileName(string fileName)
    {
        if (string.IsNullOrWhiteSpace(fileName) || !string.Equals(Path.GetFileName(fileName), fileName, StringComparison.Ordinal)
            || !fileName.EndsWith(".bak", StringComparison.OrdinalIgnoreCase))
            throw new ApplicationValidationException(new Dictionary<string, string[]> { ["backupFileName"] = ["اختار ملف .bak من قائمة النسخ المتاحة."] });
    }

    private static void SetStage(UnifiedLegacyRefreshExecution execution, string stage, string status, DateTimeOffset now)
    {
        execution.CurrentStage = stage; execution.Status = UnifiedLegacyRefreshStatus.Running;
        SetStageStatus(execution, stage, status); execution.UpdatedAtUtc = now;
    }

    private static void SetStageStatus(UnifiedLegacyRefreshExecution execution, string stage, string status)
    {
        if (stage == "ValidatingAndStaging") execution.SourceStageStatus = status;
        else if (stage == "Products") execution.ProductsStageStatus = status;
        else if (stage == "Inventory") execution.InventoryStageStatus = status;
        else if (stage == "CustomersSuppliersPurchasesSalesFinance") execution.BusinessStageStatus = status;
    }

    private static JsonElement? Json(string? value)
    {
        if (string.IsNullOrWhiteSpace(value)) return null;
        using var document = JsonDocument.Parse(value);
        return document.RootElement.Clone();
    }

    private static string NormalizeMode(string? mode) => string.Equals(mode, "PreCutover", StringComparison.OrdinalIgnoreCase) ? "PreCutover" : "PostCutover";
    private static string? Clean(string? value) => string.IsNullOrWhiteSpace(value) ? null : value.Trim();

    private sealed class AdvisoryLock(PharmaCoreDbContext dbContext, string unlockSql) : IAsyncDisposable
    {
        public async ValueTask DisposeAsync()
        {
            try
            {
                await using var command = dbContext.Database.GetDbConnection().CreateCommand();
                command.CommandText = unlockSql;
                await command.ExecuteScalarAsync(CancellationToken.None);
            }
            finally { await dbContext.Database.CloseConnectionAsync(); }
        }
    }
}
