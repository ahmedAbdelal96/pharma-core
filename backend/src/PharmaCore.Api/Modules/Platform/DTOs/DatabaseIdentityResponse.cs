namespace PharmaCore.Api.Modules.Platform.DTOs;

public sealed record DatabaseIdentityResponse(
    string DatabaseName,
    string DatabaseProvider,
    bool IsDisposableTestDatabase,
    DateTimeOffset CheckedAtUtc);
