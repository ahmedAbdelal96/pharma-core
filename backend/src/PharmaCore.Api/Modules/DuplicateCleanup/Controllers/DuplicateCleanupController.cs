using Microsoft.AspNetCore.Mvc;
using PharmaCore.Api.Common.Authorization;
using PharmaCore.Api.Modules.DuplicateCleanup.DTOs;
using PharmaCore.Api.Modules.DuplicateCleanup.Interfaces;

namespace PharmaCore.Api.Modules.DuplicateCleanup.Controllers;

[ApiController, Route("api/duplicates")]
public sealed class DuplicateCleanupController(IDuplicateCleanupService service) : ControllerBase
{
    [HttpGet("candidates"), RequirePermission("duplicates.review")]
    public Task<IReadOnlyList<DuplicateCandidateResponse>> Candidates(
        [FromQuery] string? entityType,
        [FromQuery] int limit = 100,
        CancellationToken cancellationToken = default)
        => service.GetCandidatesAsync(entityType, limit, cancellationToken);

    [HttpGet("preview"), RequirePermission("duplicates.review")]
    public Task<DuplicatePreviewResponse> Preview(
        [FromQuery] string entityType,
        [FromQuery] Guid loserId,
        [FromQuery] Guid survivorId,
        CancellationToken cancellationToken = default)
        => service.PreviewAsync(entityType, loserId, survivorId, cancellationToken);

    [HttpPost("merge"), RequirePermission("duplicates.merge")]
    public Task<DuplicateMergeResponse> Merge(DuplicateMergeRequest request, CancellationToken cancellationToken = default)
        => service.MergeAsync(request, cancellationToken);
}
