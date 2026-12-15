using PharmaCore.Api.Modules.SuppliersPurchases.DTOs;

namespace PharmaCore.Api.Modules.SuppliersPurchases.Interfaces;

public interface ILegacySupplierImporter
{
    Task<LegacySupplierImportResult> ImportAsync(IReadOnlyList<LegacySupplierImportRow> suppliers, IReadOnlyList<LegacySupplierProductImportRow> associations, bool apply, CancellationToken cancellationToken = default);
}
