namespace PharmaCore.Api.Modules.Identity.Entities;

public sealed class UserSession
{
    public Guid Id { get; set; }
    public Guid UserAccountId { get; set; }
    public UserAccount UserAccount { get; set; } = null!;
    public required string SessionTokenHash { get; set; }
    public string? WorkstationName { get; set; }
    public string? IpAddress { get; set; }
    public DateTimeOffset CreatedAtUtc { get; set; }
    public DateTimeOffset ExpiresAtUtc { get; set; }
    public DateTimeOffset LastSeenAtUtc { get; set; }
    public DateTimeOffset? RevokedAtUtc { get; set; }
    public string? RevocationReason { get; set; }
}
