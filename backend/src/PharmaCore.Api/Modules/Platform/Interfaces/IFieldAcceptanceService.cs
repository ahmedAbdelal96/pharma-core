using PharmaCore.Api.Modules.Platform.DTOs;

namespace PharmaCore.Api.Modules.Platform.Interfaces;

public interface IFieldAcceptanceService
{
    Task<FieldAcceptanceResponse> GetAsync(CancellationToken cancellationToken = default);
    Task<FieldAcceptanceResponse> AttestAsync(string itemCode, FieldAcceptanceAttestationRequest request, CancellationToken cancellationToken = default);
}
