namespace PharmaCore.Api.Common.Security;

public sealed class CsrfOptions
{
    public const string SectionName = "Security:Csrf";

    public string[] AllowedOrigins { get; set; } = [];
}
