namespace PharmaCore.Api.Common.Authentication;

public sealed class JwtOptions
{
    public const string SectionName = "Authentication:Jwt";

    public string? SigningKey { get; init; }

    public string? Issuer { get; init; }

    public string? Audience { get; init; }
}
