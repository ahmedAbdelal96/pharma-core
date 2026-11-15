using __RootNamespace__.Common.Pagination;
using __RootNamespace__.Modules.__Names__.Entities;

namespace __RootNamespace__.Modules.__Names__.Dtos;

/// <summary>Pagination + this module's WHITELISTED filters. Never accept arbitrary column filters from the client.</summary>
public sealed class Query__Names__Request : PagedQuery
{
    public __Name__Status? Status { get; set; }
}
