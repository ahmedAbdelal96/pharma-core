using PharmaCore.Api.Common.Pagination;
using PharmaCore.Api.Modules.CashFinancial.DTOs;
using PharmaCore.Api.Modules.LegacyImport.Entities;

namespace PharmaCore.Api.Modules.CashFinancial.Interfaces;

public interface ILegacyFinancialArchive
{
    Task<LegacyFinancialImportResult> ImportAsync(string sourceLineageId, IReadOnlyList<LegacyBusinessObservation> rows, bool apply, CancellationToken cancellationToken = default);
    Task<PagedResult<LegacyFinancialEvidenceResponse>> QueryAsync(QueryLegacyFinancialEvidenceRequest request, CancellationToken cancellationToken = default);
    Task<LegacyFinancialEvidenceDetailResponse> GetAsync(Guid id, CancellationToken cancellationToken = default);
    Task<LegacyFinancialReconciliationResponse> ReconcileAsync(Guid runId, CancellationToken cancellationToken = default);
    Task<LegacyFinancialEvidenceDetailResponse> ReviewDeferredAsync(Guid id, ReviewLegacyFinancialEvidenceRequest request, CancellationToken cancellationToken = default);
}
