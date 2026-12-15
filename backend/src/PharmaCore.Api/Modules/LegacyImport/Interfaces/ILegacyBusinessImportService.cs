using PharmaCore.Api.Modules.LegacyImport.DTOs;

namespace PharmaCore.Api.Modules.LegacyImport.Interfaces;

public interface ILegacyBusinessImportService
{
    Task<LegacyBusinessImportResponse> PreviewAsync(Guid runId, CancellationToken cancellationToken = default);
    Task<LegacyBusinessImportResponse> ImportAsync(Guid runId, CancellationToken cancellationToken = default);
}
