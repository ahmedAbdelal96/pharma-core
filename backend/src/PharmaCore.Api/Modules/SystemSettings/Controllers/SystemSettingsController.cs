using Microsoft.AspNetCore.Mvc;
using PharmaCore.Api.Common.Authorization;
using PharmaCore.Api.Modules.SystemSettings.DTOs;
using PharmaCore.Api.Modules.SystemSettings.Interfaces;

namespace PharmaCore.Api.Modules.SystemSettings.Controllers;

[ApiController]
[Route("api/system-settings")]
public sealed class SystemSettingsController(ISystemSettingsService service) : ControllerBase
{
    [HttpGet("profile")]
    [RequirePermission("settings.profile.view")]
    public async Task<ActionResult<PharmacyProfileResponse>> GetProfile(CancellationToken cancellationToken) => Ok(await service.GetProfileAsync(cancellationToken));

    [HttpPut("profile")]
    [RequirePermission("settings.profile.edit")]
    public async Task<ActionResult<PharmacyProfileResponse>> UpdateProfile(UpdatePharmacyProfileRequest request, CancellationToken cancellationToken) => Ok(await service.UpdateProfileAsync(request, cancellationToken));

    [HttpGet("receipt-print")]
    [RequirePermission("settings.profile.view")]
    public async Task<ActionResult<ReceiptPrintConfigResponse>> GetReceipt(CancellationToken cancellationToken) => Ok(await service.GetReceiptPrintConfigAsync(cancellationToken));

    [HttpPut("receipt-print")]
    [RequirePermission("settings.printing.edit")]
    public async Task<ActionResult<ReceiptPrintConfigResponse>> UpdateReceipt(UpdateReceiptPrintConfigRequest request, CancellationToken cancellationToken) => Ok(await service.UpdateReceiptPrintConfigAsync(request, cancellationToken));

    [HttpGet("barcode-label")]
    [RequirePermission("settings.profile.view")]
    public async Task<ActionResult<BarcodeLabelConfigResponse>> GetBarcode(CancellationToken cancellationToken) => Ok(await service.GetBarcodeLabelConfigAsync(cancellationToken));

    [HttpPut("barcode-label")]
    [RequirePermission("settings.barcode.edit")]
    public async Task<ActionResult<BarcodeLabelConfigResponse>> UpdateBarcode(UpdateBarcodeLabelConfigRequest request, CancellationToken cancellationToken) => Ok(await service.UpdateBarcodeLabelConfigAsync(request, cancellationToken));

    [HttpGet("summary")]
    [RequirePermission("settings.profile.view")]
    public async Task<ActionResult<SystemSettingsSummaryResponse>> GetSummary(CancellationToken cancellationToken) => Ok(await service.GetSummaryAsync(cancellationToken));
}
