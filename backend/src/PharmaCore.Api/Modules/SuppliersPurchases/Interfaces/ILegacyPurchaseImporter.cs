using PharmaCore.Api.Modules.SuppliersPurchases.DTOs;
using PharmaCore.Api.Modules.LegacyImport.Entities;

namespace PharmaCore.Api.Modules.SuppliersPurchases.Interfaces;

public interface ILegacyPurchaseImporter
{
    Task<LegacyPurchaseImportResult> ImportAsync(string sourceLineageId, IReadOnlyList<LegacyBusinessObservation> rows, bool apply, CancellationToken cancellationToken = default);
}
