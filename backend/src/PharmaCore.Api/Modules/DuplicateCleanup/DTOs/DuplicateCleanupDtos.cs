using System.ComponentModel.DataAnnotations;

namespace PharmaCore.Api.Modules.DuplicateCleanup.DTOs;

public sealed record DuplicateRecordSummary(
    Guid Id,
    string? Code,
    string NameAr,
    string? NameEn,
    string? Phone,
    string Status,
    string? LegacySourceId,
    DateTimeOffset UpdatedAtUtc);

public sealed record DuplicateCandidateResponse(
    string EntityType,
    DuplicateRecordSummary Left,
    DuplicateRecordSummary Right,
    int Score,
    IReadOnlyList<string> SignalsAr);

public sealed record DuplicateImpactResponse(string Key, string LabelAr, long Count, string? DetailAr);
public sealed record DuplicateConflictResponse(
    string Key,
    string LabelAr,
    string? LoserValue,
    string? SurvivorValue,
    bool ChoiceRequired);

public sealed record DuplicatePreviewResponse(
    string EntityType,
    DuplicateRecordSummary Loser,
    DuplicateRecordSummary Survivor,
    bool CanMerge,
    IReadOnlyList<string> BlockersAr,
    IReadOnlyList<string> WarningsAr,
    IReadOnlyList<DuplicateImpactResponse> Impacts,
    IReadOnlyList<DuplicateConflictResponse> Conflicts,
    string PreviewFingerprint);

public sealed class DuplicateMergeRequest
{
    [Required, StringLength(30)] public string EntityType { get; set; } = string.Empty;
    [Required] public Guid LoserId { get; set; }
    [Required] public Guid SurvivorId { get; set; }
    [Required, StringLength(200)] public string IdempotencyKey { get; set; } = string.Empty;
    [Required, StringLength(1000)] public string Reason { get; set; } = string.Empty;
    [Required, StringLength(128)] public string PreviewFingerprint { get; set; } = string.Empty;
    public Dictionary<string, string> Choices { get; set; } = new(StringComparer.Ordinal);
}

public sealed record DuplicateMergeResponse(
    Guid MergeId,
    string EntityType,
    Guid LoserId,
    Guid SurvivorId,
    bool WasReplay,
    IReadOnlyDictionary<string, long> RepointCounts,
    string MessageAr);
