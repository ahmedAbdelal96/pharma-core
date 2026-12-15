using Microsoft.AspNetCore.Mvc;
using PharmaCore.Api.Common.Authorization;
using PharmaCore.Api.Common.Pagination;
using PharmaCore.Api.Modules.LegacyImport.DTOs;
using PharmaCore.Api.Modules.LegacyImport.Interfaces;
using PharmaCore.Api.Modules.Inventory.Interfaces;

namespace PharmaCore.Api.Modules.LegacyImport.Controllers;

[ApiController, Route("api/legacy-import")]
public sealed class LegacyImportController(ILegacyImportService service, ILegacyOpeningStockImportService stockImport, ILegacyBusinessImportService businessImport) : ControllerBase
{
    [HttpGet("backups"), RequirePermission("legacy.staging.view")]
    public Task<IReadOnlyList<LegacyBackupResponse>> Backups(CancellationToken cancellationToken) => service.GetBackupsAsync(cancellationToken);

    [HttpPost("upload"), RequirePermission("legacy.import.initiate"), RequestSizeLimit(5L * 1024 * 1024 * 1024), RequestFormLimits(MultipartBodyLengthLimit = 5L * 1024 * 1024 * 1024)]
    public Task<LegacyBackupResponse> Upload(IFormFile file, CancellationToken cancellationToken) => service.UploadBackupAsync(file, cancellationToken);

    [HttpPost("refresh"), RequirePermission("legacy.import.initiate")]
    public Task<LegacyImportRunResponse> Refresh(RefreshLegacyBackupRequest request, CancellationToken cancellationToken) => service.RefreshAsync(request, cancellationToken);

    [HttpGet("runs/latest"), RequirePermission("legacy.staging.view")]
    public Task<LegacyImportRunResponse> Latest(CancellationToken cancellationToken) => service.GetLatestRunAsync(cancellationToken);

    [HttpGet("runs/{runId:guid}/changes"), RequirePermission("legacy.staging.view")]
    public Task<PagedResult<LegacyImportChangeResponse>> Changes(Guid runId, [FromQuery] QueryLegacyImportChangesRequest request, CancellationToken cancellationToken) => service.GetChangesAsync(runId, request, cancellationToken);

    [HttpGet("runs/{runId:guid}/products/readiness"), RequirePermission("legacy.staging.view")]
    public Task<PagedResult<LegacyProductReadinessResponse>> ProductReadiness(Guid runId, [FromQuery] int page = 1, [FromQuery] int pageSize = 25, [FromQuery] string? status = "REVIEW", CancellationToken cancellationToken = default)
        => service.GetProductReadinessAsync(runId, page, pageSize, status, cancellationToken);

    [HttpPost("runs/{runId:guid}/products"), RequirePermission("legacy.import.initiate")]
    public Task<LegacyProductPromotionResponse> PromoteProducts(Guid runId, CancellationToken cancellationToken) => service.PromoteProductsAsync(runId, cancellationToken);

    [HttpGet("runs/{runId:guid}/inventory"), RequirePermission("legacy.staging.view")]
    public Task<LegacyOpeningStockImportResult> PreviewInventory(Guid runId, CancellationToken cancellationToken) => stockImport.PreviewAsync(runId, cancellationToken);

    [HttpPost("runs/{runId:guid}/inventory"), RequirePermission("legacy.import.initiate")]
    public Task<LegacyOpeningStockImportResult> ImportInventory(Guid runId, CancellationToken cancellationToken) => stockImport.ImportAsync(runId, cancellationToken);

    [HttpGet("runs/{runId:guid}/business"), RequirePermission("legacy.staging.view")]
    public Task<LegacyBusinessImportResponse> PreviewBusiness(Guid runId, CancellationToken cancellationToken) => businessImport.PreviewAsync(runId, cancellationToken);

    [HttpPost("runs/{runId:guid}/business"), RequirePermission("legacy.import.initiate")]
    public Task<LegacyBusinessImportResponse> ImportBusiness(Guid runId, CancellationToken cancellationToken) => businessImport.ImportAsync(runId, cancellationToken);
}
