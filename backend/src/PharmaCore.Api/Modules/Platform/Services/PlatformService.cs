using Microsoft.EntityFrameworkCore;
using PharmaCore.Api.Infrastructure.Database;
using PharmaCore.Api.Modules.Platform.DTOs;
using PharmaCore.Api.Modules.Platform.Interfaces;

namespace PharmaCore.Api.Modules.Platform.Services;

public sealed class PlatformService(
    PharmaCoreDbContext dbContext,
    IHostEnvironment hostEnvironment) : IPlatformService
{
    public async Task<PlatformStatusResponse> GetStatusAsync(CancellationToken cancellationToken)
    {
        var connected = await dbContext.Database.CanConnectAsync(cancellationToken);
        var installation = connected
            ? await dbContext.PlatformInstallations.AsNoTracking().SingleAsync(cancellationToken)
            : null;

        return new PlatformStatusResponse(
            installation?.ProductName ?? "PharmaCore",
            installation?.EnvironmentName ?? hostEnvironment.EnvironmentName,
            "PostgreSQL",
            connected,
            DateTimeOffset.UtcNow);
    }
}
