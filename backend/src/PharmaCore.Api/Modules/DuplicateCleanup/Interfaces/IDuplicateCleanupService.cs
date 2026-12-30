using PharmaCore.Api.Modules.DuplicateCleanup.DTOs;

namespace PharmaCore.Api.Modules.DuplicateCleanup.Interfaces;

public interface IDuplicateCleanupService
{
    Task<IReadOnlyList<DuplicateCandidateResponse>> GetCandidatesAsync(string? entityType, int limit, CancellationToken cancellationToken = default);
    Task<DuplicatePreviewResponse> PreviewAsync(string entityType, Guid loserId, Guid survivorId, CancellationToken cancellationToken = default);
    Task<DuplicateMergeResponse> MergeAsync(DuplicateMergeRequest request, CancellationToken cancellationToken = default);
}
