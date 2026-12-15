using PharmaCore.Api.Modules.Customers.DTOs;

namespace PharmaCore.Api.Modules.Customers.Interfaces;

public interface ILegacyCustomerImporter
{
    Task<LegacyCustomerImportResult> ImportAsync(IReadOnlyList<LegacyCustomerImportRow> rows, bool apply, CancellationToken cancellationToken = default);
}
