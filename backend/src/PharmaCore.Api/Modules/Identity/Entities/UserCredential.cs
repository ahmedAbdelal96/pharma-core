namespace PharmaCore.Api.Modules.Identity.Entities;

public sealed class UserCredential
{
    public Guid Id { get; set; }
    public Guid UserAccountId { get; set; }
    public UserAccount UserAccount { get; set; } = null!;
    public required string PasswordHash { get; set; }
    public required string Algorithm { get; set; }
    public DateTimeOffset CreatedAtUtc { get; set; }
    public DateTimeOffset LastChangedAtUtc { get; set; }
    public bool MustChangeOnNextLogin { get; set; }
}
