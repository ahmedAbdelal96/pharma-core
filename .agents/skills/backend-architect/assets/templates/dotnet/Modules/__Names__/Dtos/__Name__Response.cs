using __RootNamespace__.Modules.__Names__.Entities;

namespace __RootNamespace__.Modules.__Names__.Dtos;

/// <summary>
/// What the API exposes. Fields are listed explicitly so adding a column to the table can never leak it to
/// clients by accident (no returning the entity).
/// </summary>
public sealed record __Name__Response(
    Guid Id,
    string Name,
    string Code,
    string? Description,
    __Name__Status Status,
    int Version,
    DateTimeOffset CreatedAt,
    DateTimeOffset UpdatedAt)
{
    public static __Name__Response From(__Name__ entity) => new(
        entity.Id, entity.Name, entity.Code, entity.Description, entity.Status, entity.Version, entity.CreatedAt, entity.UpdatedAt);
}
