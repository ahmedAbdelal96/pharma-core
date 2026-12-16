namespace PharmaCore.Api.Modules.Platform.DTOs;

public sealed record PlatformStatusResponse(
    string ProductName,
    string Environment,
    string DatabaseProvider,
    bool DatabaseConnected,
    DateTimeOffset CheckedAtUtc);

public sealed record PlatformBusinessTimeResponse(DateOnly BusinessDate, string TimeZoneId, DateTimeOffset CurrentTimeUtc);
