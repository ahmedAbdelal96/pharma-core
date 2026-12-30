namespace PharmaCore.Api.Modules.Identity.Entities;

public sealed class UserAccount
{
    public Guid Id { get; set; }

    public required string Username { get; set; }

    public required string NormalizedUsername { get; set; }

    public required string DisplayName { get; set; }

    public AccountStatus Status { get; set; } = AccountStatus.Active;

    public int FailedLoginCount { get; set; }

    // Null means no owner-configured cap for that discount dimension.
    public decimal? MaxSalesDiscountPercent { get; set; }

    public decimal? MaxSalesDiscountAmount { get; set; }

    public DateTimeOffset? LockedUntilUtc { get; set; }

    public DateTimeOffset CreatedAtUtc { get; set; }

    public DateTimeOffset UpdatedAtUtc { get; set; }

    public DateTimeOffset? LastAuthenticatedAtUtc { get; set; }

    public UserCredential? Credential { get; set; }

    public ICollection<UserSession> Sessions { get; set; } = [];
}

public enum AccountStatus
{
    Active,
    Suspended,
    Deactivated
}
