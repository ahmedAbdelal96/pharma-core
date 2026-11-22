using PharmaCore.Api.Modules.SystemSettings.DTOs;

namespace PharmaCore.Api.Modules.SystemSettings.Interfaces;

public interface IReceiptTemplateReader
{
    Task<ReceiptTemplateSnapshot?> ReadAsync(CancellationToken cancellationToken = default);
}
