using Microsoft.EntityFrameworkCore;
using PharmaCore.Api.Common.Exceptions;
using PharmaCore.Api.Infrastructure.Database;
using PharmaCore.Api.Modules.Platform.DTOs;
using PharmaCore.Api.Modules.Platform.Interfaces;

namespace PharmaCore.Api.Modules.Platform.Services;

public sealed class PlatformService(
    PharmaCoreDbContext dbContext,
    IHostEnvironment hostEnvironment,
    ILogger<PlatformService> logger) : IPlatformService
{
    public async Task<PlatformStatusResponse> GetStatusAsync(CancellationToken cancellationToken)
    {
        var connected = await dbContext.Database.CanConnectAsync(cancellationToken);
        if (!connected)
        {
            return new PlatformStatusResponse(
                "PharmaCore",
                hostEnvironment.EnvironmentName,
                "PostgreSQL",
                false,
                DateTimeOffset.UtcNow);
        }

        var installations = await dbContext.PlatformInstallations
            .AsNoTracking()
            .OrderBy(installation => installation.Id)
            .Take(2)
            .ToListAsync(cancellationToken);

        if (installations.Count == 0)
        {
            logger.LogError("Platform installation metadata is missing.");
            throw new ApplicationDataIntegrityException("Platform installation metadata is missing.");
        }

        if (installations.Count > 1)
        {
            logger.LogError("Platform installation metadata is inconsistent: more than one record exists.");
            throw new ApplicationDataIntegrityException("Platform installation metadata is inconsistent.");
        }

        return new PlatformStatusResponse(
            installations[0].ProductName,
            hostEnvironment.EnvironmentName,
            "PostgreSQL",
            connected,
            DateTimeOffset.UtcNow);
    }
}
