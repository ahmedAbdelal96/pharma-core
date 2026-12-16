using Microsoft.EntityFrameworkCore;
using PharmaCore.Api.Common.Exceptions;
using PharmaCore.Api.Common.Logging;
using PharmaCore.Api.Common.Pagination;
using PharmaCore.Api.Common.Time;
using PharmaCore.Api.Infrastructure.Database;
using PharmaCore.Api.Modules.Platform.DTOs;
using PharmaCore.Api.Modules.Platform.Interfaces;

namespace PharmaCore.Api.Modules.Platform.Services;

public sealed class PlatformService(
    PharmaCoreDbContext dbContext,
    IHostEnvironment hostEnvironment,
    IDailyLogReader dailyLogReader,
    ILogger<PlatformService> logger,
    IClock clock,
    IPharmacyCalendar pharmacyCalendar) : IPlatformService
{
    public PlatformBusinessTimeResponse GetBusinessTime()
    {
        var now = clock.UtcNow;
        return new(pharmacyCalendar.GetBusinessDate(now), pharmacyCalendar.TimeZoneId, now);
    }

    public async Task<PlatformStatusResponse> GetStatusAsync(CancellationToken cancellationToken)
    {
        var connected = await dbContext.Database.CanConnectAsync(cancellationToken);
        if (!connected)
        {
            return new PlatformStatusResponse("PharmaCore", hostEnvironment.EnvironmentName, "PostgreSQL", false, DateTimeOffset.UtcNow);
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

        return new PlatformStatusResponse(installations[0].ProductName, hostEnvironment.EnvironmentName, "PostgreSQL", connected, DateTimeOffset.UtcNow);
    }

    public Task<DatabaseIdentityResponse> GetDatabaseIdentityAsync(CancellationToken cancellationToken)
    {
        var dbConnection = dbContext.Database.GetDbConnection();
        var databaseName = dbConnection.Database ?? string.Empty;
        var provider = dbContext.Database.ProviderName ?? "PostgreSQL";

        var isDisposable = !string.IsNullOrWhiteSpace(databaseName)
            && (databaseName.Equals("pharmacore_test", StringComparison.OrdinalIgnoreCase)
                || databaseName.StartsWith("pharmacore_test_", StringComparison.OrdinalIgnoreCase)
                || databaseName.EndsWith("_test", StringComparison.OrdinalIgnoreCase))
            && !databaseName.Contains("dev", StringComparison.OrdinalIgnoreCase)
            && !databaseName.Contains("prod", StringComparison.OrdinalIgnoreCase)
            && !databaseName.Contains("staging", StringComparison.OrdinalIgnoreCase)
            && !databaseName.Contains("legacy", StringComparison.OrdinalIgnoreCase);

        return Task.FromResult(new DatabaseIdentityResponse(databaseName, provider, isDisposable, DateTimeOffset.UtcNow));
    }

    public async Task<PlatformLogsResponse> QueryLogsAsync(QueryPlatformLogsRequest request, CancellationToken cancellationToken)
    {
        var allowedLevels = new HashSet<string>(StringComparer.OrdinalIgnoreCase) { "Information", "Warning", "Error", "Critical", "Debug", "Trace" };
        if (!string.IsNullOrWhiteSpace(request.Level) && !allowedLevels.Contains(request.Level.Trim()))
        {
            throw new ApplicationValidationException(new Dictionary<string, string[]> { ["level"] = ["مستوى السجل غير معتمد."] });
        }

        var pageRequest = new PageRequest(request.Page, request.PageSize);
        var date = request.Date ?? dailyLogReader.CurrentDate;
        var result = await dailyLogReader.QueryAsync(date, request.Level, request.Search, pageRequest, cancellationToken);
        return new PlatformLogsResponse(
            result.Page.Items.Select(MapLog).ToList(),
            result.Page.Page,
            result.Page.PageSize,
            result.Page.TotalCount,
            result.Page.TotalPages,
            new PlatformLogSummaryResponse(result.Summary.Total, result.Summary.Information, result.Summary.Warning, result.Summary.Error, result.Summary.Critical, result.Summary.Other),
            result.Date.ToString("yyyy-MM-dd"));
    }

    public async Task<IReadOnlyList<PlatformLogDayResponse>> GetLogDaysAsync(CancellationToken cancellationToken)
        => (await dailyLogReader.GetDaysAsync(cancellationToken)).Select(item => new PlatformLogDayResponse(item.Date.ToString("yyyy-MM-dd"), item.EntryCount)).ToList();

    private static PlatformLogResponse MapLog(DailyLogItem item)
    {
        static string? Get(IReadOnlyDictionary<string, string> properties, string key)
            => properties.TryGetValue(key, out var value) && !string.IsNullOrWhiteSpace(value) ? value : null;

        return new PlatformLogResponse(
            item.Id,
            item.TimestampUtc,
            item.Level,
            item.Category,
            item.EventId,
            item.Message,
            item.ExceptionType,
            item.ExceptionMessage,
            Get(item.Properties, "Method"),
            Get(item.Properties, "Path"),
            int.TryParse(Get(item.Properties, "StatusCode"), out var statusCode) ? statusCode : null,
            double.TryParse(Get(item.Properties, "DurationMs"), out var durationMs) ? durationMs : null,
            Get(item.Properties, "CorrelationId"),
            Get(item.Properties, "UserId"));
    }
}
