using System.ComponentModel.DataAnnotations;
using __RootNamespace__.Modules.__Names__.Entities;

namespace __RootNamespace__.Modules.__Names__.Dtos;

/// <summary>
/// Partial update (PATCH): omitted fields are left untouched. `code` is immutable (it is referenced elsewhere).
/// </summary>
public sealed class Update__Name__Request
{
    [StringLength(120, MinimumLength = 1)]
    public string? Name { get; init; }

    [StringLength(1000)]
    public string? Description { get; init; }

    public __Name__Status? Status { get; init; }

    /// <summary>The version the client last read. A mismatch returns 409 VERSION_CONFLICT.</summary>
    [Range(1, int.MaxValue)]
    public required int Version { get; init; }
}
