using System.ComponentModel.DataAnnotations;

namespace __RootNamespace__.Common.Security;

/// <summary>
/// Bound from the "Jwt" configuration section and validated at startup: the app refuses to start with a
/// missing or weak secret (fail fast). Supply the secret from environment variables or a secret store,
/// never from a committed file.
/// </summary>
public sealed class JwtOptions
{
    [Required, MinLength(1)]
    public string Issuer { get; set; } = "";

    [Required, MinLength(1)]
    public string Audience { get; set; } = "";

    [Required, MinLength(32, ErrorMessage = "Jwt:Secret must be at least 32 characters")]
    public string Secret { get; set; } = "";

    [Range(1, 1440)]
    public int AccessTokenMinutes { get; set; } = 15;
}
