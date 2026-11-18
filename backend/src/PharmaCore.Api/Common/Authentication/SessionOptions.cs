using System.ComponentModel.DataAnnotations;

namespace PharmaCore.Api.Common.Authentication;

public sealed class SessionOptions
{
    public const string SectionName = "Security:Session";

    [Range(1, 10080)]
    public int IdleTimeoutMinutes { get; init; } = 720;

    [Range(1, 10080)]
    public int RenewalMinIntervalMinutes { get; init; } = 60;

    [Required, MinLength(16)]
    public string CookieName { get; init; } = "pharmacore_session";
}

public sealed class LoginSecurityOptions
{
    public const string SectionName = "Security:Login";

    [Range(1, 20)]
    public int MaxFailedAttempts { get; init; } = 5;

    [Range(1, 1440)]
    public int LockoutMinutes { get; init; } = 15;
}
