namespace __RootNamespace__.Modules.__Names__.Entities;

public enum __Name__Status
{
    Draft,
    Active,
    Archived,
}

/// <summary>
/// Persisted shape of a __Name__. In a real project this maps to your table (EF Core entity or Dapper row).
/// Keep it free of HTTP concerns: controllers never return it directly (see __Name__Response).
/// Column conventions (see references/database-postgres.md): id uuid pk, created_at/updated_at timestamptz,
/// created_by/updated_by, version int (optimistic lock), deleted_at timestamptz (soft delete when history matters).
/// </summary>
public sealed record __Name__
{
    public required Guid Id { get; init; }
    public required string Name { get; init; }
    /// <summary>Business key. Unique among non-deleted rows (partial unique index in the migration).</summary>
    public required string Code { get; init; }
    public string? Description { get; init; }
    public required __Name__Status Status { get; init; }
    /// <summary>Incremented on every update; clients send it back so concurrent edits are detected.</summary>
    public required int Version { get; init; }
    public required DateTimeOffset CreatedAt { get; init; }
    public required DateTimeOffset UpdatedAt { get; init; }
    public required Guid CreatedBy { get; init; }
    public required Guid UpdatedBy { get; init; }
    public DateTimeOffset? DeletedAt { get; init; }
}
