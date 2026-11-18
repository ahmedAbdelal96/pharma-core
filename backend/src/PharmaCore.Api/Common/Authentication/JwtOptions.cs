namespace PharmaCore.Api.Common.Authentication;

public sealed class JwtOptions
{
    // RESERVED: Phase 1 uses server-side HttpOnly session cookies. Keep this type only
    // for a future approved machine-to-machine or external integration requirement.
    public const string SectionName = "Authentication:Jwt";

    public string? SigningKey { get; init; }
    public string? Issuer { get; init; }
    public string? Audience { get; init; }
}
