namespace PharmaCore.Api.Modules.Inventory.Interfaces;

public interface ILegacyOpeningStockImportService
{
    Task<LegacyOpeningStockImportResult> ImportAsync(Guid runId, CancellationToken cancellationToken = default);
    Task<LegacyOpeningStockImportResult> PreviewAsync(Guid runId, CancellationToken cancellationToken = default);
}

public sealed record LegacyOpeningStockImportResult(Guid RunId, int SourceRows, int ImportedRows, int ExceptionRows,
    int Positions, int Stores, int PrimaryStoreCount, decimal ImportedQuantity, int RefreshedPositions, int MovementProtectedPositions,
    IReadOnlyList<LegacyOpeningStockException> Exceptions);

public sealed record LegacyOpeningStockException(string SourceRecordId, string Reason);
