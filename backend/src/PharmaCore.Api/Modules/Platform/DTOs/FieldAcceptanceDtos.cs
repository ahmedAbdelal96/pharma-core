using System.ComponentModel.DataAnnotations;

namespace PharmaCore.Api.Modules.Platform.DTOs;

public sealed record BackupStatusEvidence(
    bool IsConfigured,
    bool IsReadable,
    string? State,
    DateTimeOffset? StartedAtUtc,
    DateTimeOffset? FinishedAtUtc,
    bool OffsiteConfigured,
    string? ErrorCode,
    string MessageAr);

public sealed record FieldAcceptanceItemResponse(
    string Code,
    string TitleAr,
    string DescriptionAr,
    string Status, // Pass | Fail | Unknown | ManualPending
    string EvidenceAr,
    string? Href,
    bool RequiresAttestation,
    string? AttestationResult,
    string? AttestationNote,
    Guid? AttestedByUserId,
    DateTimeOffset? AttestedAtUtc);

public sealed record FieldAcceptanceResponse(
    DateOnly BusinessDate,
    string TimeZoneId,
    string Decision, // Go | NoGo
    string DecisionAr,
    int PassedCount,
    int FailedCount,
    int UnknownCount,
    int ManualPendingCount,
    BackupStatusEvidence Backup,
    IReadOnlyList<FieldAcceptanceItemResponse> Items);

public sealed class FieldAcceptanceAttestationRequest
{
    [Required, StringLength(20)] public string Result { get; set; } = string.Empty;
    [StringLength(2000)] public string? Note { get; set; }
}
