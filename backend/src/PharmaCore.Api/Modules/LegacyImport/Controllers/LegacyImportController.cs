using Microsoft.AspNetCore.Mvc;
using PharmaCore.Api.Common.Authorization;
using PharmaCore.Api.Common.Pagination;
using PharmaCore.Api.Modules.LegacyImport.DTOs;
using PharmaCore.Api.Modules.LegacyImport.Interfaces;
using PharmaCore.Api.Modules.Inventory.Interfaces;
using PharmaCore.Api.Common.Exceptions;

namespace PharmaCore.Api.Modules.LegacyImport.Controllers;

[ApiController, Route("api/legacy-import")]
public sealed class LegacyImportController(ILegacyImportService service, ILegacyOpeningStockImportService stockImport,
    ILegacyBusinessImportService businessImport, IUnifiedLegacyRefreshService unified) : ControllerBase
{
    [HttpGet("backups"), RequirePermission("legacy.staging.view")]
    public Task<IReadOnlyList<LegacyBackupResponse>> Backups(CancellationToken cancellationToken) => service.GetBackupsAsync(cancellationToken);

    [HttpGet("mode"), RequirePermission("legacy.staging.view")]
    public LegacyRefreshModeResponse Mode() => unified.GetMode();

    [HttpPost("upload"), RequirePermission("legacy.import.initiate"), RequestSizeLimit(5L * 1024 * 1024 * 1024), RequestFormLimits(MultipartBodyLengthLimit = 5L * 1024 * 1024 * 1024)]
    public Task<LegacyBackupResponse> Upload(IFormFile file, CancellationToken cancellationToken) { RequirePreCutover(); return service.UploadBackupAsync(file, cancellationToken); }

    [HttpPost("refresh"), RequirePermission("legacy.import.initiate")]
    public Task<LegacyImportRunResponse> Refresh(RefreshLegacyBackupRequest request, CancellationToken cancellationToken) { RequirePreCutover(); return service.RefreshAsync(request, cancellationToken); }

    [HttpPost("workflows"), RequirePermission("legacy.import.initiate")]
    public Task<UnifiedLegacyRefreshResponse> StartUnified(StartUnifiedLegacyRefreshRequest request, CancellationToken cancellationToken) => unified.StartAsync(request, cancellationToken);

    [HttpGet("workflows/latest"), RequirePermission("legacy.staging.view")]
    public Task<UnifiedLegacyRefreshResponse?> LatestUnified(CancellationToken cancellationToken) => unified.GetLatestAsync(cancellationToken);

    [HttpGet("workflows/{executionId:guid}"), RequirePermission("legacy.staging.view")]
    public Task<UnifiedLegacyRefreshResponse> UnifiedStatus(Guid executionId, CancellationToken cancellationToken) => unified.GetAsync(executionId, cancellationToken);

    [HttpPost("workflows/{executionId:guid}/retry"), RequirePermission("legacy.import.initiate")]
    public Task<UnifiedLegacyRefreshResponse> RetryUnified(Guid executionId, CancellationToken cancellationToken) => unified.RetryAsync(executionId, cancellationToken);

    [HttpGet("runs/latest"), RequirePermission("legacy.staging.view")]
    public Task<LegacyImportRunResponse?> Latest(CancellationToken cancellationToken) => service.GetLatestRunAsync(cancellationToken);

    [HttpGet("runs/{runId:guid}/changes"), RequirePermission("legacy.staging.view")]
    public Task<PagedResult<LegacyImportChangeResponse>> Changes(Guid runId, [FromQuery] QueryLegacyImportChangesRequest request, CancellationToken cancellationToken) => service.GetChangesAsync(runId, request, cancellationToken);

    [HttpGet("runs/{runId:guid}/products/readiness"), RequirePermission("legacy.staging.view")]
    public Task<PagedResult<LegacyProductReadinessResponse>> ProductReadiness(Guid runId, [FromQuery] int page = 1, [FromQuery] int pageSize = 25, [FromQuery] string? status = "REVIEW", CancellationToken cancellationToken = default)
        => service.GetProductReadinessAsync(runId, page, pageSize, status, cancellationToken);

    [HttpGet("products/{productId:guid}/archive-history"), RequirePermission("legacy.staging.view")]
    public Task<LegacyProductArchiveHistoryResponse> ProductArchiveHistory(Guid productId, [FromQuery] int page = 1, [FromQuery] int pageSize = 25, CancellationToken cancellationToken = default)
        => service.GetProductArchiveHistoryAsync(productId, page, pageSize, cancellationToken);

    [HttpPost("runs/{runId:guid}/products"), RequirePermission("legacy.import.initiate")]
    public Task<LegacyProductPromotionResponse> PromoteProducts(Guid runId, CancellationToken cancellationToken) { RequirePreCutover(); return service.PromoteProductsAsync(runId, cancellationToken); }

    [HttpGet("runs/{runId:guid}/inventory"), RequirePermission("legacy.staging.view")]
    public Task<LegacyOpeningStockImportResult> PreviewInventory(Guid runId, CancellationToken cancellationToken) => stockImport.PreviewAsync(runId, cancellationToken);

    [HttpPost("runs/{runId:guid}/inventory"), RequirePermission("legacy.import.initiate")]
    public Task<LegacyOpeningStockImportResult> ImportInventory(Guid runId, CancellationToken cancellationToken) { RequirePreCutover(); return stockImport.ImportAsync(runId, cancellationToken); }

    [HttpGet("runs/{runId:guid}/business"), RequirePermission("legacy.staging.view")]
    public Task<LegacyBusinessImportResponse> PreviewBusiness(Guid runId, CancellationToken cancellationToken) => businessImport.PreviewAsync(runId, cancellationToken);

    [HttpPost("runs/{runId:guid}/business"), RequirePermission("legacy.import.initiate")]
    public Task<LegacyBusinessImportResponse> ImportBusiness(Guid runId, CancellationToken cancellationToken) { RequirePreCutover(); return businessImport.ImportAsync(runId, cancellationToken); }

    private void RequirePreCutover()
    {
        if (!unified.GetMode().CanUpdateAll)
            throw new ApplicationBlockedException("تحديث النسخ القديمة متوقف في وضع PharmaCore التشغيلي لحماية البيانات الحديثة.", ["LEGACY_REFRESH_DISABLED_AFTER_CUTOVER"]);
    }
}
