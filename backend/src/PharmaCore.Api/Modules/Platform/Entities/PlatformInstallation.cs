namespace PharmaCore.Api.Modules.Platform.Entities;

public sealed class PlatformInstallation
{
    public Guid Id { get; set; }

    public required string ProductName { get; set; }

    public required string EnvironmentName { get; set; }

    public DateTimeOffset CreatedAtUtc { get; set; }
}
