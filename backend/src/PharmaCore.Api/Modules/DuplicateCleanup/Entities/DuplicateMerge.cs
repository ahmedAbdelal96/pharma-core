namespace PharmaCore.Api.Modules.DuplicateCleanup.Entities;

public sealed class DuplicateMerge
{
    public Guid Id { get; set; }
    /// <summary>Product | Customer | Supplier</summary>
    public required string EntityType { get; set; }
    public Guid LoserId { get; set; }
    public Guid SurvivorId { get; set; }
    public required string IdempotencyKey { get; set; }
    public required string RequestFingerprint { get; set; }
    public required string Reason { get; set; }
    public required string BeforeJson { get; set; }
    public required string RepointCountsJson { get; set; }
    public required string ChoicesJson { get; set; }
    public Guid CreatedByUserId { get; set; }
    public DateTimeOffset CreatedAtUtc { get; set; }
}
