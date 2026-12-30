namespace PharmaCore.Api.Modules.Platform.Entities;

public sealed class FieldAcceptanceAttestation
{
    public Guid Id { get; set; }
    public Guid PlatformInstallationId { get; set; }
    public required string ItemCode { get; set; }
    /// <summary>Passed | Failed | Pending. Automated evidence is derived separately and never overwritten by attestation.</summary>
    public required string Result { get; set; }
    public string? Note { get; set; }
    public Guid AttestedByUserId { get; set; }
    public DateTimeOffset AttestedAtUtc { get; set; }
    public DateTimeOffset UpdatedAtUtc { get; set; }
}
