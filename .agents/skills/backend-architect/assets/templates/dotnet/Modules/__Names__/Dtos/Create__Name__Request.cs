using System.ComponentModel.DataAnnotations;

namespace __RootNamespace__.Modules.__Names__.Dtos;

/// <summary>Payload to create a __name__. Unknown properties are rejected (400), which blocks mass assignment.</summary>
public sealed class Create__Name__Request
{
    /// <summary>Display name.</summary>
    [Required(AllowEmptyStrings = false), StringLength(120)]
    public required string Name { get; init; }

    /// <summary>Unique business code: A-Z, 0-9 and dashes (2-32 characters).</summary>
    [Required, RegularExpression("^[A-Z0-9-]{2,32}$", ErrorMessage = "code must be 2-32 characters: A-Z, 0-9 or \"-\"")]
    public required string Code { get; init; }

    [StringLength(1000)]
    public string? Description { get; init; }
}
