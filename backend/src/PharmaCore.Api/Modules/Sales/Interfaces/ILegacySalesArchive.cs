using PharmaCore.Api.Common.Pagination;
using PharmaCore.Api.Modules.LegacyImport.Entities;
using PharmaCore.Api.Modules.Sales.DTOs;

namespace PharmaCore.Api.Modules.Sales.Interfaces;

public interface ILegacySalesArchive
{
    Task<LegacySalesImportResult> ImportAsync(string lineage, IReadOnlyList<LegacyBusinessObservation> rows, bool apply, CancellationToken cancellationToken = default);
    Task<PagedResult<LegacySalesSummaryResponse>> QueryAsync(QueryLegacySalesRequest request, CancellationToken cancellationToken = default);
    Task<LegacySalesDetailResponse> GetAsync(Guid id, CancellationToken cancellationToken = default);
    Task<LegacySalesArchiveCounts> CountsAsync(CancellationToken cancellationToken = default);
}
