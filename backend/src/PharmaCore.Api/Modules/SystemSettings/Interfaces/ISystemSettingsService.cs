using PharmaCore.Api.Modules.SystemSettings.DTOs;

namespace PharmaCore.Api.Modules.SystemSettings.Interfaces;

public interface ISystemSettingsService
{
    Task<PharmacyProfileResponse> GetProfileAsync(CancellationToken cancellationToken = default);
    Task<PharmacyProfileResponse> UpdateProfileAsync(UpdatePharmacyProfileRequest request, CancellationToken cancellationToken = default);
    Task<ReceiptPrintConfigResponse> GetReceiptPrintConfigAsync(CancellationToken cancellationToken = default);
    Task<ReceiptPrintConfigResponse> UpdateReceiptPrintConfigAsync(UpdateReceiptPrintConfigRequest request, CancellationToken cancellationToken = default);
    Task<BarcodeLabelConfigResponse> GetBarcodeLabelConfigAsync(CancellationToken cancellationToken = default);
    Task<BarcodeLabelConfigResponse> UpdateBarcodeLabelConfigAsync(UpdateBarcodeLabelConfigRequest request, CancellationToken cancellationToken = default);
    Task<SystemSettingsSummaryResponse> GetSummaryAsync(CancellationToken cancellationToken = default);
}
